using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Prestamos.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PreciosYAvisos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "AvisoVencimiento",
                table: "Tenants",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "PrecioAnual",
                table: "LimitesPlan",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 290m);

            migrationBuilder.AddColumn<decimal>(
                name: "PrecioMensual",
                table: "LimitesPlan",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 29m);

            migrationBuilder.AddColumn<string>(
                name: "Whatsapp",
                table: "LimitesPlan",
                type: "varchar(15)",
                unicode: false,
                maxLength: 15,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Yape",
                table: "LimitesPlan",
                type: "varchar(15)",
                unicode: false,
                maxLength: 15,
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AvisoVencimiento",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "PrecioAnual",
                table: "LimitesPlan");

            migrationBuilder.DropColumn(
                name: "PrecioMensual",
                table: "LimitesPlan");

            migrationBuilder.DropColumn(
                name: "Whatsapp",
                table: "LimitesPlan");

            migrationBuilder.DropColumn(
                name: "Yape",
                table: "LimitesPlan");
        }
    }
}
