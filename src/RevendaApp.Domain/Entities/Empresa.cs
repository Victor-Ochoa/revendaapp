using RevendaApp.Domain.Enums;

namespace RevendaApp.Domain.Entities;

/// <summary>
/// Empresa (tenant) dona dos dados de domínio. Cada empresa tem um <see cref="Identificador"/>
/// único e imutável (slug amigável) e um nome exibido no app bar. As demais entidades de domínio
/// pertencem a uma empresa via <c>EmpresaId</c>.
/// </summary>
public class Empresa
{
    private readonly List<string> _telefones = [];

    public Guid Id { get; private set; }

    /// <summary>Slug amigável e único da empresa (ex.: "andre", "demo"). Imutável após a criação.</summary>
    public string Identificador { get; private set; } = string.Empty;

    /// <summary>Nome exibido no app bar da empresa.</summary>
    public string Nome { get; private set; } = string.Empty;

    /// <summary>CNPJ da empresa (opcional).</summary>
    public string? Cnpj { get; private set; }

    /// <summary>Logradouro (opcional).</summary>
    public string? Endereco { get; private set; }

    /// <summary>Número (opcional).</summary>
    public string? Numero { get; private set; }

    /// <summary>CEP (opcional).</summary>
    public string? Cep { get; private set; }

    /// <summary>Bairro (opcional).</summary>
    public string? Bairro { get; private set; }

    /// <summary>Cidade (opcional).</summary>
    public string? Cidade { get; private set; }

    /// <summary>UF (opcional). Será usado em features futuras (ex.: entrega, geolocalização).</summary>
    public string? Estado { get; private set; }

    /// <summary>Telefones de contato, cada um normalizado para apenas dígitos.</summary>
    public IReadOnlyCollection<string> Telefones => _telefones.AsReadOnly();

    /// <summary>Cor primária da empresa (hex, ex.: "#0A1F44"); null = azul marinho atual.</summary>
    public string? CorPrimaria { get; private set; }

    /// <summary>Imagem (base64 data-uri), opcional, limite ~500KB.</summary>
    public string? Logo { get; private set; }

    /// <summary>Indica se a empresa está ativa (empresa inativa não loga).</summary>
    public bool Ativo { get; private set; }

    /// <summary>
    /// Cliente que representa as vendas de portaria (balcão) da empresa; <c>null</c> = não
    /// configurado. No relatório de vendas, "Portaria" é só ele e "Tele-entrega" é todos menos ele.
    /// </summary>
    /// <remarks>
    /// Sem FK nem navegação, de propósito: a tabela <c>Empresas</c> não tem filtro por tenant, então
    /// uma FK para <c>Clientes</c> não impediria apontar para o cliente de OUTRA empresa. Quem
    /// grava valida o id contra o <c>db.Clientes</c> filtrado (mesmo padrão de
    /// <see cref="Funcionario.UsuarioId"/>).
    /// </remarks>
    public Guid? ClientePortariaId { get; private set; }

    /// <summary>Plano comercial contratado. Empresa nova nasce no <see cref="PlanoAssinatura.Gratis"/>.</summary>
    public PlanoAssinatura Plano { get; private set; }

    /// <summary>
    /// Vencimento da assinatura (UTC). <c>null</c> no plano gratuito (nunca vence) ou quando o
    /// plano pago ainda não teve vencimento definido pela central.
    /// </summary>
    public DateTime? VencimentoEm { get; private set; }

    /// <summary>
    /// Empresa isenta de cobrança (fundador/design partner): nunca vence e nunca é bloqueada, em
    /// qualquer plano. A isenção é decidida na central.
    /// </summary>
    public bool Isento { get; private set; }

    /// <summary>
    /// Valor mensal <b>congelado</b> na adesão, em reais. Preserva o preço de quem já é cliente
    /// quando a tabela de planos muda. Zerado no plano gratuito.
    /// </summary>
    public decimal ValorMensal { get; private set; }

    public DateTime CriadaEm { get; private set; }

    /// <summary>Construtor exigido pelo EF Core.</summary>
    private Empresa()
    {
    }

    public Empresa(string identificador, string nome, IEnumerable<string>? telefones = null, string? cnpj = null, string? endereco = null, string? numero = null, string? cep = null, string? bairro = null, string? cidade = null, string? estado = null, string? corPrimaria = null, string? logo = null)
    {
        if (string.IsNullOrWhiteSpace(identificador))
        {
            throw new ArgumentException("O identificador da empresa é obrigatório.", nameof(identificador));
        }

        if (string.IsNullOrWhiteSpace(nome))
        {
            throw new ArgumentException("O nome da empresa é obrigatório.", nameof(nome));
        }

        Id = Guid.NewGuid();
        Identificador = identificador.Trim();
        Nome = nome.Trim();
        Cnpj = NormalizarOpcional(cnpj);
        Endereco = NormalizarOpcional(endereco);
        Numero = NormalizarOpcional(numero);
        Cep = NormalizarOpcional(cep);
        Bairro = NormalizarOpcional(bairro);
        Cidade = NormalizarOpcional(cidade);
        Estado = NormalizarUf(estado);
        SetTelefones(telefones);
        CorPrimaria = NormalizarOpcional(corPrimaria);
        Logo = NormalizarOpcional(logo);
        Ativo = true;
        Plano = PlanoAssinatura.Gratis;
        CriadaEm = DateTime.UtcNow;
    }

    public void Desativar() => Ativo = false;

    public void Ativar() => Ativo = true;

    /// <summary>
    /// Atualiza os dados de cadastro da empresa. O <see cref="Identificador"/> nunca é alterado.
    /// </summary>
    public void AtualizarDados(string nome, string? cnpj = null, string? endereco = null, string? numero = null, string? cep = null, string? bairro = null, string? cidade = null, string? estado = null, IEnumerable<string>? telefones = null, string? corPrimaria = null, string? logo = null)
    {
        if (string.IsNullOrWhiteSpace(nome))
        {
            throw new ArgumentException("O nome da empresa é obrigatório.", nameof(nome));
        }

        Nome = nome.Trim();
        Cnpj = NormalizarOpcional(cnpj);
        Endereco = NormalizarOpcional(endereco);
        Numero = NormalizarOpcional(numero);
        Cep = NormalizarOpcional(cep);
        Bairro = NormalizarOpcional(bairro);
        Cidade = NormalizarOpcional(cidade);
        Estado = NormalizarUf(estado);
        SetTelefones(telefones);
        CorPrimaria = NormalizarOpcional(corPrimaria);
        Logo = NormalizarOpcional(logo);
    }

    /// <summary>Remove tudo que não for dígito, para comparar telefones de forma consistente.</summary>
    public static string NormalizarTelefone(string telefone) =>
        new(telefone.Where(char.IsDigit).ToArray());

    /// <summary>
    /// Define (ou limpa, com <c>null</c>) o cliente que representa as vendas de portaria.
    /// </summary>
    /// <remarks>
    /// Método <b>separado</b> de <see cref="AtualizarDados"/>: a central edita a empresa por
    /// <c>AtualizarDados</c> e não conhece este campo. Se ele fosse um parâmetro opcional com
    /// default <c>null</c> lá, todo salvamento da central apagaria a portaria configurada pelo admin
    /// da empresa. A validação de que o cliente é desta empresa é do handler (ver o comentário da
    /// propriedade).
    /// </remarks>
    public void DefinirClientePortaria(Guid? clienteId) => ClientePortariaId = clienteId;

    /// <summary>
    /// Define a assinatura da empresa. Método <b>separado</b> de <see cref="AtualizarDados"/> pelo
    /// mesmo motivo de <see cref="DefinirClientePortaria"/>: a assinatura é gerida só pela central,
    /// e um parâmetro opcional em <c>AtualizarDados</c> apagaria o plano no salvamento do tenant.
    /// </summary>
    /// <param name="plano">Plano contratado.</param>
    /// <param name="vencimentoEm">
    /// Vencimento em UTC; ignorado (limpo) quando o plano é <see cref="PlanoAssinatura.Gratis"/>.
    /// </param>
    /// <param name="valorMensal">
    /// Valor a congelar. <c>null</c> preserva o valor atual (usado ao renovar sem renegociar); no
    /// plano gratuito o valor é sempre zerado.
    /// </param>
    /// <param name="isento">Marca/desmarca a isenção; <c>null</c> preserva o valor atual.</param>
    public void DefinirAssinatura(
        PlanoAssinatura plano,
        DateTime? vencimentoEm = null,
        decimal? valorMensal = null,
        bool? isento = null)
    {
        if (valorMensal is < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(valorMensal), "O valor mensal não pode ser negativo.");
        }

        if (isento is { } novoIsento)
        {
            Isento = novoIsento;
        }

        Plano = plano;

        if (plano == PlanoAssinatura.Gratis)
        {
            VencimentoEm = null;
            ValorMensal = 0m;
            return;
        }

        VencimentoEm = vencimentoEm ?? VencimentoEm;

        if (valorMensal is { } novoValor)
        {
            ValorMensal = novoValor;
        }
    }

    /// <summary>
    /// UF em maiúsculas, sem espaços nas pontas; vazio vira <c>null</c>. Normalizar na entidade
    /// (e não em cada handler) garante que a mesma empresa não fique gravada como "sp" numa tela e
    /// "SP" em outra — o campo existe para filtros por estado em features futuras.
    /// </summary>
    public static string? NormalizarUf(string? estado) =>
        NormalizarOpcional(estado)?.ToUpperInvariant();

    private static string? NormalizarOpcional(string? valor) =>
        string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();

    private void SetTelefones(IEnumerable<string>? telefones)
    {
        _telefones.Clear();

        if (telefones is null)
        {
            return;
        }

        foreach (var telefone in telefones)
        {
            var normalizado = NormalizarTelefone(telefone);
            if (normalizado.Length > 0)
            {
                _telefones.Add(normalizado);
            }
        }
    }
}