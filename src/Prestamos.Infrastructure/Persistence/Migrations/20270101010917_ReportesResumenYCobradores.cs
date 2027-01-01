using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Prestamos.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ReportesResumenYCobradores : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "ResumenDesde",
                table: "Tenants",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ResumenPorCorreo",
                table: "Tenants",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateOnly>(
                name: "UltimoResumen",
                table: "Tenants",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CobradorId",
                table: "Clientes",
                type: "uniqueidentifier",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ResumenDesde",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "ResumenPorCorreo",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "UltimoResumen",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "CobradorId",
                table: "Clientes");
        }
    }
}
