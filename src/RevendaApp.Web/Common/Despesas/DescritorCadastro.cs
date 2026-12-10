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
    /// <summary>
    /// O retrato inclui <b>todo</b> campo editável — inclusive ano e observação. Se um campo
    /// editável ficasse de fora, uma edição que mudasse só ele produziria retratos iguais e não
    /// geraria evento.
    /// </summary>
    public static string Veiculo(Veiculo veiculo) =>
        $"{veiculo.Placa} — {veiculo.Modelo}"
        + (veiculo.Marca is { Length: > 0 } marca ? $" ({marca})" : string.Empty)
        + (veiculo.Ano is { } ano ? $" | ano {ano.ToString(CultureInfo.InvariantCulture)}" : string.Empty)
        + $" | IPVA vence no mês {veiculo.MesVencimentoIpva.ToString(CultureInfo.InvariantCulture)}"
        + (veiculo.Observacao is { Length: > 0 } observacao ? $" | obs.: {observacao}" : string.Empty);

    /// <summary>
    /// A foto entra apenas como "com foto"/"sem foto": o data-uri base64 pode ter centenas de KB e
    /// não cabe em <c>Detalhes</c>. Trocar a foto, porém, precisa deixar rastro — por isso o texto
    /// diz se há foto, e não qual é.
    /// </summary>
    public static string Funcionario(Funcionario funcionario) =>
        $"\"{funcionario.Nome}\" — {funcionario.Cargo}"
        + (funcionario.Descricao is { Length: > 0 } descricao ? $" | {descricao}" : string.Empty)
        + (funcionario.UsuarioId is { } usuarioId ? $" | usuário {usuarioId}" : " | sem usuário")
        + (string.IsNullOrEmpty(funcionario.Foto) ? " | sem foto" : " | com foto")
        + (funcionario.HoraInicioTurno is { } inicio && funcionario.HoraFimTurno is { } fim
            ? $" | turno {inicio:HH\\:mm}-{fim:HH\\:mm}"
            : " | sem turno");

    public static string TipoDespesa(TipoDespesa tipo) =>
        $"\"{tipo.Nome}\" | vínculo {VinculoDespesaHelper.Rotulo(tipo.Vinculo)}";
}