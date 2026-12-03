using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using RevendaApp.Domain.Entities;

namespace RevendaApp.Infrastructure.Configurations;

public class VeiculoConfiguration : IEntityTypeConfiguration<Veiculo>
{
    public void Configure(EntityTypeBuilder<Veiculo> builder)
    {
        builder.ToTable("Veiculos");

        builder.HasKey(v => v.Id);
        builder.Property(v => v.Id).ValueGeneratedNever();

        builder.Property(v => v.EmpresaId).IsRequired();

        builder.Property(v => v.Placa).IsRequired().HasMaxLength(10);
        builder.Property(v => v.Modelo).IsRequired().HasMaxLength(120);
        builder.Property(v => v.Marca).HasMaxLength(80);
        builder.Property(v => v.Observacao).HasMaxLength(500);
        builder.Property(v => v.Ativo).HasDefaultValue(true);

        // Placa única dentro da empresa (duas empresas podem ter a mesma placa).
        builder.HasIndex(v => new { v.EmpresaId, v.Placa }).IsUnique();
    }
}