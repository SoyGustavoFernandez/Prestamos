using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Prestamos.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InteresCondonado : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "InteresCondonado",
                table: "Cuotas",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "InteresCondonado",
                table: "AplicacionesPago",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "InteresCondonado",
                table: "Cuotas");

            migrationBuilder.DropColumn(
                name: "InteresCondonado",
                table: "AplicacionesPago");
        }
    }
}
