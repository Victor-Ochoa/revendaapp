using Mediator;

namespace RevendaApp.Web.Features.Central.Assinatura;

/// <summary>Lista as faturas de assinatura de uma empresa, da mais recente para a mais antiga.</summary>
/// <param name="EmpresaId">Empresa cujas faturas serão listadas.</param>
public sealed record ListarFaturasQuery(Guid EmpresaId) : IQuery<IReadOnlyList<FaturaAssinaturaItem>>;

/// <summary>Linha da listagem de faturas na central.</summary>
public sealed record FaturaAssinaturaItem(
    Guid Id,
    string Competencia,
    decimal Valor,
    DateTime VencimentoEm,
    DateTime? PagoEm,
    string? Observacao)
{
    /// <summary>Indica se a fatura está em aberto.</summary>
    public bool EmAberto => PagoEm is null;
}