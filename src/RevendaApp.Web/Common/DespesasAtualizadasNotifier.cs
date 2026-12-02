namespace RevendaApp.Web.Common;

/// <summary>
/// Notifica componentes do mesmo circuito Blazor Server (serviço scoped) de que as despesas
/// mudaram, permitindo que a Home (dashboard) e a tela de despesas se atualizem sem recarregar.
/// Segue o mesmo padrão de <see cref="VendasAtualizadasNotifier"/>.
/// </summary>
public sealed class DespesasAtualizadasNotifier
{
    private event Func<Task>? _despesasAtualizadas;

    /// <summary>
    /// Notifica e aguarda todos os inscritos (sequencialmente), garantindo que consultas disparadas
    /// por outros componentes do mesmo circuito concluam antes do chamador seguir usando o mesmo
    /// <c>AppDbContext</c> scoped.
    /// </summary>
    public async Task NotificarDespesaAtualizada()
    {
        if (_despesasAtualizadas is null)
        {
            return;
        }

        foreach (var handler in _despesasAtualizadas.GetInvocationList().Cast<Func<Task>>())
        {
            await handler();
        }
    }

    public IDisposable Subscribe(Func<Task> handler)
    {
        _despesasAtualizadas += handler;
        return new Unsubscriber(this, handler);
    }

    private sealed class Unsubscriber(DespesasAtualizadasNotifier owner, Func<Task> handler) : IDisposable
    {
        public void Dispose() => owner._despesasAtualizadas -= handler;
    }
}