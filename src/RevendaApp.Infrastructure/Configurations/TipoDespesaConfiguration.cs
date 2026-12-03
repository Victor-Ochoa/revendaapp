using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using RevendaApp.Domain.Entities;

namespace RevendaApp.Infrastructure.Configurations;

public class TipoDespesaConfiguration : IEntityTypeConfiguration<TipoDespesa>
{
    public void Configure(EntityTypeBuilder<TipoDespesa> builder)
    {
        builder.ToTable("TiposDespesa");

        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).ValueGeneratedNever();

        builder.Property(t => t.EmpresaId).IsRequired();

        builder.Property(t => t.Nome).IsRequired().HasMaxLength(120);
        builder.Property(t => t.NomeNormalizado).IsRequired().HasMaxLength(120);
        builder.Property(t => t.Vinculo).HasConversion<string>().HasMaxLength(20);
        builder.Property(t => t.Ativo).HasDefaultValue(true);

        // Nome único por empresa, case-insensitive (via NomeNormalizado em minúsculas).
        builder.HasIndex(t => new { t.EmpresaId, t.NomeNormalizado }).IsUnique();
    }
}