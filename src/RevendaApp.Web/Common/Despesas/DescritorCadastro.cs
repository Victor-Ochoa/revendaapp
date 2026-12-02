using System.Globalization;

using RevendaApp.Domain.Entities;

namespace RevendaApp.Web.Common.Despesas;

/// <summary>
/// Texto de auditoria dos cadastros de apoio das despesas (veículo, funcionário, tipo de despesa).
/// </summary>
/// <remarks>
/// A foto do funcionário é um data-uri base64 de até centenas de KB: ela <b>nunca</b> entra no
/// detalhe — descreve-se apenas se há ou não foto.
/// </remarks>
internal static class DescritorCadastro
{
    public static string Veiculo(Veiculo veiculo) =>
        $"{veiculo.Placa} — {veiculo.Modelo}"
        + (veiculo.Marca is { Length: > 0 } marca ? $" ({marca})" : string.Empty)
        + $" | IPVA vence no mês {veiculo.MesVencimentoIpva.ToString(CultureInfo.InvariantCulture)}";

    public static string Funcionario(Funcionario funcionario) =>
        $"\"{funcionario.Nome}\" — {funcionario.Cargo}"
        + (funcionario.UsuarioId is { } usuarioId ? $" | usuário {usuarioId}" : " | sem usuário")
        + (string.IsNullOrEmpty(funcionario.Foto) ? " | sem foto" : " | com foto");

    public static string TipoDespesa(TipoDespesa tipo) =>
        $"\"{tipo.Nome}\" | vínculo {VinculoDespesaHelper.Rotulo(tipo.Vinculo)}";
}