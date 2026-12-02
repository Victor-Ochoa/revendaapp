using System.Globalization;

using RevendaApp.Domain.Entities;

namespace RevendaApp.Web.Common.Despesas;

/// <summary>
/// Monta o <c>Detalhes</c> dos registros de auditoria do módulo de despesas: um resumo curto e
/// legível da despesa, e o par "antes → depois" usado na edição.
/// </summary>
/// <remarks>
/// A formatação usa <see cref="CultureInfo.InvariantCulture"/> de propósito: o texto vai para o
/// banco e é comparado/depurado fora da UI — não pode mudar com o locale do servidor.
/// </remarks>
internal static class DescritorDespesa
{
    /// <summary>Resumo curto: descrição e valor (ex.: <c>"Conta de luz" — R$ 120.00</c>).</summary>
    public static string Resumo(Despesa despesa) =>
        $"\"{despesa.Descricao}\" — R$ {despesa.Valor.ToString("0.00", CultureInfo.InvariantCulture)}";

    /// <summary>
    /// Retrato completo da despesa para o "antes → depois" da edição. O tipo entra pelo nome e pelo
    /// vínculo, porque é ele que define a que a despesa se refere.
    /// </summary>
    public static string Descrever(Despesa despesa, TipoDespesa tipo) =>
        $"{Resumo(despesa)} | tipo {tipo.Nome} | vínculo {VinculoDespesaHelper.Rotulo(tipo.Vinculo)}"
        + DescreverReferencia(despesa)
        + $" | vence {Data(despesa.DataVencimento)}"
        // A observação é editável: sem ela no retrato, mudar só o texto não geraria evento.
        + (despesa.Observacao is { } observacao ? $" | obs.: {observacao}" : string.Empty);

    /// <summary>
    /// Identifica <b>qual</b> cadastro está vinculado. Sem os ids, trocar a despesa do veículo A
    /// para o veículo B (mesmo tipo, mesmo valor) produziria um retrato idêntico e a edição não
    /// deixaria rastro.
    /// </summary>
    private static string DescreverReferencia(Despesa despesa) =>
        despesa.VeiculoId is { } veiculoId ? $" | veículo {veiculoId}"
        : despesa.FuncionarioId is { } funcionarioId ? $" | funcionário {funcionarioId}"
        : despesa.ProdutoId is { } produtoId ? $" | produto {produtoId}"
        : string.Empty;

    /// <summary>Data no padrão do texto de auditoria (dd/MM/yyyy).</summary>
    public static string Data(DateOnly data) =>
        data.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
}