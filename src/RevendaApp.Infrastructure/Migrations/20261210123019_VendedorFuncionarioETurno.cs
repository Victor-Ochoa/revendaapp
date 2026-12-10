using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RevendaApp.Infrastructure.Migrations;

/// <inheritdoc />
public partial class VendedorFuncionarioETurno : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "FuncionarioId",
            table: "Vendas",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<TimeOnly>(
            name: "HoraFimTurno",
            table: "Funcionarios",
            type: "time without time zone",
            nullable: true);

        migrationBuilder.AddColumn<TimeOnly>(
            name: "HoraInicioTurno",
            table: "Funcionarios",
            type: "time without time zone",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_Vendas_FuncionarioId",
            table: "Vendas",
            column: "FuncionarioId");

        migrationBuilder.AddForeignKey(
            name: "FK_Vendas_Funcionarios_FuncionarioId",
            table: "Vendas",
            column: "FuncionarioId",
            principalTable: "Funcionarios",
            principalColumn: "Id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_Vendas_Funcionarios_FuncionarioId",
            table: "Vendas");

        migrationBuilder.DropIndex(
            name: "IX_Vendas_FuncionarioId",
            table: "Vendas");

        migrationBuilder.DropColumn(
            name: "FuncionarioId",
            table: "Vendas");

        migrationBuilder.DropColumn(
            name: "HoraFimTurno",
            table: "Funcionarios");

        migrationBuilder.DropColumn(
            name: "HoraInicioTurno",
            table: "Funcionarios");
    }
}
