using RevendaApp.Domain.Enums;

namespace RevendaApp.Domain.Entities;

/// <summary>
/// Tipo (categoria) de despesa da empresa — ex.: "Conta de luz", "Combustível", "Vale para
/// funcionário". Define qual vínculo as despesas desse tipo aceitam.
/// </summary>
public class TipoDespesa
{
    public Guid Id { get; private set; }

    /// <summary>Empresa (tenant) dona deste tipo.</summary>
    public Guid EmpresaId { get; private set; }

    public string Nome { get; private set; } = string.Empty;

    /// <summary>Nome em minúsculas, usado para unicidade case-insensitive dentro da empresa.</summary>
    public string NomeNormalizado { get; private set; } = string.Empty;

    public VinculoDespesa Vinculo { get; private set; }
    public bool Ativo { get; private set; }

    /// <summary>Indica tipo semeado pelo sistema (não pode ser excluído).</summary>
    public bool Padrao { get; private set; }

    /// <summary>Construtor exigido pelo EF Core.</summary>
    private TipoDespesa()
    {
    }

    public TipoDespesa(string nome, VinculoDespesa vinculo, bool padrao = false)
    {
        Id = Guid.NewGuid();
        SetNome(nome);
        Vinculo = vinculo;
        Ativo = true;
        Padrao = padrao;
    }

    public void Atualizar(string nome, VinculoDespesa vinculo)
    {
        SetNome(nome);
        Vinculo = vinculo;
    }

    public void Ativar() => Ativo = true;

    public void Desativar() => Ativo = false;

    private void SetNome(string nome)
    {
        if (string.IsNullOrWhiteSpace(nome))
        {
            throw new ArgumentException("O nome do tipo de despesa é obrigatório.", nameof(nome));
        }

        Nome = nome.Trim();
        NomeNormalizado = Nome.ToLowerInvariant();
    }
}