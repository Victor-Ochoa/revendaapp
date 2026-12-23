using Mediator;

namespace RevendaApp.Web.Features.Central.Assinatura;

/// <summary>
/// Registra o pagamento de uma fatura de assinatura. É o caminho <b>manual</b> de hoje: o super
/// admin confere o Pix/comprovante e marca a fatura como paga. Quando o gateway de pagamento entrar,
/// o webhook dele chamará a mesma lógica — por isso a fatura é a entidade que guarda o pagamento.
/// </summary>
/// <param name="FaturaId">Fatura a marcar como paga.</param>
/// <param name="Observacao">Observação livre (ex.: "Pix 12/01, comprovante #123").</param>
public sealed record RegistrarPagamentoAssinaturaCommand(Guid FaturaId, string? Observacao = null)
    : ICommand<bool>;