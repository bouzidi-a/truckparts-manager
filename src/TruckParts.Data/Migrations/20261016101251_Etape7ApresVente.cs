using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TruckParts.Data.Migrations
{
    /// <inheritdoc />
    public partial class Etape7ApresVente : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CertificatsGarantie",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Numero = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    DocumentId = table.Column<int>(type: "INTEGER", nullable: false),
                    DocumentNumero = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    LigneDocumentId = table.Column<int>(type: "INTEGER", nullable: false),
                    ArticleId = table.Column<int>(type: "INTEGER", nullable: true),
                    Code = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    Designation = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    Reference = table.Column<string>(type: "TEXT", maxLength: 60, nullable: true),
                    ClientId = table.Column<int>(type: "INTEGER", nullable: false),
                    ClientNom = table.Column<string>(type: "TEXT", maxLength: 150, nullable: false),
                    NumeroSerie = table.Column<string>(type: "TEXT", maxLength: 60, nullable: true),
                    DateDebutUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Mois = table.Column<int>(type: "INTEGER", nullable: false),
                    DateFinUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Conditions = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: false),
                    NomUtilisateur = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    CreeLeUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    NombreImpressions = table.Column<int>(type: "INTEGER", nullable: false),
                    ModeleVersionId = table.Column<int>(type: "INTEGER", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CertificatsGarantie", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CertificatsGarantie_Clients_ClientId",
                        column: x => x.ClientId,
                        principalTable: "Clients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CertificatsGarantie_Documents_DocumentId",
                        column: x => x.DocumentId,
                        principalTable: "Documents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RelancesClients",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ClientId = table.Column<int>(type: "INTEGER", nullable: false),
                    Niveau = table.Column<int>(type: "INTEGER", nullable: false),
                    DateUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    MontantEchu = table.Column<long>(type: "INTEGER", nullable: false),
                    Documents = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: false),
                    NomUtilisateur = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    ModeleVersionId = table.Column<int>(type: "INTEGER", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RelancesClients", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RelancesClients_Clients_ClientId",
                        column: x => x.ClientId,
                        principalTable: "Clients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CertificatsGarantie_ClientId",
                table: "CertificatsGarantie",
                column: "ClientId");

            migrationBuilder.CreateIndex(
                name: "IX_CertificatsGarantie_DocumentId",
                table: "CertificatsGarantie",
                column: "DocumentId");

            migrationBuilder.CreateIndex(
                name: "IX_CertificatsGarantie_LigneDocumentId",
                table: "CertificatsGarantie",
                column: "LigneDocumentId");

            migrationBuilder.CreateIndex(
                name: "IX_CertificatsGarantie_Numero",
                table: "CertificatsGarantie",
                column: "Numero",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CertificatsGarantie_NumeroSerie",
                table: "CertificatsGarantie",
                column: "NumeroSerie");

            migrationBuilder.CreateIndex(
                name: "IX_RelancesClients_ClientId_DateUtc",
                table: "RelancesClients",
                columns: new[] { "ClientId", "DateUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CertificatsGarantie");

            migrationBuilder.DropTable(
                name: "RelancesClients");
        }
    }
}
