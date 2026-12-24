using Mediator;

using RevendaApp.Domain.Enums;
using RevendaApp.Web.Features.Clientes.Emprestimos;

namespace RevendaApp.Web.Features.Clientes.Detalhe;

/// <summary>Busca os dados de um cliente para exibição/edição, incluindo saldo devedor,
/// empréstimos, produtos comprados e recompras.</summary>
/// <remarks>
/// Os <b>históricos de compras e de pagamentos</b> não fazem parte deste agregado: eles crescem
/// sem limite e são paginados por <see cref="ListarComprasClientePaginadoQuery"/> e
/// <see cref="ListarPagamentosClientePaginadoQuery"/>. Carregá-los aqui obrigaria a materializar
/// todo o histórico do cliente só para desenhar a primeira página da tela.
/// </remarks>
public sealed record ObterClienteDetalheQuery(Guid ClienteId) : IQuery<ClienteDetalheResult?>;

public sealed record ClienteDetalheResult(
    Guid Id,
    string Nome,
    string Telefone,
    string Endereco,
    decimal SaldoDevedor,
    bool Ativo,
    IReadOnlyList<EmprestimoClienteItem> Emprestimos,
    IReadOnlyList<ProdutoCompradoItem> ProdutosComprados,
    IReadOnlyList<RecompraClienteItem> Recompras)
{
    /// <summary>O plano libera Vasilhames (Prata) — sem ele a lista vem vazia e as ações ficam desabilitadas.</summary>
    public bool PermiteVasilhames { get; init; }

    /// <summary>O plano libera Recorrência (Prata) — sem ele a lista de recompra vem vazia.</summary>
    public bool PermiteRecorrencia { get; init; }
}

public sealed record PagamentoHistoricoItem(
    Guid PagamentoId,
    DateTime Data,
    decimal Valor,
    FormaPagamento FormaPagamento,
    string? Observacao);

/// <summary>Total de unidades de cada produto compradas pelo cliente, agregado por produto.</summary>
public sealed record ProdutoCompradoItem(
    Guid ProdutoId,
    string ProdutoNome,
    int QuantidadeTotal);

/// <summary>
/// Recompra atual de um produto com <see cref="RevendaApp.Domain.Entities.Produto.AvisarRecompra"/>
/// para este cliente: intervalo aprendido (dias) e data prevista da próxima compra (dia de Brasília).
/// <see cref="DiasDecorridos"/> é quantos dias se passaram desde a data prevista (negativo = ainda
/// não venceu).
/// </summary>
public sealed record RecompraClienteItem(
    Guid ProdutoId,
    string ProdutoNome,
    DateTime UltimaCompra,
    decimal IntervaloMedioDias,
    DateTime DataPrevista,
    int DiasDecorridos,
    int QuantidadeCompras);