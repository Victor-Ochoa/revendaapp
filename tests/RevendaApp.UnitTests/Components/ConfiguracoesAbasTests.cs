using Bunit;

using Mediator;

using Microsoft.Extensions.DependencyInjection;

using MudBlazor;
using MudBlazor.Services;

using RevendaApp.Infrastructure;
using RevendaApp.Infrastructure.Tenancy;
using RevendaApp.UnitTests.TestHelpers;
using RevendaApp.Web.Common;
using RevendaApp.Web.Features.Admin.Vendas;
using RevendaApp.Web.Features.ConfiguracaoEmpresa;
using RevendaApp.Web.Features.Despesas.Funcionarios;
using RevendaApp.Web.Features.Despesas.TiposDespesa;
using RevendaApp.Web.Features.Despesas.Veiculos;
using RevendaApp.Web.Features.Usuarios;
using RevendaApp.Web.Features.Usuarios.Listar;

namespace RevendaApp.UnitTests.Components;

/// <summary>
/// A aba "Minha Empresa" é a <b>primeira</b> de <c>/configuracoes</c>: é onde o admin da empresa
/// ajusta o próprio cadastro, e o produto pediu que ela abra a tela.
/// </summary>
/// <remarks>
/// <b>Regressão que este teste trava:</b> a aba vivia por último com um comentário justificando a
/// posição. Um refactor que a movesse de volta passaria por toda a suíte sem este teste — a ordem
/// só estava garantida por leitura do código.
/// </remarks>
public class ConfiguracoesAbasTests
{
    [Fact]
    public async Task Abas_aparecem_na_ordem_declarada_com_os_cadastros_de_despesas()
    {
        await using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddMudServices();
        ctx.Services.AddSingleton<AppDbContext>(InMemoryDbContextFactory.Create());
        ctx.Services.AddSingleton<ITenantContext>(
            new FakeTenantContext(TenantTeste.EmpresaId, nomeEmpresa: "Empresa Teste"));
        ctx.Services.AddSingleton<IdentidadeEmpresaService>();
        ctx.Services.AddSingleton<Microsoft.Extensions.Configuration.IConfiguration>(
            new Microsoft.Extensions.Configuration.ConfigurationBuilder().Build());
        ctx.Services.AddSingleton<RevendaApp.Web.Common.Planos.IAssinaturaContext>(
            new RevendaApp.UnitTests.TestHelpers.AssinaturaContextFakePlano());
        ctx.Services.AddSingleton(new VendasAtualizadasNotifier());
        var sender = new SenderDeConfiguracoes();
        ctx.Services.AddSingleton<ISender>(sender);

        var cut = ctx.Render<Configuracoes>();

        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindComponents<MudTabPanel>()));

        // A ordem de renderização dos painéis é a ordem declarada em `Configuracoes.razor`.
        // "Minha Empresa" abre a tela (cadastro do próprio admin); os cadastros de apoio às
        // despesas ficam antes de Usuários e Vendas.
        var textos = cut.FindComponents<MudTabPanel>().Select(p => p.Instance.Text).ToList();
        Assert.Equal(
            ["Minha Empresa", "Veículos", "Funcionários", "Tipos de Despesa", "Usuários", "Vendas"],
            textos);

        // A aba Vendas carrega ao ser visitada (MudTabPanel só inicializa o painel ativo): abrir
        // /configuracoes não pode disparar a consulta paginada de vendas.
        Assert.DoesNotContain(sender.Recebidas, q => q is ListarVendasPaginadoQuery);
        Assert.Contains(sender.Recebidas, q => q is ListarUsuariosQuery);
    }

    /// <summary>
    /// <see cref="ISender"/> de teste: registra as consultas recebidas e devolve listas vazias —
    /// o objeto dos testes é a ordem das abas e quando cada uma carrega, não o conteúdo.
    /// </summary>
    private sealed class SenderDeConfiguracoes : ISender
    {
        /// <summary>Consultas efetivamente enviadas pela tela, na ordem.</summary>
        public List<object> Recebidas { get; } = [];

        public ValueTask<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException("A tela usa as sobrecargas IQuery.");

        public ValueTask<TResponse> Send<TResponse>(ICommand<TResponse> command, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException("A tela não envia comandos ao carregar.");

        public ValueTask<TResponse> Send<TResponse>(IQuery<TResponse> query, CancellationToken cancellationToken = default)
        {
            Recebidas.Add(query);

            switch (query)
            {
                case ListarUsuariosQuery:
                    return ValueTask.FromResult((TResponse)(object)Array.Empty<UsuarioListItem>());

                case ListarVendasPaginadoQuery:
                    return ValueTask.FromResult((TResponse)(object)new VendasPaginadas(
                        Array.Empty<VendaAdminListItem>(), Total: 0, TotalPaginas: 0));

                case ObterConfigEmpresaQuery:
                    return ValueTask.FromResult((TResponse)(object?)null!);

                case ListarVeiculosQuery:
                    return ValueTask.FromResult((TResponse)(object)Array.Empty<VeiculoListItem>());

                case ListarFuncionariosQuery:
                    return ValueTask.FromResult((TResponse)(object)Array.Empty<FuncionarioListItem>());

                case ListarTiposDespesaQuery:
                    return ValueTask.FromResult((TResponse)(object)Array.Empty<TipoDespesaListItem>());

                default:
                    throw new NotSupportedException($"Consulta não esperada no teste: {query.GetType().Name}.");
            }
        }

        public ValueTask<object?> Send(object message, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException("A tela só usa o Send tipado.");

        public IAsyncEnumerable<TResponse> CreateStream<TResponse>(IStreamQuery<TResponse> query, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public IAsyncEnumerable<TResponse> CreateStream<TResponse>(IStreamRequest<TResponse> request, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public IAsyncEnumerable<TResponse> CreateStream<TResponse>(IStreamCommand<TResponse> command, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public IAsyncEnumerable<object?> CreateStream(object message, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}