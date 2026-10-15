using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TruckParts.Data.Migrations
{
    /// <inheritdoc />
    public partial class Etape4bModelesImpression : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ModeleVersionId",
                table: "Documents",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ModelesDocuments",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Nom = table.Column<string>(type: "TEXT", maxLength: 80, nullable: false),
                    Type = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    ParDefaut = table.Column<bool>(type: "INTEGER", nullable: false),
                    Actif = table.Column<bool>(type: "INTEGER", nullable: false),
                    VersionCourante = table.Column<int>(type: "INTEGER", nullable: false),
                    Depart = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    CreeLeUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ModelesDocuments", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ModelesVersions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ModeleId = table.Column<int>(type: "INTEGER", nullable: false),
                    Numero = table.Column<int>(type: "INTEGER", nullable: false),
                    Contenu = table.Column<string>(type: "TEXT", nullable: false),
                    NomUtilisateur = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    CreeLeUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ModelesVersions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ModelesVersions_ModelesDocuments_ModeleId",
                        column: x => x.ModeleId,
                        principalTable: "ModelesDocuments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Documents_ModeleVersionId",
                table: "Documents",
                column: "ModeleVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_ModelesDocuments_Type_Actif",
                table: "ModelesDocuments",
                columns: new[] { "Type", "Actif" });

            migrationBuilder.CreateIndex(
                name: "IX_ModelesVersions_ModeleId_Numero",
                table: "ModelesVersions",
                columns: new[] { "ModeleId", "Numero" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Documents_ModelesVersions_ModeleVersionId",
                table: "Documents",
                column: "ModeleVersionId",
                principalTable: "ModelesVersions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Documents_ModelesVersions_ModeleVersionId",
                table: "Documents");

            migrationBuilder.DropTable(
                name: "ModelesVersions");

            migrationBuilder.DropTable(
                name: "ModelesDocuments");

            migrationBuilder.DropIndex(
                name: "IX_Documents_ModeleVersionId",
                table: "Documents");

            migrationBuilder.DropColumn(
                name: "ModeleVersionId",
                table: "Documents");
        }
    }
}
