using RevendaApp.Domain.Enums;

namespace RevendaApp.Domain.Entities;

/// <summary>
/// Despesa da revenda. Nasce em aberto (só com vencimento) e é paga quando ganha
/// <see cref="DataPagamento"/>; o pagamento é o que reduz o lucro líquido do período.
/// </summary>
/// <remarks>
/// O <see cref="Status"/> é derivado (ver <c>StatusDespesaHelper</c> no projeto Web), nunca
/// gravado. A exclusão é lógica (<see cref="ExcluidaEm"/>) e a despesa excluída não entra em
/// nenhuma soma.
/// </remarks>
public class Despesa
{
    public Guid Id { get; private set; }

    /// <summary>Empresa (tenant) dona desta despesa.</summary>
    public Guid EmpresaId { get; private set; }

    public string Descricao { get; private set; } = string.Empty;

    public Guid TipoDespesaId { get; private set; }
    public TipoDespesa? TipoDespesa { get; private set; }

    public decimal Valor { get; private set; }

    public DateOnly DataVencimento { get; private set; }

    /// <summary>Data do pagamento; <c>null</c> = despesa em aberto.</summary>
    public DateOnly? DataPagamento { get; private set; }

    public Guid? VeiculoId { get; private set; }
    public Veiculo? Veiculo { get; private set; }

    public Guid? FuncionarioId { get; private set; }
    public Funcionario? Funcionario { get; private set; }

    public Guid? ProdutoId { get; private set; }
    public Produto? Produto { get; private set; }

    /// <summary>Usuário que lançou (snapshot; nunca vem do formulário).</summary>
    public Guid? QuemLancouUsuarioId { get; private set; }

    public string QuemLancouNome { get; private set; } = string.Empty;

    public string? Observacao { get; private set; }
    public DateTime CriadaEm { get; private set; }

    /// <summary>Data da exclusão lógica; <c>null</c> = ativa.</summary>
    public DateTime? ExcluidaEm { get; private set; }

    public bool EstaPaga => DataPagamento is not null;

    /// <summary>Construtor exigido pelo EF Core.</summary>
    private Despesa()
    {
    }

    public Despesa(
        string descricao,
        Guid tipoDespesaId,
        decimal valor,
        DateOnly dataVencimento,
        DateOnly? dataPagamento = null,
        Guid? veiculoId = null,
        Guid? funcionarioId = null,
        Guid? produtoId = null,
        Guid? quemLancouUsuarioId = null,
        string quemLancouNome = "sistema",
        string? observacao = null)
    {
        Id = Guid.NewGuid();
        SetDescricao(descricao);
        SetValor(valor);
        TipoDespesaId = tipoDespesaId;
        DataVencimento = dataVencimento;
        DataPagamento = dataPagamento;
        VeiculoId = veiculoId;
        FuncionarioId = funcionarioId;
        ProdutoId = produtoId;
        QuemLancouUsuarioId = quemLancouUsuarioId;
        QuemLancouNome = string.IsNullOrWhiteSpace(quemLancouNome) ? "sistema" : quemLancouNome.Trim();
        Observacao = string.IsNullOrWhiteSpace(observacao) ? null : observacao.Trim();
        CriadaEm = DateTime.UtcNow;
    }

    /// <summary>Marca a despesa como paga na data informada. Não permite pagar duas vezes.</summary>
    public void Pagar(DateOnly dataPagamento)
    {
        if (EstaPaga)
        {
            throw new InvalidOperationException("A despesa já está paga.");
        }

        DataPagamento = dataPagamento;
    }

    /// <summary>Desfaz o pagamento (despesa volta a ficar em aberto). Idempotente.</summary>
    public void Reabrir()
    {
        if (!EstaPaga)
        {
            return;
        }

        DataPagamento = null;
    }

    public void Atualizar(
        string descricao,
        Guid tipoDespesaId,
        decimal valor,
        DateOnly dataVencimento,
        Guid? veiculoId,
        Guid? funcionarioId,
        Guid? produtoId,
        string? observacao)
    {
        SetDescricao(descricao);
        SetValor(valor);
        TipoDespesaId = tipoDespesaId;
        DataVencimento = dataVencimento;
        VeiculoId = veiculoId;
        FuncionarioId = funcionarioId;
        ProdutoId = produtoId;
        Observacao = string.IsNullOrWhiteSpace(observacao) ? null : observacao.Trim();
    }

    /// <summary>Exclusão lógica. Idempotente.</summary>
    public void Excluir(DateTime? agora = null)
    {
        if (ExcluidaEm is not null)
        {
            return;
        }

        ExcluidaEm = agora ?? DateTime.UtcNow;
    }

    /// <summary>Situação da despesa considerando o "hoje" do negócio (dia civil de Brasília).</summary>
    public StatusDespesa Status(DateOnly hoje)
    {
        if (EstaPaga)
        {
            return StatusDespesa.Paga;
        }

        return DataVencimento < hoje ? StatusDespesa.Atrasada : StatusDespesa.EmAberto;
    }

    private void SetDescricao(string descricao)
    {
        if (string.IsNullOrWhiteSpace(descricao))
        {
            throw new ArgumentException("A descrição da despesa é obrigatória.", nameof(descricao));
        }

        Descricao = descricao.Trim();
    }

    private void SetValor(decimal valor)
    {
        if (valor <= 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(valor), "O valor da despesa deve ser maior que zero.");
        }

        Valor = valor;
    }
}