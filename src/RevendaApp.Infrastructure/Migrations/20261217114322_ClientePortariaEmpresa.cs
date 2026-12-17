using System;

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RevendaApp.Infrastructure.Migrations;

/// <inheritdoc />
public partial class ClientePortariaEmpresa : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "ClientePortariaId",
            table: "Empresas",
            type: "uuid",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "ClientePortariaId",
            table: "Empresas");
    }
}