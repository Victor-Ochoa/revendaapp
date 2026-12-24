using RevendaApp.Domain.Enums;

namespace RevendaApp.Domain.Assinatura;

/// <summary>
/// Definição comercial de um plano: quais módulos libera e quantos usuários permite.
/// </summary>
public sealed record DefinicaoPlano(
    PlanoAssinatura Plano,
    string Nome,
    decimal PrecoMensal,
    int LimiteUsuarios,
    IReadOnlySet<ModuloPlano> Modulos)
{
    /// <summary>Indica se o plano libera o <paramref name="modulo"/>.</summary>
    public bool Permite(ModuloPlano modulo) => Modulos.Contains(modulo);

    /// <summary>Indica se o limite de usuários é ilimitado.</summary>
    public bool UsuariosIlimitados => LimiteUsuarios == int.MaxValue;
}

/// <summary>
/// <b>Fonte única</b> da matriz de planos do Revenda.App. Toda checagem de módulo e de limite de
/// usuários parte daqui — tela, handler e testes não reimplementam a regra.
/// </summary>
/// <remarks>
/// <para>
/// Vive no Domain (e não no Web) porque o bloqueio de escrita por assinatura vencida roda no
/// interceptor do <c>AppDbContext</c>, no Infrastructure, que não referencia o projeto Web.
/// </para>
/// <para>
/// <b>Preço:</b> <see cref="DefinicaoPlano.PrecoMensal"/> é o valor de <i>referência</i> usado ao
/// contratar. O preço efetivamente cobrado fica congelado em <c>Empresa.ValorMensal</c> na adesão,
/// para que um reajuste de tabela não altere o valor de quem já é cliente.
/// </para>
/// </remarks>
public static class PlanoDefinicao
{
    private static readonly IReadOnlySet<ModuloPlano> ModulosGratis = new HashSet<ModuloPlano>
    {
        ModuloPlano.Vendas,
        ModuloPlano.Clientes,
        ModuloPlano.Estoque,
        ModuloPlano.Dashboard,
    };

    private static readonly IReadOnlySet<ModuloPlano> ModulosPrata = new HashSet<ModuloPlano>(ModulosGratis)
    {
        ModuloPlano.Fiado,
        ModuloPlano.Vasilhames,
        ModuloPlano.Recorrencia,
        ModuloPlano.RelatorioPeriodo,
    };

    private static readonly IReadOnlySet<ModuloPlano> ModulosOuro = new HashSet<ModuloPlano>(Enum.GetValues<ModuloPlano>());

    private static readonly Dictionary<PlanoAssinatura, DefinicaoPlano> Definicoes =
        new Dictionary<PlanoAssinatura, DefinicaoPlano>
        {
            [PlanoAssinatura.Gratis] = new(PlanoAssinatura.Gratis, "Grátis", 0m, 1, ModulosGratis),
            [PlanoAssinatura.Prata] = new(PlanoAssinatura.Prata, "Prata", 49m, 3, ModulosPrata),
            [PlanoAssinatura.Ouro] = new(PlanoAssinatura.Ouro, "Ouro", 99m, int.MaxValue, ModulosOuro),
        };

    /// <summary>Todos os planos, do mais barato ao mais completo (ordem de exibição).</summary>
    public static IReadOnlyList<DefinicaoPlano> Todos { get; } =
        [Definicoes[PlanoAssinatura.Gratis], Definicoes[PlanoAssinatura.Prata], Definicoes[PlanoAssinatura.Ouro]];

    /// <summary>Definição do plano pedido.</summary>
    public static DefinicaoPlano Obter(PlanoAssinatura plano) => Definicoes[plano];

    /// <summary>Nome em português do plano (ex.: "Ouro").</summary>
    public static string Nome(PlanoAssinatura plano) => Obter(plano).Nome;
}