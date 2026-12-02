using RevendaApp.Domain.Enums;

namespace RevendaApp.Web.Common.Despesas;

/// <summary>
/// Regra de compatibilidade entre o vínculo declarado pelo tipo de despesa e os FKs informados no
/// lançamento: cada tipo aceita exatamente um vínculo, e os demais campos ficam nulos.
/// </summary>
public static class VinculoDespesaHelper
{
    public static bool Compatível(VinculoDespesa vinculo, Guid? veiculoId, Guid? funcionarioId, Guid? produtoId) =>
        vinculo switch
        {
            VinculoDespesa.Nenhum => veiculoId is null && funcionarioId is null && produtoId is null,
            VinculoDespesa.Veiculo => veiculoId is not null && funcionarioId is null && produtoId is null,
            VinculoDespesa.Funcionario => funcionarioId is not null && veiculoId is null && produtoId is null,
            VinculoDespesa.Produto => produtoId is not null && veiculoId is null && funcionarioId is null,
            _ => false,
        };

    public static string Rotulo(VinculoDespesa vinculo) => vinculo switch
    {
        VinculoDespesa.Nenhum => "Loja",
        VinculoDespesa.Veiculo => "Veículo",
        VinculoDespesa.Funcionario => "Funcionário",
        VinculoDespesa.Produto => "Produto",
        _ => "—",
    };
}