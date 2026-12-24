namespace RevendaApp.Domain.Entities;

/// <summary>
/// Fatura mensal da assinatura de uma empresa. É a trilha de cobrança que a central registra
/// manualmente hoje e que o gateway de pagamento preencherá amanhã — o campo
/// <see cref="PagoEm"/> é o mesmo nos dois modos.
/// </summary>
/// <remarks>
/// Tabela <b>global</b> (sem filtro por tenant), no mesmo padrão de <see cref="RegistroAuditoria"/>:
/// a central precisa ler as faturas de todas as empresas e o <see cref="EmpresaId"/> é atribuído
/// explicitamente. Uma empresa que consulte as próprias faturas deve filtrar por
/// <see cref="EmpresaId"/>.
/// </remarks>
public class FaturaAssinatura
{
    /// <summary>Construtor exigido pelo EF Core.</summary>
    private FaturaAssinatura()
    {
    }

    public FaturaAssinatura(Guid empresaId, string competencia, decimal valor, DateTime vencimentoEm)
    {
        if (empresaId == Guid.Empty)
        {
            throw new ArgumentException("A fatura precisa de uma empresa.", nameof(empresaId));
        }

        if (string.IsNullOrWhiteSpace(competencia))
        {
            throw new ArgumentException("A competência da fatura é obrigatória.", nameof(competencia));
        }

        if (valor < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(valor), "O valor da fatura não pode ser negativo.");
        }

        Id = Guid.NewGuid();
        EmpresaId = empresaId;
        Competencia = competencia.Trim();
        Valor = valor;
        VencimentoEm = vencimentoEm;
        CriadaEm = DateTime.UtcNow;
    }

    public Guid Id { get; private set; }

    /// <summary>Empresa cobrada.</summary>
    public Guid EmpresaId { get; private set; }

    /// <summary>Competência no formato <c>AAAA-MM</c> (ex.: <c>2027-01</c>).</summary>
    public string Competencia { get; private set; } = string.Empty;

    public decimal Valor { get; private set; }

    /// <summary>Vencimento da fatura (UTC).</summary>
    public DateTime VencimentoEm { get; private set; }

    /// <summary>Instante do pagamento (UTC); <c>null</c> enquanto em aberto.</summary>
    public DateTime? PagoEm { get; private set; }

    /// <summary>Observação livre (ex.: forma de pagamento, comprovante).</summary>
    public string? Observacao { get; private set; }

    public DateTime CriadaEm { get; private set; }

    /// <summary>Indica se a fatura já foi paga.</summary>
    public bool Paga => PagoEm is not null;

    /// <summary>
    /// Registra o pagamento. Idempotente: uma fatura já paga mantém a primeira data, para que um
    /// clique duplo (ou um webhook repetido do gateway) não reescreva o histórico.
    /// </summary>
    public void RegistrarPagamento(DateTime pagoEm, string? observacao = null)
    {
        if (PagoEm is not null)
        {
            return;
        }

        PagoEm = pagoEm;
        Observacao = string.IsNullOrWhiteSpace(observacao) ? Observacao : observacao.Trim();
    }
}