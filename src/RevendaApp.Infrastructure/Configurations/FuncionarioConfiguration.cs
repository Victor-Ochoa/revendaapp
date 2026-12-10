using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using RevendaApp.Domain.Entities;

namespace RevendaApp.Infrastructure.Configurations;

public class FuncionarioConfiguration : IEntityTypeConfiguration<Funcionario>
{
    public void Configure(EntityTypeBuilder<Funcionario> builder)
    {
        builder.ToTable("Funcionarios");

        builder.HasKey(f => f.Id);
        builder.Property(f => f.Id).ValueGeneratedNever();

        builder.Property(f => f.EmpresaId).IsRequired();

        builder.Property(f => f.Nome).IsRequired().HasMaxLength(150);
        builder.Property(f => f.Cargo).IsRequired().HasMaxLength(100);
        builder.Property(f => f.Descricao).HasMaxLength(500);
        builder.Property(f => f.Ativo).HasDefaultValue(true);

        // Turno opcional (hora local da empresa). Ambos os lados ou nenhum (regra no domínio).
        builder.Property(f => f.HoraInicioTurno);
        builder.Property(f => f.HoraFimTurno);

        // UsuarioId é apenas um valor de referência: não há FK para AspNetUsers de propósito.
        // A tabela do Identity não é filtrada por empresa; a validação de que o usuário pertence
        // à mesma empresa (e não está vinculado a outro funcionário) é feita no handler.
        builder.HasIndex(f => new { f.EmpresaId, f.Nome });
    }
}