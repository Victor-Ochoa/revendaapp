using Mediator;

using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;

using RevendaApp.Infrastructure;
using RevendaApp.Infrastructure.Tenancy;
using RevendaApp.Web.Common;
using RevendaApp.Web.Common.Funcionarios;

namespace RevendaApp.Web.Features.Despesas.Funcionarios;

public sealed class ListarFuncionariosQueryHandler(
    AppDbContext db,
    ITenantContext tenant,
    TimeProvider? timeProvider = null,
    AuthenticationStateProvider? authStateProvider = null)
    : IQueryHandler<ListarFuncionariosQuery, IReadOnlyList<FuncionarioListItem>>
{
    public async ValueTask<IReadOnlyList<FuncionarioListItem>> Handle(
        ListarFuncionariosQuery query, CancellationToken cancellationToken)
    {
        var empresaId = tenant.EmpresaIdRequerida("listar funcionários");

        var funcionarios = await db.Funcionarios
            .AsNoTracking()
            .Where(f => query.IncluirInativos || f.Ativo)
            .OrderBy(f => f.Nome)
            .Select(f => new { f.Id, f.Nome, f.Cargo, f.Descricao, f.Foto, f.UsuarioId, f.Ativo, f.HoraInicioTurno, f.HoraFimTurno })
            .ToListAsync(cancellationToken);

        // O Identity não é filtrado por empresa: o e-mail do usuário vinculado é buscado com filtro
        // explícito de EmpresaId, para não expor (nem consultar) usuário de outra empresa.
        var ids = funcionarios
            .Where(f => f.UsuarioId is not null)
            .Select(f => f.UsuarioId!.Value)
            .Distinct()
            .ToList();

        var emails = ids.Count == 0
            ? new Dictionary<Guid, string?>()
            : await db.Users
                .Where(u => ids.Contains(u.Id) && u.EmpresaId == empresaId)
                .ToDictionaryAsync(u => u.Id, u => u.Email, cancellationToken);

        // Seletor da venda: quem está no turno agora vem primeiro; dentro do grupo, por nome.
        var usuarioId = query.ParaVenda && authStateProvider is not null
            ? (await UsuarioAtual.ObterAsync(authStateProvider, db, cancellationToken)).Id
            : null;
        var agora = TimeOnly.FromDateTime(
            BrasilTimeZone.ParaBrasilia((timeProvider ?? TimeProvider.System).GetUtcNow().UtcDateTime));

        return funcionarios
            .Select(f => new FuncionarioListItem(
                f.Id, f.Nome, f.Cargo, f.Foto, f.UsuarioId,
                f.UsuarioId is { } uid && emails.TryGetValue(uid, out var email) ? email : null,
                f.Ativo,
                f.Descricao,
                f.HoraInicioTurno,
                f.HoraFimTurno,
                query.ParaVenda && usuarioId is { } atual && f.UsuarioId == atual))
            .OrderByDescending(item => query.ParaVenda
                && TurnoFuncionario.EstaAtivoAgora(item.HoraInicioTurno, item.HoraFimTurno, agora))
            .ThenBy(item => item.Nome)
            .ToList();
    }
}