using Mediator;

using RevendaApp.Domain.Enums;
using RevendaApp.Web.Common.Planos;

namespace RevendaApp.Web.Features.Clientes.Emprestimos;

/// <summary>
/// Lista os empréstimos de vasilhame <b>em aberto</b> (DevolvidoEm nulo) de um cliente,
/// agrupados por produto. Quando o mesmo produto tem vários empréstimos abertos, o item
/// consolida a quantidade (saldo em aberto total) e a data do empréstimo mais antigo.
/// </summary>
public sealed record ObterEmprestimosClienteQuery(Guid ClienteId) : IQuery<IReadOnlyList<EmprestimoClienteItem>>, IExigeModuloPlano
{
    public ModuloPlano Modulo => ModuloPlano.Vasilhames;
}

public sealed record EmprestimoClienteItem(
    Guid ProdutoId,
    string ProdutoNome,
    int Quantidade,
    DateTime Data);