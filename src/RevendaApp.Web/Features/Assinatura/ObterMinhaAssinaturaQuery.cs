using Mediator;

using RevendaApp.Domain.Enums;

namespace RevendaApp.Web.Features.Assinatura;

/// <summary>
/// Consulta o plano/status da assinatura da <b>própria</b> empresa, para a UI (banner, aba Minha
/// Empresa). Existe como query do Mediator de propósito: o <c>AppDbContext</c> é scoped ao circuito
/// e só pode ter uma operação por vez — uma leitura direta em propriedade de serviço scoped durante
/// o <c>await</c> de outra consulta derruba o circuito ("A second operation was started on this
/// context instance"). Passando pelo <c>Sender</c>, a consulta entra no portão do circuito.
/// </summary>
public sealed record ObterMinhaAssinaturaQuery : IQuery<MinhaAssinaturaResult>;

/// <summary>Estado da assinatura para exibição. <see cref="ModoCentral"/> = super admin sem empresa.</summary>
public sealed record MinhaAssinaturaResult(
    bool ModoCentral,
    PlanoAssinatura Plano,
    StatusAssinatura Status,
    DateTime? VencimentoEm,
    decimal ValorMensal,
    bool Isento)
{
    /// <summary>Nome do plano em português.</summary>
    public string NomePlano => RevendaApp.Domain.Assinatura.PlanoDefinicao.Nome(Plano);

    /// <summary>
    /// O plano libera o <paramref name="modulo"/>. As telas usam isto para decidir se mostram o
    /// conteúdo ou o aviso de plano — e, principalmente, para <b>não enviar</b> a query gated, que
    /// o <c>AssinaturaBehavior</c> recusaria com exceção (erro 500 no prerender).
    /// </summary>
    public bool PermiteModulo(ModuloPlano modulo) =>
        RevendaApp.Domain.Assinatura.PlanoDefinicao.Obter(Plano).Permite(modulo);
}