using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TruckParts.Data.Migrations
{
    /// <inheritdoc />
    public partial class Etape5Achats : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DocumentsAchats",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Type = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    Statut = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    Numero = table.Column<string>(type: "TEXT", maxLength: 20, nullable: true),
                    CreeLeUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    DateUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    FournisseurId = table.Column<int>(type: "INTEGER", nullable: true),
                    FournisseurNom = table.Column<string>(type: "TEXT", maxLength: 150, nullable: false),
                    ReferenceFournisseur = table.Column<string>(type: "TEXT", maxLength: 60, nullable: true),
                    CommandeId = table.Column<int>(type: "INTEGER", nullable: true),
                    FactureId = table.Column<int>(type: "INTEGER", nullable: true),
                    Cloturee = table.Column<bool>(type: "INTEGER", nullable: false),
                    DateEcheanceUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    DateLivraisonPrevueUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    Devise = table.Column<string>(type: "TEXT", maxLength: 10, nullable: false),
                    TauxChange = table.Column<long>(type: "INTEGER", nullable: false),
                    TotalMarchandise = table.Column<long>(type: "INTEGER", nullable: false),
                    TotalFrais = table.Column<long>(type: "INTEGER", nullable: false),
                    FraisFournisseur = table.Column<long>(type: "INTEGER", nullable: false),
                    Montant = table.Column<long>(type: "INTEGER", nullable: false),
                    SensSolde = table.Column<int>(type: "INTEGER", nullable: false),
                    MouvementeStock = table.Column<bool>(type: "INTEGER", nullable: false),
                    MontantFacture = table.Column<long>(type: "INTEGER", nullable: true),
                    Motif = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    Note = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                    UtilisateurId = table.Column<int>(type: "INTEGER", nullable: true),
                    NomUtilisateur = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    NombreImpressions = table.Column<int>(type: "INTEGER", nullable: false),
                    ModeleVersionId = table.Column<int>(type: "INTEGER", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DocumentsAchats", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DocumentsAchats_DocumentsAchats_CommandeId",
                        column: x => x.CommandeId,
                        principalTable: "DocumentsAchats",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DocumentsAchats_DocumentsAchats_FactureId",
                        column: x => x.FactureId,
                        principalTable: "DocumentsAchats",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DocumentsAchats_Fournisseurs_FournisseurId",
                        column: x => x.FournisseurId,
                        principalTable: "Fournisseurs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DocumentsAchats_ModelesVersions_ModeleVersionId",
                        column: x => x.ModeleVersionId,
                        principalTable: "ModelesVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReglementsFournisseurs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Numero = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    DateUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    FournisseurId = table.Column<int>(type: "INTEGER", nullable: false),
                    Sens = table.Column<int>(type: "INTEGER", nullable: false),
                    Mode = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    Montant = table.Column<long>(type: "INTEGER", nullable: false),
                    NumeroCheque = table.Column<string>(type: "TEXT", maxLength: 40, nullable: true),
                    Banque = table.Column<string>(type: "TEXT", maxLength: 80, nullable: true),
                    DateEcheanceUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    SessionCaisseId = table.Column<int>(type: "INTEGER", nullable: true),
                    UtilisateurId = table.Column<int>(type: "INTEGER", nullable: true),
                    NomUtilisateur = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    Note = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReglementsFournisseurs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ReglementsFournisseurs_Fournisseurs_FournisseurId",
                        column: x => x.FournisseurId,
                        principalTable: "Fournisseurs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReglementsFournisseurs_SessionsCaisse_SessionCaisseId",
                        column: x => x.SessionCaisseId,
                        principalTable: "SessionsCaisse",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FraisApproche",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    DocumentId = table.Column<int>(type: "INTEGER", nullable: false),
                    Type = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    Libelle = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    Montant = table.Column<long>(type: "INTEGER", nullable: false),
                    Repartition = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    PayeAuFournisseur = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FraisApproche", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FraisApproche_DocumentsAchats_DocumentId",
                        column: x => x.DocumentId,
                        principalTable: "DocumentsAchats",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "LignesAchats",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    DocumentId = table.Column<int>(type: "INTEGER", nullable: false),
                    Ordre = table.Column<int>(type: "INTEGER", nullable: false),
                    ArticleId = table.Column<int>(type: "INTEGER", nullable: true),
                    Code = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    Designation = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    ReferenceFournisseur = table.Column<string>(type: "TEXT", maxLength: 60, nullable: true),
                    Quantite = table.Column<long>(type: "INTEGER", nullable: false),
                    PrixUnitaire = table.Column<long>(type: "INTEGER", nullable: false),
                    RemisePct = table.Column<long>(type: "INTEGER", nullable: false),
                    Total = table.Column<long>(type: "INTEGER", nullable: false),
                    Frais = table.Column<long>(type: "INTEGER", nullable: false),
                    CoutUnitaire = table.Column<long>(type: "INTEGER", nullable: false),
                    PoidsUnitaireKg = table.Column<long>(type: "INTEGER", nullable: false),
                    Emplacement = table.Column<string>(type: "TEXT", maxLength: 40, nullable: true),
                    LigneCommandeId = table.Column<int>(type: "INTEGER", nullable: true),
                    MouvementeStock = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LignesAchats", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LignesAchats_Articles_ArticleId",
                        column: x => x.ArticleId,
                        principalTable: "Articles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LignesAchats_DocumentsAchats_DocumentId",
                        column: x => x.DocumentId,
                        principalTable: "DocumentsAchats",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AffectationsReglementsFournisseurs",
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
                    table.PrimaryKey("PK_AffectationsReglementsFournisseurs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AffectationsReglementsFournisseurs_DocumentsAchats_DocumentId",
                        column: x => x.DocumentId,
                        principalTable: "DocumentsAchats",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AffectationsReglementsFournisseurs_ReglementsFournisseurs_ReglementId",
                        column: x => x.ReglementId,
                        principalTable: "ReglementsFournisseurs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AffectationsReglementsFournisseurs_DocumentId",
                table: "AffectationsReglementsFournisseurs",
                column: "DocumentId");

            migrationBuilder.CreateIndex(
                name: "IX_AffectationsReglementsFournisseurs_ReglementId",
                table: "AffectationsReglementsFournisseurs",
                column: "ReglementId");

            migrationBuilder.CreateIndex(
                name: "IX_DocumentsAchats_CommandeId",
                table: "DocumentsAchats",
                column: "CommandeId");

            migrationBuilder.CreateIndex(
                name: "IX_DocumentsAchats_FactureId",
                table: "DocumentsAchats",
                column: "FactureId");

            migrationBuilder.CreateIndex(
                name: "IX_DocumentsAchats_FournisseurId_Statut",
                table: "DocumentsAchats",
                columns: new[] { "FournisseurId", "Statut" });

            migrationBuilder.CreateIndex(
                name: "IX_DocumentsAchats_ModeleVersionId",
                table: "DocumentsAchats",
                column: "ModeleVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_DocumentsAchats_Numero",
                table: "DocumentsAchats",
                column: "Numero",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DocumentsAchats_Type_Statut_DateUtc",
                table: "DocumentsAchats",
                columns: new[] { "Type", "Statut", "DateUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_FraisApproche_DocumentId",
                table: "FraisApproche",
                column: "DocumentId");

            migrationBuilder.CreateIndex(
                name: "IX_LignesAchats_ArticleId",
                table: "LignesAchats",
                column: "ArticleId");

            migrationBuilder.CreateIndex(
                name: "IX_LignesAchats_DocumentId",
                table: "LignesAchats",
                column: "DocumentId");

            migrationBuilder.CreateIndex(
                name: "IX_LignesAchats_LigneCommandeId",
                table: "LignesAchats",
                column: "LigneCommandeId");

            migrationBuilder.CreateIndex(
                name: "IX_ReglementsFournisseurs_FournisseurId_DateUtc",
                table: "ReglementsFournisseurs",
                columns: new[] { "FournisseurId", "DateUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ReglementsFournisseurs_Numero",
                table: "ReglementsFournisseurs",
                column: "Numero",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReglementsFournisseurs_SessionCaisseId",
                table: "ReglementsFournisseurs",
                column: "SessionCaisseId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AffectationsReglementsFournisseurs");

            migrationBuilder.DropTable(
                name: "FraisApproche");

            migrationBuilder.DropTable(
                name: "LignesAchats");

            migrationBuilder.DropTable(
                name: "ReglementsFournisseurs");

            migrationBuilder.DropTable(
                name: "DocumentsAchats");
        }
    }
}
