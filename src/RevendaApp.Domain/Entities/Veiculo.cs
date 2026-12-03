namespace RevendaApp.Domain.Entities;

/// <summary>
/// Veículo da revenda, usado para vincular despesas (combustível, manutenção, IPVA).
/// </summary>
public class Veiculo
{
    public Guid Id { get; private set; }

    /// <summary>Empresa (tenant) dona deste veículo.</summary>
    public Guid EmpresaId { get; private set; }

    /// <summary>Placa normalizada (só letras/dígitos, maiúsculas). Única dentro da empresa.</summary>
    public string Placa { get; private set; } = string.Empty;

    public string Modelo { get; private set; } = string.Empty;
    public string? Marca { get; private set; }
    public int? Ano { get; private set; }

    /// <summary>Mês de vencimento do IPVA (1..12).</summary>
    public int MesVencimentoIpva { get; private set; }

    public string? Observacao { get; private set; }
    public bool Ativo { get; private set; }

    /// <summary>Construtor exigido pelo EF Core.</summary>
    private Veiculo()
    {
    }

    public Veiculo(string placa, string modelo, int mesVencimentoIpva, string? marca = null, int? ano = null, string? observacao = null)
    {
        Id = Guid.NewGuid();
        SetPlaca(placa);
        SetModelo(modelo);
        SetMesVencimentoIpva(mesVencimentoIpva);
        SetAno(ano);
        Marca = NormalizarOpcional(marca);
        Observacao = NormalizarOpcional(observacao);
        Ativo = true;
    }

    public void Atualizar(string placa, string modelo, int mesVencimentoIpva, string? marca = null, int? ano = null, string? observacao = null)
    {
        SetPlaca(placa);
        SetModelo(modelo);
        SetMesVencimentoIpva(mesVencimentoIpva);
        SetAno(ano);
        Marca = NormalizarOpcional(marca);
        Observacao = NormalizarOpcional(observacao);
    }

    public void Ativar() => Ativo = true;

    public void Desativar() => Ativo = false;

    /// <summary>Remove tudo que não for letra ou dígito e converte para maiúsculas.</summary>
    public static string NormalizarPlaca(string placa) =>
        new(placa.Where(char.IsLetterOrDigit).Select(char.ToUpperInvariant).ToArray());

    private void SetPlaca(string placa)
    {
        if (string.IsNullOrWhiteSpace(placa))
        {
            throw new ArgumentException("A placa do veículo é obrigatória.", nameof(placa));
        }

        var normalizada = NormalizarPlaca(placa);
        if (normalizada.Length == 0)
        {
            throw new ArgumentException("A placa do veículo é inválida.", nameof(placa));
        }

        Placa = normalizada;
    }

    private void SetModelo(string modelo)
    {
        if (string.IsNullOrWhiteSpace(modelo))
        {
            throw new ArgumentException("O modelo do veículo é obrigatório.", nameof(modelo));
        }

        Modelo = modelo.Trim();
    }

    private void SetMesVencimentoIpva(int mes)
    {
        if (mes is < 1 or > 12)
        {
            throw new ArgumentOutOfRangeException(nameof(mes), "O mês do IPVA deve estar entre 1 e 12.");
        }

        MesVencimentoIpva = mes;
    }

    private void SetAno(int? ano)
    {
        if (ano is { } valor && (valor < 1900 || valor > DateTime.UtcNow.Year + 1))
        {
            throw new ArgumentOutOfRangeException(nameof(ano), "O ano do veículo é inválido.");
        }

        Ano = ano;
    }

    private static string? NormalizarOpcional(string? valor) =>
        string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();
}