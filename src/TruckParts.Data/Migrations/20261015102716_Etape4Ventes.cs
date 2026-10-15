using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TruckParts.Data.Migrations
{
    /// <inheritdoc />
    public partial class Etape4Ventes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Documents",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Type = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    Statut = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    Numero = table.Column<string>(type: "TEXT", maxLength: 20, nullable: true),
                    CreeLeUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    DateUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ClientId = table.Column<int>(type: "INTEGER", nullable: false),
                    VehiculeClientId = table.Column<int>(type: "INTEGER", nullable: true),
                    ClientNom = table.Column<string>(type: "TEXT", maxLength: 150, nullable: false),
                    ClientAdresse = table.Column<string>(type: "TEXT", maxLength: 300, nullable: true),
                    ClientIdentifiants = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    UtilisateurId = table.Column<int>(type: "INTEGER", nullable: true),
                    NomUtilisateur = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    OrigineId = table.Column<int>(type: "INTEGER", nullable: true),
                    FactureId = table.Column<int>(type: "INTEGER", nullable: true),
                    Chiffre = table.Column<bool>(type: "INTEGER", nullable: false),
                    DateValiditeUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    DateEcheanceUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    MouvementeStock = table.Column<bool>(type: "INTEGER", nullable: false),
                    SensSolde = table.Column<int>(type: "INTEGER", nullable: false),
                    TotalBrut = table.Column<long>(type: "INTEGER", nullable: false),
                    TotalRemise = table.Column<long>(type: "INTEGER", nullable: false),
                    TotalConsigne = table.Column<long>(type: "INTEGER", nullable: false),
                    NetAPayer = table.Column<long>(type: "INTEGER", nullable: false),
                    Note = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                    NombreImpressions = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Documents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Documents_Clients_ClientId",
                        column: x => x.ClientId,
                        principalTable: "Clients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Documents_Documents_FactureId",
                        column: x => x.FactureId,
                        principalTable: "Documents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Documents_Documents_OrigineId",
                        column: x => x.OrigineId,
                        principalTable: "Documents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Documents_VehiculesClients_VehiculeClientId",
                        column: x => x.VehiculeClientId,
                        principalTable: "VehiculesClients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "SessionsCaisse",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    UtilisateurId = table.Column<int>(type: "INTEGER", nullable: false),
                    NomUtilisateur = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    OuvertureUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    FondInitial = table.Column<long>(type: "INTEGER", nullable: false),
                    ClotureUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    Attendu = table.Column<long>(type: "INTEGER", nullable: true),
                    Compte = table.Column<long>(type: "INTEGER", nullable: true),
                    Ecart = table.Column<long>(type: "INTEGER", nullable: true),
                    Note = table.Column<string>(type: "TEXT", maxLength: 300, nullable: true),
                    NumeroZ = table.Column<string>(type: "TEXT", maxLength: 20, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SessionsCaisse", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Consignes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ClientId = table.Column<int>(type: "INTEGER", nullable: false),
                    ArticleId = table.Column<int>(type: "INTEGER", nullable: false),
                    DocumentId = table.Column<int>(type: "INTEGER", nullable: false),
                    Quantite = table.Column<long>(type: "INTEGER", nullable: false),
                    Montant = table.Column<long>(type: "INTEGER", nullable: false),
                    Statut = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    DateRetourUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    MontantRembourse = table.Column<long>(type: "INTEGER", nullable: false),
                    RetourDocumentId = table.Column<int>(type: "INTEGER", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Consignes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Consignes_Articles_ArticleId",
                        column: x => x.ArticleId,
                        principalTable: "Articles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Consignes_Clients_ClientId",
                        column: x => x.ClientId,
                        principalTable: "Clients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Consignes_Documents_DocumentId",
                        column: x => x.DocumentId,
                        principalTable: "Documents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Consignes_Documents_RetourDocumentId",
                        column: x => x.RetourDocumentId,
                        principalTable: "Documents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "LignesDocuments",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    DocumentId = table.Column<int>(type: "INTEGER", nullable: false),
                    Ordre = table.Column<int>(type: "INTEGER", nullable: false),
                    ArticleId = table.Column<int>(type: "INTEGER", nullable: true),
                    Code = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    Designation = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    Reference = table.Column<string>(type: "TEXT", maxLength: 60, nullable: true),
                    Emplacement = table.Column<string>(type: "TEXT", maxLength: 30, nullable: true),
                    Quantite = table.Column<long>(type: "INTEGER", nullable: false),
                    PrixUnitaire = table.Column<long>(type: "INTEGER", nullable: false),
                    RemisePct = table.Column<long>(type: "INTEGER", nullable: false),
                    ConsigneUnitaire = table.Column<long>(type: "INTEGER", nullable: false),
                    CoutUnitaire = table.Column<long>(type: "INTEGER", nullable: false),
                    Total = table.Column<long>(type: "INTEGER", nullable: false),
                    RetourEnStock = table.Column<bool>(type: "INTEGER", nullable: false),
                    LigneOrigineId = table.Column<int>(type: "INTEGER", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LignesDocuments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LignesDocuments_Articles_ArticleId",
                        column: x => x.ArticleId,
                        principalTable: "Articles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LignesDocuments_Documents_DocumentId",
                        column: x => x.DocumentId,
                        principalTable: "Documents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Depenses",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    DateUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Categorie = table.Column<string>(type: "TEXT", maxLength: 60, nullable: false),
                    Montant = table.Column<long>(type: "INTEGER", nullable: false),
                    Mode = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    Note = table.Column<string>(type: "TEXT", maxLength: 300, nullable: true),
                    SessionCaisseId = table.Column<int>(type: "INTEGER", nullable: true),
                    UtilisateurId = table.Column<int>(type: "INTEGER", nullable: true),
                    NomUtilisateur = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Depenses", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Depenses_SessionsCaisse_SessionCaisseId",
                        column: x => x.SessionCaisseId,
                        principalTable: "SessionsCaisse",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Reglements",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Numero = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    DateUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    ClientId = table.Column<int>(type: "INTEGER", nullable: false),
                    Sens = table.Column<int>(type: "INTEGER", nullable: false),
                    Mode = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    Montant = table.Column<long>(type: "INTEGER", nullable: false),
                    NumeroCheque = table.Column<string>(type: "TEXT", maxLength: 30, nullable: true),
                    Banque = table.Column<string>(type: "TEXT", maxLength: 60, nullable: true),
                    DateEcheanceUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    SessionCaisseId = table.Column<int>(type: "INTEGER", nullable: true),
                    UtilisateurId = table.Column<int>(type: "INTEGER", nullable: true),
                    NomUtilisateur = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    Note = table.Column<string>(type: "TEXT", maxLength: 300, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Reglements", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Reglements_Clients_ClientId",
                        column: x => x.ClientId,
                        principalTable: "Clients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Reglements_SessionsCaisse_SessionCaisseId",
                        column: x => x.SessionCaisseId,
                        principalTable: "SessionsCaisse",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AffectationsReglements",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ReglementId = table.Column<int>(type: "INTEGER", nullable: false),
                    DocumentId = table.Column<int>(type: "INTEGER", nullable: false),
                    Montant = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AffectationsReglements", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AffectationsReglements_Documents_DocumentId",
                        column: x => x.DocumentId,
                        principalTable: "Documents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AffectationsReglements_Reglements_ReglementId",
                        column: x => x.ReglementId,
                        principalTable: "Reglements",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AffectationsReglements_DocumentId",
                table: "AffectationsReglements",
                column: "DocumentId");

            migrationBuilder.CreateIndex(
                name: "IX_AffectationsReglements_ReglementId",
                table: "AffectationsReglements",
                column: "ReglementId");

            migrationBuilder.CreateIndex(
                name: "IX_Consignes_ArticleId",
                table: "Consignes",
                column: "ArticleId");

            migrationBuilder.CreateIndex(
                name: "IX_Consignes_ClientId_Statut",
                table: "Consignes",
                columns: new[] { "ClientId", "Statut" });

            migrationBuilder.CreateIndex(
                name: "IX_Consignes_DocumentId",
                table: "Consignes",
                column: "DocumentId");

            migrationBuilder.CreateIndex(
                name: "IX_Consignes_RetourDocumentId",
                table: "Consignes",
                column: "RetourDocumentId");

            migrationBuilder.CreateIndex(
                name: "IX_Depenses_DateUtc",
                table: "Depenses",
                column: "DateUtc");

            migrationBuilder.CreateIndex(
                name: "IX_Depenses_SessionCaisseId",
                table: "Depenses",
                column: "SessionCaisseId");

            migrationBuilder.CreateIndex(
                name: "IX_Documents_ClientId_Statut",
                table: "Documents",
                columns: new[] { "ClientId", "Statut" });

            migrationBuilder.CreateIndex(
                name: "IX_Documents_FactureId",
                table: "Documents",
                column: "FactureId");

            migrationBuilder.CreateIndex(
                name: "IX_Documents_Numero",
                table: "Documents",
                column: "Numero",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Documents_OrigineId",
                table: "Documents",
                column: "OrigineId");

            migrationBuilder.CreateIndex(
                name: "IX_Documents_Type_Statut_DateUtc",
                table: "Documents",
                columns: new[] { "Type", "Statut", "DateUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Documents_VehiculeClientId",
                table: "Documents",
                column: "VehiculeClientId");

            migrationBuilder.CreateIndex(
                name: "IX_LignesDocuments_ArticleId",
                table: "LignesDocuments",
                column: "ArticleId");

            migrationBuilder.CreateIndex(
                name: "IX_LignesDocuments_DocumentId",
                table: "LignesDocuments",
                column: "DocumentId");

            migrationBuilder.CreateIndex(
                name: "IX_Reglements_ClientId_DateUtc",
                table: "Reglements",
                columns: new[] { "ClientId", "DateUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Reglements_Numero",
                table: "Reglements",
                column: "Numero",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Reglements_SessionCaisseId",
                table: "Reglements",
                column: "SessionCaisseId");

            migrationBuilder.CreateIndex(
                name: "IX_SessionsCaisse_UtilisateurId_ClotureUtc",
                table: "SessionsCaisse",
                columns: new[] { "UtilisateurId", "ClotureUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AffectationsReglements");

            migrationBuilder.DropTable(
                name: "Consignes");

            migrationBuilder.DropTable(
                name: "Depenses");

            migrationBuilder.DropTable(
                name: "LignesDocuments");

            migrationBuilder.DropTable(
                name: "Reglements");

            migrationBuilder.DropTable(
                name: "Documents");

            migrationBuilder.DropTable(
                name: "SessionsCaisse");
        }
    }
}
