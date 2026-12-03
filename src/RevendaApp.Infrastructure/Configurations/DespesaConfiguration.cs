using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using RevendaApp.Domain.Entities;

namespace RevendaApp.Infrastructure.Configurations;

public class DespesaConfiguration : IEntityTypeConfiguration<Despesa>
{
    public void Configure(EntityTypeBuilder<Despesa> builder)
    {
        builder.ToTable("Despesas");

        builder.HasKey(d => d.Id);
        builder.Property(d => d.Id).ValueGeneratedNever();

        builder.Property(d => d.EmpresaId).IsRequired();

        builder.Property(d => d.Descricao).IsRequired().HasMaxLength(300);
        builder.Property(d => d.Valor).HasPrecision(18, 2);
        builder.Property(d => d.QuemLancouNome).IsRequired().HasMaxLength(200);
        builder.Property(d => d.Observacao).HasMaxLength(500);

        // Tipo é obrigatório; os vínculos são opcionais e Restrict (não apagar cadastro em uso).
        builder.HasOne(d => d.TipoDespesa)
            .WithMany()
            .HasForeignKey(d => d.TipoDespesaId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(d => d.Veiculo)
            .WithMany()
            .HasForeignKey(d => d.VeiculoId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(d => d.Funcionario)
            .WithMany()
            .HasForeignKey(d => d.FuncionarioId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(d => d.Produto)
            .WithMany()
            .HasForeignKey(d => d.ProdutoId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Ignore(d => d.EstaPaga);

        builder.HasIndex(d => new { d.EmpresaId, d.DataVencimento });
        builder.HasIndex(d => new { d.EmpresaId, d.DataPagamento });
        builder.HasIndex(d => new { d.EmpresaId, d.ExcluidaEm });
        builder.HasIndex(d => new { d.EmpresaId, d.TipoDespesaId });
        builder.HasIndex(d => new { d.EmpresaId, d.QuemLancouUsuarioId });
    }
}