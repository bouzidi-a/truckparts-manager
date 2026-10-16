using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace TruckParts.Data.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class OptionTarifsFournisseurs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TarifsFournisseurs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    FournisseurId = table.Column<int>(type: "integer", nullable: false),
                    NomFichier = table.Column<string>(type: "citext", maxLength: 200, nullable: false),
                    DateUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    Devise = table.Column<string>(type: "citext", maxLength: 5, nullable: false),
                    TauxChange = table.Column<long>(type: "bigint", nullable: false),
                    NombreLignes = table.Column<int>(type: "integer", nullable: false),
                    NomUtilisateur = table.Column<string>(type: "citext", maxLength: 50, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TarifsFournisseurs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TarifsFournisseurs_Fournisseurs_FournisseurId",
                        column: x => x.FournisseurId,
                        principalTable: "Fournisseurs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "LignesTarifsFournisseurs",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    TarifId = table.Column<int>(type: "integer", nullable: false),
                    Reference = table.Column<string>(type: "citext", maxLength: 60, nullable: false),
                    ReferenceNormalisee = table.Column<string>(type: "citext", maxLength: 60, nullable: false),
                    Designation = table.Column<string>(type: "citext", maxLength: 200, nullable: false),
                    DesignationRecherche = table.Column<string>(type: "citext", maxLength: 200, nullable: false),
                    Marque = table.Column<string>(type: "citext", maxLength: 80, nullable: true),
                    ReferencesOE = table.Column<string>(type: "citext", maxLength: 300, nullable: true),
                    ReferencesOENormalisees = table.Column<string>(type: "citext", maxLength: 320, nullable: false),
                    Prix = table.Column<long>(type: "bigint", nullable: false),
                    PrixDA = table.Column<long>(type: "bigint", nullable: false),
                    Conditionnement = table.Column<long>(type: "bigint", nullable: true),
                    Disponibilite = table.Column<string>(type: "citext", maxLength: 40, nullable: true),
                    ArticleId = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LignesTarifsFournisseurs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LignesTarifsFournisseurs_Articles_ArticleId",
                        column: x => x.ArticleId,
                        principalTable: "Articles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_LignesTarifsFournisseurs_TarifsFournisseurs_TarifId",
                        column: x => x.TarifId,
                        principalTable: "TarifsFournisseurs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_LignesTarifsFournisseurs_ArticleId",
                table: "LignesTarifsFournisseurs",
                column: "ArticleId");

            migrationBuilder.CreateIndex(
                name: "IX_LignesTarifsFournisseurs_ReferenceNormalisee",
                table: "LignesTarifsFournisseurs",
                column: "ReferenceNormalisee");

            migrationBuilder.CreateIndex(
                name: "IX_LignesTarifsFournisseurs_TarifId",
                table: "LignesTarifsFournisseurs",
                column: "TarifId");

            migrationBuilder.CreateIndex(
                name: "IX_TarifsFournisseurs_FournisseurId",
                table: "TarifsFournisseurs",
                column: "FournisseurId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LignesTarifsFournisseurs");

            migrationBuilder.DropTable(
                name: "TarifsFournisseurs");
        }
    }
}
