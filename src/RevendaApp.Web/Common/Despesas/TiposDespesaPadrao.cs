using RevendaApp.Domain.Enums;

namespace RevendaApp.Web.Common.Despesas;

/// <summary>
/// Tipos de despesa semeados para cada empresa na primeira vez. Cada empresa pode criar,
/// editar e desativar tipos, mas os semeados ficam marcados como <c>Padrao</c> e não podem ser
/// excluídos.
/// </summary>
public static class TiposDespesaPadrao
{
    public static IReadOnlyList<(string Nome, VinculoDespesa Vinculo)> Todos { get; } =
    [
        ("Conta de luz", VinculoDespesa.Nenhum),
        ("Conta de água", VinculoDespesa.Nenhum),
        ("Internet", VinculoDespesa.Nenhum),
        ("Telefone da loja", VinculoDespesa.Nenhum),
        ("Combustível", VinculoDespesa.Veiculo),
        ("Manutenção de veículo", VinculoDespesa.Veiculo),
        ("IPVA", VinculoDespesa.Veiculo),
        ("Vale para funcionário", VinculoDespesa.Funcionario),
        ("Compra de estoque", VinculoDespesa.Produto),
        ("Outras despesas", VinculoDespesa.Nenhum),
    ];
}