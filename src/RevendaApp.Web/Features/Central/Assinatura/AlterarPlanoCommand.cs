using Mediator;

using RevendaApp.Domain.Enums;

namespace RevendaApp.Web.Features.Central.Assinatura;

/// <summary>
/// Altera o plano comercial de uma empresa pela central, definindo o vencimento e o valor
/// congelado. A isenção (fundador/design partner) também é decidida aqui.
/// </summary>
/// <param name="EmpresaId">Empresa alvo.</param>
/// <param name="Plano">Novo plano.</param>
/// <param name="Meses">Meses de assinatura a partir de hoje; ignorado no plano gratuito.</param>
/// <param name="ValorMensal">
/// Valor a congelar. <c>null</c> usa o preço de referência do plano (tabela de planos).
/// </param>
/// <param name="Isento"><c>true</c> marca a empresa como isenta (nunca vence).</param>
public sealed record AlterarPlanoCommand(
    Guid EmpresaId,
    PlanoAssinatura Plano,
    int Meses = 1,
    decimal? ValorMensal = null,
    bool Isento = false) : ICommand<bool>;