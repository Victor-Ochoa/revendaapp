using RevendaApp.Domain.Entities;
using RevendaApp.Domain.Enums;

namespace RevendaApp.Web.Common;

/// <summary>
/// Regra única de lucro reconhecido: venda paga no ato reconhece tudo; fiado reconhece na
/// proporção do que já foi pago (e integral quando quitado). Usada pelo dashboard e pelos
/// relatórios para não existirem duas verdades.
/// </summary>
public static class VendaLucro
{
    public static decimal Reconhecido(Venda venda) => venda.LucroTotal * ProporcaoReconhecida(venda);

    /// <summary>
    /// Fração do lucro da venda que já pode ser reconhecida: 1 para venda paga no ato (ou fiado
    /// quitado), 0 para fiado em aberto e a fração paga para fiado parcial. Usada também pelos
    /// relatórios que abrem o lucro por item (ex.: por produto), para a coluna fechar com o total.
    /// </summary>
    public static decimal ProporcaoReconhecida(Venda venda)
    {
        if (venda.FormaPagamento != FormaPagamento.Fiado)
        {
            return 1m;
        }

        return venda.ValorTotal <= 0m ? 0m : venda.ValorPagoFiado / venda.ValorTotal;
    }

    public static decimal Reconhecido(IEnumerable<Venda> vendas) => vendas.Sum(Reconhecido);
}