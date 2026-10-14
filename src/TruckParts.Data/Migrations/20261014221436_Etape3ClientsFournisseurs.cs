using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TruckParts.Data.Migrations
{
    /// <inheritdoc />
    public partial class Etape3ClientsFournisseurs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Clients",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Code = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false, collation: "NOCASE"),
                    Type = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    Nom = table.Column<string>(type: "TEXT", maxLength: 150, nullable: false),
                    NomRecherche = table.Column<string>(type: "TEXT", maxLength: 150, nullable: false),
                    FormeJuridique = table.Column<string>(type: "TEXT", maxLength: 40, nullable: true),
                    Activite = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    Contact = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    Telephone = table.Column<string>(type: "TEXT", maxLength: 30, nullable: true),
                    Telephone2 = table.Column<string>(type: "TEXT", maxLength: 30, nullable: true),
                    TelephonesRecherche = table.Column<string>(type: "TEXT", maxLength: 70, nullable: false),
                    Email = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    Adresse = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    Ville = table.Column<string>(type: "TEXT", maxLength: 80, nullable: true),
                    Rc = table.Column<string>(type: "TEXT", maxLength: 30, nullable: true),
                    Nif = table.Column<string>(type: "TEXT", maxLength: 30, nullable: true),
                    Nis = table.Column<string>(type: "TEXT", maxLength: 30, nullable: true),
                    Ai = table.Column<string>(type: "TEXT", maxLength: 30, nullable: true),
                    NiveauPrix = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    RemisePct = table.Column<long>(type: "INTEGER", nullable: false),
                    PlafondCredit = table.Column<long>(type: "INTEGER", nullable: false),
                    DelaiPaiementJours = table.Column<int>(type: "INTEGER", nullable: false),
                    Bloque = table.Column<bool>(type: "INTEGER", nullable: false),
                    SoldeInitial = table.Column<long>(type: "INTEGER", nullable: false),
                    EstComptoir = table.Column<bool>(type: "INTEGER", nullable: false),
                    Notes = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: true),
                    Actif = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreeLeUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    ModifieLeUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Clients", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Fournisseurs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Code = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false, collation: "NOCASE"),
                    Nom = table.Column<string>(type: "TEXT", maxLength: 150, nullable: false),
                    NomRecherche = table.Column<string>(type: "TEXT", maxLength: 150, nullable: false),
                    Contact = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    Telephone = table.Column<string>(type: "TEXT", maxLength: 30, nullable: true),
                    Telephone2 = table.Column<string>(type: "TEXT", maxLength: 30, nullable: true),
                    TelephonesRecherche = table.Column<string>(type: "TEXT", maxLength: 70, nullable: false),
                    Email = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    Adresse = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    Ville = table.Column<string>(type: "TEXT", maxLength: 80, nullable: true),
                    Pays = table.Column<string>(type: "TEXT", maxLength: 60, nullable: false),
                    EstImport = table.Column<bool>(type: "INTEGER", nullable: false),
                    Devise = table.Column<string>(type: "TEXT", maxLength: 5, nullable: false),
                    DelaiLivraisonJours = table.Column<int>(type: "INTEGER", nullable: false),
                    ConditionsPaiement = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    Rc = table.Column<string>(type: "TEXT", maxLength: 30, nullable: true),
                    Nif = table.Column<string>(type: "TEXT", maxLength: 30, nullable: true),
                    Nis = table.Column<string>(type: "TEXT", maxLength: 30, nullable: true),
                    Ai = table.Column<string>(type: "TEXT", maxLength: 30, nullable: true),
                    Rib = table.Column<string>(type: "TEXT", maxLength: 40, nullable: true),
                    SoldeInitial = table.Column<long>(type: "INTEGER", nullable: false),
                    Notes = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: true),
                    Actif = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreeLeUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    ModifieLeUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Fournisseurs", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ClientFavoris",
                columns: table => new
                {
                    ClientId = table.Column<int>(type: "INTEGER", nullable: false),
                    ArticleId = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ClientFavoris", x => new { x.ClientId, x.ArticleId });
                    table.ForeignKey(
                        name: "FK_ClientFavoris_Articles_ArticleId",
                        column: x => x.ArticleId,
                        principalTable: "Articles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ClientFavoris_Clients_ClientId",
                        column: x => x.ClientId,
                        principalTable: "Clients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "VehiculesClients",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ClientId = table.Column<int>(type: "INTEGER", nullable: false),
                    ModeleVehiculeId = table.Column<int>(type: "INTEGER", nullable: true),
                    Immatriculation = table.Column<string>(type: "TEXT", maxLength: 30, nullable: true),
                    ImmatriculationRecherche = table.Column<string>(type: "TEXT", maxLength: 30, nullable: false),
                    Vin = table.Column<string>(type: "TEXT", maxLength: 30, nullable: true),
                    NumeroParc = table.Column<string>(type: "TEXT", maxLength: 20, nullable: true),
                    Annee = table.Column<int>(type: "INTEGER", nullable: true),
                    Moteur = table.Column<string>(type: "TEXT", maxLength: 60, nullable: true),
                    Notes = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VehiculesClients", x => x.Id);
                    table.ForeignKey(
                        name: "FK_VehiculesClients_Clients_ClientId",
                        column: x => x.ClientId,
                        principalTable: "Clients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_VehiculesClients_ModelesVehicules_ModeleVehiculeId",
                        column: x => x.ModeleVehiculeId,
                        principalTable: "ModelesVehicules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ArticleFournisseurs",
                columns: table => new
                {
                    ArticleId = table.Column<int>(type: "INTEGER", nullable: false),
                    FournisseurId = table.Column<int>(type: "INTEGER", nullable: false),
                    ReferenceFournisseur = table.Column<string>(type: "TEXT", maxLength: 60, nullable: true),
                    ReferenceNormalisee = table.Column<string>(type: "TEXT", maxLength: 60, nullable: false),
                    DernierPrix = table.Column<long>(type: "INTEGER", nullable: false),
                    DelaiJours = table.Column<int>(type: "INTEGER", nullable: true),
                    Prefere = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ArticleFournisseurs", x => new { x.ArticleId, x.FournisseurId });
                    table.ForeignKey(
                        name: "FK_ArticleFournisseurs_Articles_ArticleId",
                        column: x => x.ArticleId,
                        principalTable: "Articles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ArticleFournisseurs_Fournisseurs_FournisseurId",
                        column: x => x.FournisseurId,
                        principalTable: "Fournisseurs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ArticleFournisseurs_FournisseurId",
                table: "ArticleFournisseurs",
                column: "FournisseurId");

            migrationBuilder.CreateIndex(
                name: "IX_ArticleFournisseurs_ReferenceNormalisee",
                table: "ArticleFournisseurs",
                column: "ReferenceNormalisee");

            migrationBuilder.CreateIndex(
                name: "IX_ClientFavoris_ArticleId",
                table: "ClientFavoris",
                column: "ArticleId");

            migrationBuilder.CreateIndex(
                name: "IX_Clients_Code",
                table: "Clients",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Clients_NomRecherche",
                table: "Clients",
                column: "NomRecherche");

            migrationBuilder.CreateIndex(
                name: "IX_Fournisseurs_Code",
                table: "Fournisseurs",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Fournisseurs_NomRecherche",
                table: "Fournisseurs",
                column: "NomRecherche");

            migrationBuilder.CreateIndex(
                name: "IX_VehiculesClients_ClientId",
                table: "VehiculesClients",
                column: "ClientId");

            migrationBuilder.CreateIndex(
                name: "IX_VehiculesClients_ImmatriculationRecherche",
                table: "VehiculesClients",
                column: "ImmatriculationRecherche");

            migrationBuilder.CreateIndex(
                name: "IX_VehiculesClients_ModeleVehiculeId",
                table: "VehiculesClients",
                column: "ModeleVehiculeId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ArticleFournisseurs");

            migrationBuilder.DropTable(
                name: "ClientFavoris");

            migrationBuilder.DropTable(
                name: "VehiculesClients");

            migrationBuilder.DropTable(
                name: "Fournisseurs");

            migrationBuilder.DropTable(
                name: "Clients");
        }
    }
}
