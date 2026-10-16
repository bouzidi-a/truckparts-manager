using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TruckParts.Data.Migrations
{
    /// <inheritdoc />
    public partial class Etape7Acomptes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "TotalAcomptes",
                table: "Documents",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0L);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "TotalAcomptes",
                table: "Documents");
        }
    }
}
