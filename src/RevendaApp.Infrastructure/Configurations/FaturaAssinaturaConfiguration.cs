using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using RevendaApp.Domain.Entities;

namespace RevendaApp.Infrastructure.Configurations;

/// <summary>
/// Mapeamento de <see cref="FaturaAssinatura"/>: tabela <c>FaturasAssinatura</c>, <b>global</b>.
/// </summary>
/// <remarks>
/// Sem FK para <c>Empresas</c> pelo mesmo motivo de <c>RegistroAuditoria</c>: a fatura é histórico
/// financeiro e sobrevive a qualquer mudança cadastral da empresa. Sem filtro global — a central lê
/// tudo; a empresa filtra explicitamente por <c>EmpresaId</c>.
/// </remarks>
public class FaturaAssinaturaConfiguration : IEntityTypeConfiguration<FaturaAssinatura>
{
    public void Configure(EntityTypeBuilder<FaturaAssinatura> builder)
    {
        builder.ToTable("FaturasAssinatura");

        builder.HasKey(f => f.Id);
        builder.Property(f => f.Id).ValueGeneratedNever();

        builder.Property(f => f.EmpresaId).IsRequired();
        builder.Property(f => f.Competencia).IsRequired().HasMaxLength(7);
        builder.Property(f => f.Valor).HasPrecision(18, 2);
        builder.Property(f => f.VencimentoEm).IsRequired();
        builder.Property(f => f.PagoEm);
        builder.Property(f => f.Observacao).HasMaxLength(500);
        builder.Property(f => f.CriadaEm).IsRequired();

        // Consultas: histórico por empresa (tela da central) e faturas em aberto por vencimento.
        builder.HasIndex(f => new { f.EmpresaId, f.Competencia });
        builder.HasIndex(f => new { f.PagoEm, f.VencimentoEm });
    }
}