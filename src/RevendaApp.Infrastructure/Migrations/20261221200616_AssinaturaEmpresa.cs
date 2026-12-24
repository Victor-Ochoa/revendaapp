using System;

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RevendaApp.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261221200616_AssinaturaEmpresa : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "Isento",
            table: "Empresas",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<int>(
            name: "Plano",
            table: "Empresas",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<decimal>(
            name: "ValorMensal",
            table: "Empresas",
            type: "numeric(18,2)",
            precision: 18,
            scale: 2,
            nullable: false,
            defaultValue: 0m);

        migrationBuilder.AddColumn<DateTime>(
            name: "VencimentoEm",
            table: "Empresas",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "FaturasAssinatura",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                EmpresaId = table.Column<Guid>(type: "uuid", nullable: false),
                Competencia = table.Column<string>(type: "character varying(7)", maxLength: 7, nullable: false),
                Valor = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                VencimentoEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                PagoEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                Observacao = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                CriadaEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_FaturasAssinatura", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_FaturasAssinatura_EmpresaId_Competencia",
            table: "FaturasAssinatura",
            columns: new[] { "EmpresaId", "Competencia" });

        migrationBuilder.CreateIndex(
            name: "IX_FaturasAssinatura_PagoEm_VencimentoEm",
            table: "FaturasAssinatura",
            columns: new[] { "PagoEm", "VencimentoEm" });

        // Backfill: as empresas que já existiam antes do recurso de assinatura usavam o app sem
        // cobrança e sem limite. Marcá-las como isentas (Ouro) preserva o acesso delas — inclusive
        // o cliente em produção — em vez de rebaixá-las ao plano Grátis e bloquear despesas/fiado.
        // É uma execução ÚNICA: empresas criadas depois desta migração nascem Grátis e não são
        // tocadas por este UPDATE.
        migrationBuilder.Sql(
            """
            UPDATE "Empresas"
            SET "Plano" = 2, "Isento" = true
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "FaturasAssinatura");

        migrationBuilder.DropColumn(
            name: "Isento",
            table: "Empresas");

        migrationBuilder.DropColumn(
            name: "Plano",
            table: "Empresas");

        migrationBuilder.DropColumn(
            name: "ValorMensal",
            table: "Empresas");

        migrationBuilder.DropColumn(
            name: "VencimentoEm",
            table: "Empresas");
    }
}