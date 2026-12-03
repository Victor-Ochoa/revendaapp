using Microsoft.EntityFrameworkCore;

using RevendaApp.Infrastructure;

namespace RevendaApp.Web.Features.Despesas.Funcionarios;

/// <summary>
/// Validação do vínculo funcionário → usuário do sistema. A tabela do Identity não tem filtro por
/// empresa, então a checagem de tenant é manual e é a única barreira contra vincular um usuário de
/// outra empresa.
/// </summary>
internal static class FuncionarioUsuarioValidador
{
    public static async Task ValidarAsync(
        AppDbContext db,
        Guid empresaId,
        Guid? usuarioId,
        Guid? ignorarFuncionarioId,
        CancellationToken cancellationToken)
    {
        if (usuarioId is null)
        {
            return;
        }

        var usuario = await db.Users
            .Where(u => u.Id == usuarioId && u.EmpresaId == empresaId)
            .Select(u => new { u.Id })
            .FirstOrDefaultAsync(cancellationToken);

        if (usuario is null)
        {
            throw new InvalidOperationException("Usuário não pertence a esta empresa.");
        }

        var jaVinculado = await db.Funcionarios.AnyAsync(
            f => f.UsuarioId == usuarioId && f.Id != ignorarFuncionarioId, cancellationToken);

        if (jaVinculado)
        {
            throw new InvalidOperationException("Este usuário já está vinculado a outro funcionário.");
        }
    }
}