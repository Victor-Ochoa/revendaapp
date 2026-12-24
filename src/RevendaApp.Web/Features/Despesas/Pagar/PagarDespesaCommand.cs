using Mediator;

using RevendaApp.Domain.Enums;
using RevendaApp.Web.Common.Planos;

namespace RevendaApp.Web.Features.Despesas.Pagar;

/// <summary>Marca a despesa como paga na data informada. Restrito a administradores.</summary>
public sealed record PagarDespesaCommand(Guid Id, DateOnly DataPagamento) : ICommand<bool>, IExigeModuloPlano
{
    public ModuloPlano Modulo => ModuloPlano.Despesas;
}

/// <summary>Desfaz o pagamento (a despesa volta a ficar em aberto). Restrito a administradores.</summary>
public sealed record ReabrirDespesaCommand(Guid Id) : ICommand<bool>, IExigeModuloPlano
{
    public ModuloPlano Modulo => ModuloPlano.Despesas;
}