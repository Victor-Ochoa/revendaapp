namespace RevendaApp.Domain.Entities;

/// <summary>
/// Funcionário da revenda, usado para vincular despesas (vales, adiantamentos). Pode ter um
/// usuário do sistema vinculado (opcional) — nem todo funcionário tem login.
/// </summary>
/// <remarks>
/// <see cref="UsuarioId"/> não tem FK nem navegação para a tabela do Identity: a validação de
/// que o usuário pertence à mesma empresa é feita no handler (a tabela <c>AspNetUsers</c> não é
/// filtrada pelo tenant).
/// </remarks>
public class Funcionario
{
    public Guid Id { get; private set; }

    /// <summary>Empresa (tenant) dona deste funcionário.</summary>
    public Guid EmpresaId { get; private set; }

    public string Nome { get; private set; } = string.Empty;
    public string Cargo { get; private set; } = string.Empty;
    public string? Descricao { get; private set; }

    /// <summary>Foto em data-uri base64 (limite ~500KB validado no comando), opcional.</summary>
    public string? Foto { get; private set; }

    /// <summary>Usuário do sistema vinculado (opcional). Validado por empresa no handler.</summary>
    public Guid? UsuarioId { get; private set; }

    public bool Ativo { get; private set; }
    public DateTime CriadoEm { get; private set; }

    /// <summary>Construtor exigido pelo EF Core.</summary>
    private Funcionario()
    {
    }

    public Funcionario(string nome, string cargo, string? descricao = null, string? foto = null, Guid? usuarioId = null)
    {
        Id = Guid.NewGuid();
        SetNome(nome);
        SetCargo(cargo);
        Descricao = NormalizarOpcional(descricao);
        Foto = NormalizarOpcional(foto);
        UsuarioId = usuarioId;
        Ativo = true;
        CriadoEm = DateTime.UtcNow;
    }

    public void Atualizar(string nome, string cargo, string? descricao, string? foto)
    {
        SetNome(nome);
        SetCargo(cargo);
        Descricao = NormalizarOpcional(descricao);
        Foto = NormalizarOpcional(foto);
    }

    public void VincularUsuario(Guid? usuarioId) => UsuarioId = usuarioId;

    public void Ativar() => Ativo = true;

    public void Desativar() => Ativo = false;

    private void SetNome(string nome)
    {
        if (string.IsNullOrWhiteSpace(nome))
        {
            throw new ArgumentException("O nome do funcionário é obrigatório.", nameof(nome));
        }

        Nome = nome.Trim();
    }

    private void SetCargo(string cargo)
    {
        if (string.IsNullOrWhiteSpace(cargo))
        {
            throw new ArgumentException("O cargo do funcionário é obrigatório.", nameof(cargo));
        }

        Cargo = cargo.Trim();
    }

    private static string? NormalizarOpcional(string? valor) =>
        string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();
}