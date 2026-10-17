using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TruckParts.Data.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class OptionArabe : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Langue",
                table: "Utilisateurs",
                type: "citext",
                maxLength: 5,
                nullable: false,
                defaultValue: "fr");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Langue",
                table: "Utilisateurs");
        }
    }
}
