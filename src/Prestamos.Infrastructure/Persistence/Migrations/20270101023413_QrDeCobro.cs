using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Prestamos.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class QrDeCobro : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<byte[]>(
                name: "Qr",
                table: "LimitesPlan",
                type: "varbinary(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "QrTipo",
                table: "LimitesPlan",
                type: "varchar(20)",
                unicode: false,
                maxLength: 20,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Qr",
                table: "LimitesPlan");

            migrationBuilder.DropColumn(
                name: "QrTipo",
                table: "LimitesPlan");
        }
    }
}
