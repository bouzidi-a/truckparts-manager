using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TruckParts.Data.Migrations
{
    /// <inheritdoc />
    public partial class Etape7Transferts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "BonsTransfert",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Numero = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    DateUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    DepotSourceId = table.Column<int>(type: "INTEGER", nullable: false),
                    DepotSourceNom = table.Column<string>(type: "TEXT", maxLength: 80, nullable: false),
                    DepotDestinationId = table.Column<int>(type: "INTEGER", nullable: false),
                    DepotDestinationNom = table.Column<string>(type: "TEXT", maxLength: 80, nullable: false),
                    Transporteur = table.Column<string>(type: "TEXT", maxLength: 150, nullable: true),
                    Note = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                    UtilisateurId = table.Column<int>(type: "INTEGER", nullable: true),
                    NomUtilisateur = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    NombreImpressions = table.Column<int>(type: "INTEGER", nullable: false),
                    ModeleVersionId = table.Column<int>(type: "INTEGER", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BonsTransfert", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BonsTransfert_Depots_DepotDestinationId",
                        column: x => x.DepotDestinationId,
                        principalTable: "Depots",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BonsTransfert_Depots_DepotSourceId",
                        column: x => x.DepotSourceId,
                        principalTable: "Depots",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "LignesTransfert",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    BonId = table.Column<int>(type: "INTEGER", nullable: false),
                    Ordre = table.Column<int>(type: "INTEGER", nullable: false),
                    ArticleId = table.Column<int>(type: "INTEGER", nullable: false),
                    Code = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    Designation = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    Quantite = table.Column<long>(type: "INTEGER", nullable: false),
                    EmplacementSource = table.Column<string>(type: "TEXT", maxLength: 30, nullable: false),
                    EmplacementDestination = table.Column<string>(type: "TEXT", maxLength: 30, nullable: false),
                    CoutUnitaire = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LignesTransfert", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LignesTransfert_Articles_ArticleId",
                        column: x => x.ArticleId,
                        principalTable: "Articles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LignesTransfert_BonsTransfert_BonId",
                        column: x => x.BonId,
                        principalTable: "BonsTransfert",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BonsTransfert_DateUtc",
                table: "BonsTransfert",
                column: "DateUtc");

            migrationBuilder.CreateIndex(
                name: "IX_BonsTransfert_DepotDestinationId",
                table: "BonsTransfert",
                column: "DepotDestinationId");

            migrationBuilder.CreateIndex(
                name: "IX_BonsTransfert_DepotSourceId",
                table: "BonsTransfert",
                column: "DepotSourceId");

            migrationBuilder.CreateIndex(
                name: "IX_BonsTransfert_Numero",
                table: "BonsTransfert",
                column: "Numero",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LignesTransfert_ArticleId",
                table: "LignesTransfert",
                column: "ArticleId");

            migrationBuilder.CreateIndex(
                name: "IX_LignesTransfert_BonId",
                table: "LignesTransfert",
                column: "BonId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LignesTransfert");

            migrationBuilder.DropTable(
                name: "BonsTransfert");
        }
    }
}
