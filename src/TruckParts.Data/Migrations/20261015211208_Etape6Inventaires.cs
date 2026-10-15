using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TruckParts.Data.Migrations
{
    /// <inheritdoc />
    public partial class Etape6Inventaires : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Inventaires",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Numero = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    Libelle = table.Column<string>(type: "TEXT", maxLength: 120, nullable: false),
                    Perimetre = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    PerimetreValeur = table.Column<string>(type: "TEXT", maxLength: 40, nullable: true),
                    Statut = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    CreeLeUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    ValideLeUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    NomUtilisateur = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    NomValidePar = table.Column<string>(type: "TEXT", maxLength: 50, nullable: true),
                    Note = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Inventaires", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "LignesInventaires",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    InventaireId = table.Column<int>(type: "INTEGER", nullable: false),
                    ArticleId = table.Column<int>(type: "INTEGER", nullable: false),
                    Code = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    Designation = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    Emplacement = table.Column<string>(type: "TEXT", maxLength: 40, nullable: true),
                    OrdreParcours = table.Column<int>(type: "INTEGER", nullable: false),
                    QuantiteTheorique = table.Column<long>(type: "INTEGER", nullable: false),
                    QuantiteComptee = table.Column<long>(type: "INTEGER", nullable: true),
                    CompteeLeUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    CompteePar = table.Column<string>(type: "TEXT", maxLength: 50, nullable: true),
                    CoutUnitaire = table.Column<long>(type: "INTEGER", nullable: false),
                    Ajoutee = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LignesInventaires", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LignesInventaires_Articles_ArticleId",
                        column: x => x.ArticleId,
                        principalTable: "Articles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LignesInventaires_Inventaires_InventaireId",
                        column: x => x.InventaireId,
                        principalTable: "Inventaires",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Inventaires_Numero",
                table: "Inventaires",
                column: "Numero",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Inventaires_Statut_CreeLeUtc",
                table: "Inventaires",
                columns: new[] { "Statut", "CreeLeUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_LignesInventaires_ArticleId",
                table: "LignesInventaires",
                column: "ArticleId");

            migrationBuilder.CreateIndex(
                name: "IX_LignesInventaires_InventaireId_ArticleId",
                table: "LignesInventaires",
                columns: new[] { "InventaireId", "ArticleId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LignesInventaires");

            migrationBuilder.DropTable(
                name: "Inventaires");
        }
    }
}
