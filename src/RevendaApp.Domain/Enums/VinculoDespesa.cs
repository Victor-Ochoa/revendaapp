namespace RevendaApp.Domain.Enums;

/// <summary>
/// Vínculo que um tipo de despesa (e, por consequência, cada despesa lançada com ele) aceita.
/// Cada tipo declara <b>um</b> vínculo; a despesa só pode preencher o FK correspondente.
/// <see cref="Nenhum"/> representa despesas da loja (conta de luz, internet, telefone).
/// </summary>
public enum VinculoDespesa
{
    /// <summary>Despesa da loja, sem vínculo com veículo, funcionário ou produto.</summary>
    Nenhum,

    /// <summary>Despesa de um veículo (combustível, manutenção, IPVA).</summary>
    Veiculo,

    /// <summary>Despesa de um funcionário (vale, adiantamento).</summary>
    Funcionario,

    /// <summary>Despesa de compra de um produto (estoque).</summary>
    Produto,
}