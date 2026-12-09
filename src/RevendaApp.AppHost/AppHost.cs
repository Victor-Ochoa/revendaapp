var builder = DistributedApplication.CreateBuilder(args);

// Ambiente de compose usado por `aspire publish` / `aspire do prepare-env` / `aspire do push`.
// O `docker compose up` roda na VM (deploy.yml), nunca aqui.
//
// `name:` fixado em "revendaappapphost": o nome do projeto compose é o prefixo do volume do
// Docker (`<projeto>_<chave-do-volume>`). Sem o pin, o nome vem do basename do diretório do
// compose — e um diretório diferente criaria um volume novo e VAZIO, deixando o banco de
// produção inacessível. Não remover.
builder.AddDockerComposeEnvironment("env")
    .ConfigureComposeFile(composeFile => composeFile.Name = "revendaappapphost");

// Segredos do admin. São parâmetros OBRIGATÓRIOS também em dev: sem valor configurado eles ficam
// em ValueMissing e o recurso `web` nunca sai de "Waiting for value from resource" (o fallback de
// dev do SeedData não é alcançável pelo AppHost). O valor vem de user secrets, do appsettings do
// AppHost (Parameters) ou de env Parameters__seed_admin_email/_password; NÃO fixamos default no
// código para o valor chegar ao compose no publish mode.
var seedAdminEmail = builder.AddParameter("seed-admin-email");
var seedAdminPassword = builder.AddParameter("seed-admin-password");

// Senha fixa para o usuário postgres em desenvolvimento. O volume de dados do Postgres
// (WithDataVolume) persiste entre execuções, então uma senha gerada aleatoriamente a cada
// "dotnet run" pararia de bater com a senha já gravada no volume, causando falha de
// autenticação. Fixar a senha aqui garante que ela permaneça estável entre execuções.
var postgresPassword = builder.AddParameter("postgres-password", secret: true, value: "revendaapp-dev-only");

var postgres = builder.AddPostgres("postgres", password: postgresPassword)
    // Nome do volume FIXADO no valor que já existe em produção. Sem o nome explícito, o Aspire
    // deriva de VolumeNameGenerator (`{app}-{SHA256(RevendaApp.AppHost.csproj)[..10]}-postgres-data`),
    // o que funciona hoje mas torna a continuidade dos dados refém do hash. Com o nome fixo, a
    // chave do volume não muda nem se o nome do assembly do AppHost mudar. Não remover.
    .WithDataVolume("revendaapp.apphost-0a23494a2c-postgres-data", isReadOnly: false)
    .WithLifetime(ContainerLifetime.Persistent);

// Em dev, expõe o pgAdmin; em publish (deploy), não sobe e o Postgres expõe a porta TCP p/ o host.
if (builder.ExecutionContext.IsPublishMode)
{
    postgres.WithEndpoint("tcp", endpoint =>
    {
        endpoint.Port = 5432;
        endpoint.IsExternal = true;
    });
}
else
{
    // DbGate como UI de gerenciamento do Postgres em dev, substituindo o pgAdmin, cuja imagem
    // escutava em IPv6 e não respondia na porta IPv4 publicada no host (dashboard "Unhealthy").
    postgres.WithDbGate();
}

var revendaAppDb = postgres.AddDatabase("revendaapp");

// Em publish, o Aspire define ASPNETCORE_URLS a partir dos endpoints Http; definimos também
// a env para garantir ambiente de produção (desliga o seed de demo e exige credenciais admin).
// No dev local (aspire run) NÃO forçamos Production: em Development o MapStaticAssets serve os
// assets de content roots corretamente; rodar o app não-publicado em Production faz o
// StaticAssetsInvoker procurar os arquivos no wwwroot físico (que não os contém) e quebrar o visual.
var web = builder.AddDotnetProject("web", "../RevendaApp.Web/RevendaApp.Web.csproj")
    .WithReference(revendaAppDb)
    .WaitFor(revendaAppDb)
    // Alinha o relógio do container com o horário de Brasília (app de balcão brasileiro) —
    // logs, DateTime.Now e TimeProvider.System do container passam a ver o TZ correto.
    .WithEnvironment("TZ", "America/Sao_Paulo")
    .WithEnvironment("SeedAdmin__Email", seedAdminEmail)
    .WithEnvironment("SeedAdmin__Password", seedAdminPassword);

if (builder.ExecutionContext.IsPublishMode)
    web.WithEnvironment("ASPNETCORE_ENVIRONMENT", "Production");

// Em publish mode o Caddy (host) faz a terminação TLS; o Kestrel não precisa expor HTTPS.
// A API do Aspire para desligar o cert é "experimental" — suprimimos o diagnóstico localmente.
#pragma warning disable ASPIRECERTIFICATES001
if (builder.ExecutionContext.IsPublishMode)
    web.WithoutHttpsCertificate();
#pragma warning restore ASPIRECERTIFICATES001

if (builder.ExecutionContext.IsPublishMode)
{
    web
        .WithEndpoint("http", endpoint =>
        {
            endpoint.Port = 8080;
            endpoint.IsExternal = true;
            endpoint.UriScheme = "http";
        })
        .WithEndpoint("https", endpoint =>
        {
            endpoint.Port = 8443;
            endpoint.IsExternal = true;
            endpoint.UriScheme = "https";
        })
        .WithExternalHttpEndpoints();
}
else
{
    web
        .WithEndpoint("http", endpoint =>
        {
            endpoint.Port = 5220;
            endpoint.IsExternal = true;
            endpoint.UriScheme = "http";
        })
        .WithExternalHttpEndpoints();
}

// Registry + tag determinística das imagens, só em publish mode. `AddContainerRegistry`,
// `WithContainerRegistry` e `WithImagePushOptions` são membros EXPERIMENTAIS do pacote estável
// Aspire.Hosting (não são pacotes preview) — daí o pragma localizado.
#pragma warning disable ASPIRECOMPUTE003 // AddContainerRegistry/WithContainerRegistry
#pragma warning disable ASPIREPIPELINES003 // WithImagePushOptions
if (builder.ExecutionContext.IsPublishMode)
{
    // Falha cedo e alto: sem registry configurado o publish produziria um compose que não puxa
    // de lugar nenhum. As chaves vêm do appsettings.Production.json (não versionado) ou de
    // DockerRegistry__* no ambiente do CI.
    var registryUrl = builder.Configuration["DockerRegistry:RegistryUrl"]
        ?? throw new InvalidOperationException(
            "DockerRegistry:RegistryUrl é obrigatório em publish mode (deploy).");
    var repositoryPrefix = builder.Configuration["DockerRegistry:RepositoryPrefix"]
        ?? throw new InvalidOperationException(
            "DockerRegistry:RepositoryPrefix é obrigatório em publish mode (deploy).");

    var registry = builder.AddContainerRegistry("registry", registryUrl, repositoryPrefix);

    // Tag vinda de IMAGE_TAG_SUFFIX (build.<run>.<sha> no CI). O prefixo do repositório e o nome
    // do recurso ("web") compõem a referência completa da imagem no compose.
    var imageTag = builder.Configuration["IMAGE_TAG_SUFFIX"] ?? "local";

    web.WithContainerRegistry(registry)
        .WithImagePushOptions(options => options.Options.RemoteImageTag = imageTag);
}
#pragma warning restore ASPIREPIPELINES003
#pragma warning restore ASPIRECOMPUTE003

builder.Build().Run();