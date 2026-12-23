using Microsoft.EntityFrameworkCore;

using RevendaApp.Domain.Assinatura;
using RevendaApp.Domain.Entities;
using RevendaApp.Domain.Enums;
using RevendaApp.Infrastructure;
using RevendaApp.Infrastructure.Tenancy;

namespace RevendaApp.Web.Common.Planos;

/// <summary>
/// Implementação scoped de <see cref="IAssinaturaContext"/>: carrega a <see cref="Empresa"/> do
/// tenant uma vez e resolve plano/status a partir dela.
/// </summary>
/// <remarks>
/// <para>
/// <b>Fail-closed antes de carregar:</b> até <see cref="ObterAsync"/> rodar, o contexto assume o
/// plano mais restritivo (<see cref="PlanoAssinatura.Gratis"/>) e status
/// <see cref="StatusAssinatura.Vencida"/>. Se alguém consultar sem carregar, a resposta é "não
/// pode" — nunca "pode".
/// </para>
/// <para>
/// <b>Modo central libera tudo</b> (empresa nula): o super admin não é cliente e não pode ser
/// bloqueado pelo próprio produto; a central já tem suas guardas (<c>EhSuperAdmin</c>).
/// </para>
/// <para>
/// O "hoje" vem do <see cref="TimeProvider"/> injetado e é convertido para o dia civil de
/// Brasília — a mesma referência de <c>StatusDespesaHelper</c>.
/// </para>
/// </remarks>
public sealed class AssinaturaContext(AppDbContext db, ITenantContext tenant, TimeProvider timeProvider)
    : IAssinaturaContext
{
    private Empresa? _empresa;
    private bool _carregada;

    /// <inheritdoc />
    public PlanoAssinatura Plano { get; private set; } = PlanoAssinatura.Gratis;

    /// <inheritdoc />
    public StatusAssinatura Status { get; private set; } = StatusAssinatura.Vencida;

    /// <inheritdoc />
    public bool PodeEscrever => StatusAssinaturaHelper.PermiteEscrita(Status);

    /// <inheritdoc />
    public bool ModoCentral { get; private set; }

    /// <inheritdoc />
    public bool PermiteModulo(ModuloPlano modulo) => PlanoDefinicao.Obter(Plano).Permite(modulo);

    /// <inheritdoc />
    public async ValueTask<Empresa?> ObterAsync(CancellationToken cancellationToken = default)
    {
        if (_carregada)
        {
            return _empresa;
        }

        _carregada = true;

        if (tenant.EmpresaId is not { } id)
        {
            // Modo central: super admin sem empresa — libera tudo.
            ModoCentral = true;
            Plano = PlanoAssinatura.Ouro;
            Status = StatusAssinatura.Isenta;
            return null;
        }

        _empresa = await db.Set<Empresa>()
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == id, cancellationToken);

        if (_empresa is null)
        {
            // Empresa sumiu entre o login e a operação: fail-closed (não escreve).
            return null;
        }

        Plano = _empresa.Plano;
        Status = StatusAssinaturaHelper.Calcular(
            _empresa.Plano,
            _empresa.VencimentoEm is { } vencimento
                ? DateOnly.FromDateTime(BrasilTimeZone.ParaBrasilia(vencimento))
                : null,
            _empresa.Isento,
            DateOnly.FromDateTime(BrasilTimeZone.ParaBrasilia(timeProvider.GetUtcNow().UtcDateTime)));

        return _empresa;
    }
}