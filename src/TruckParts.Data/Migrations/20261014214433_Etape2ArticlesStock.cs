using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TruckParts.Data.Migrations
{
    /// <inheritdoc />
    public partial class Etape2ArticlesStock : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Depots",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Code = table.Column<string>(type: "TEXT", maxLength: 10, nullable: false, collation: "NOCASE"),
                    Nom = table.Column<string>(type: "TEXT", maxLength: 80, nullable: false),
                    Adresse = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    Actif = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Depots", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Familles",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Nom = table.Column<string>(type: "TEXT", maxLength: 80, nullable: false, collation: "NOCASE"),
                    ParentId = table.Column<int>(type: "INTEGER", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Familles", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Familles_Familles_ParentId",
                        column: x => x.ParentId,
                        principalTable: "Familles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MarquesFabricants",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Nom = table.Column<string>(type: "TEXT", maxLength: 80, nullable: false, collation: "NOCASE")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MarquesFabricants", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MarquesVehicules",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Nom = table.Column<string>(type: "TEXT", maxLength: 80, nullable: false, collation: "NOCASE")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MarquesVehicules", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Zones",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    DepotId = table.Column<int>(type: "INTEGER", nullable: false),
                    Code = table.Column<string>(type: "TEXT", maxLength: 10, nullable: false, collation: "NOCASE"),
                    Nom = table.Column<string>(type: "TEXT", maxLength: 80, nullable: false),
                    Type = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    Vendable = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Zones", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Zones_Depots_DepotId",
                        column: x => x.DepotId,
                        principalTable: "Depots",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Articles",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Code = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false, collation: "NOCASE"),
                    CodeNormalise = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    Designation = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    DesignationRecherche = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    FamilleId = table.Column<int>(type: "INTEGER", nullable: true),
                    MarqueFabricantId = table.Column<int>(type: "INTEGER", nullable: true),
                    Etat = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    Unite = table.Column<string>(type: "TEXT", maxLength: 10, nullable: false),
                    CodeBarres = table.Column<string>(type: "TEXT", maxLength: 40, nullable: true),
                    GarantieMois = table.Column<int>(type: "INTEGER", nullable: false),
                    PoidsKg = table.Column<long>(type: "INTEGER", nullable: true),
                    Photo = table.Column<string>(type: "TEXT", maxLength: 260, nullable: true),
                    Notes = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: true),
                    PrixAchatDernier = table.Column<long>(type: "INTEGER", nullable: false),
                    Pmp = table.Column<long>(type: "INTEGER", nullable: false),
                    PrixDetail = table.Column<long>(type: "INTEGER", nullable: false),
                    PrixGarage = table.Column<long>(type: "INTEGER", nullable: false),
                    PrixRevendeur = table.Column<long>(type: "INTEGER", nullable: false),
                    MontantConsigne = table.Column<long>(type: "INTEGER", nullable: false),
                    EstKit = table.Column<bool>(type: "INTEGER", nullable: false),
                    StockQte = table.Column<long>(type: "INTEGER", nullable: false),
                    StockMin = table.Column<long>(type: "INTEGER", nullable: false),
                    StockMax = table.Column<long>(type: "INTEGER", nullable: false),
                    Actif = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreeLeUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    ModifieLeUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Articles", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Articles_Familles_FamilleId",
                        column: x => x.FamilleId,
                        principalTable: "Familles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Articles_MarquesFabricants_MarqueFabricantId",
                        column: x => x.MarqueFabricantId,
                        principalTable: "MarquesFabricants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ModelesVehicules",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    MarqueVehiculeId = table.Column<int>(type: "INTEGER", nullable: false),
                    Nom = table.Column<string>(type: "TEXT", maxLength: 80, nullable: false, collation: "NOCASE"),
                    Moteur = table.Column<string>(type: "TEXT", maxLength: 80, nullable: true),
                    Puissance = table.Column<string>(type: "TEXT", maxLength: 40, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ModelesVehicules", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ModelesVehicules_MarquesVehicules_MarqueVehiculeId",
                        column: x => x.MarqueVehiculeId,
                        principalTable: "MarquesVehicules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Emplacements",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    DepotId = table.Column<int>(type: "INTEGER", nullable: false),
                    ZoneId = table.Column<int>(type: "INTEGER", nullable: false),
                    Code = table.Column<string>(type: "TEXT", maxLength: 30, nullable: false, collation: "NOCASE"),
                    Allee = table.Column<string>(type: "TEXT", maxLength: 10, nullable: true),
                    Travee = table.Column<string>(type: "TEXT", maxLength: 4, nullable: true),
                    Niveau = table.Column<string>(type: "TEXT", maxLength: 4, nullable: true),
                    Casier = table.Column<string>(type: "TEXT", maxLength: 4, nullable: true),
                    OrdreParcours = table.Column<int>(type: "INTEGER", nullable: false),
                    PoidsMax = table.Column<long>(type: "INTEGER", nullable: true),
                    Actif = table.Column<bool>(type: "INTEGER", nullable: false),
                    Notes = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Emplacements", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Emplacements_Depots_DepotId",
                        column: x => x.DepotId,
                        principalTable: "Depots",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Emplacements_Zones_ZoneId",
                        column: x => x.ZoneId,
                        principalTable: "Zones",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ArticleReferences",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ArticleId = table.Column<int>(type: "INTEGER", nullable: false),
                    Type = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    Marque = table.Column<string>(type: "TEXT", maxLength: 80, nullable: false),
                    Numero = table.Column<string>(type: "TEXT", maxLength: 60, nullable: false),
                    NumeroNormalise = table.Column<string>(type: "TEXT", maxLength: 60, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ArticleReferences", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ArticleReferences_Articles_ArticleId",
                        column: x => x.ArticleId,
                        principalTable: "Articles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "KitComposants",
                columns: table => new
                {
                    KitId = table.Column<int>(type: "INTEGER", nullable: false),
                    ComposantId = table.Column<int>(type: "INTEGER", nullable: false),
                    Quantite = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_KitComposants", x => new { x.KitId, x.ComposantId });
                    table.ForeignKey(
                        name: "FK_KitComposants_Articles_ComposantId",
                        column: x => x.ComposantId,
                        principalTable: "Articles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_KitComposants_Articles_KitId",
                        column: x => x.KitId,
                        principalTable: "Articles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "MouvementsStock",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ArticleId = table.Column<int>(type: "INTEGER", nullable: false),
                    DateUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Type = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    Quantite = table.Column<long>(type: "INTEGER", nullable: false),
                    StockApres = table.Column<long>(type: "INTEGER", nullable: false),
                    CoutUnitaire = table.Column<long>(type: "INTEGER", nullable: false),
                    Document = table.Column<string>(type: "TEXT", maxLength: 40, nullable: true),
                    Motif = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    EmplacementSourceId = table.Column<int>(type: "INTEGER", nullable: true),
                    EmplacementDestinationId = table.Column<int>(type: "INTEGER", nullable: true),
                    UtilisateurId = table.Column<int>(type: "INTEGER", nullable: true),
                    NomUtilisateur = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MouvementsStock", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MouvementsStock_Articles_ArticleId",
                        column: x => x.ArticleId,
                        principalTable: "Articles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ArticleCompatibilites",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ArticleId = table.Column<int>(type: "INTEGER", nullable: false),
                    ModeleVehiculeId = table.Column<int>(type: "INTEGER", nullable: false),
                    AnneeDebut = table.Column<int>(type: "INTEGER", nullable: true),
                    AnneeFin = table.Column<int>(type: "INTEGER", nullable: true),
                    Note = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ArticleCompatibilites", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ArticleCompatibilites_Articles_ArticleId",
                        column: x => x.ArticleId,
                        principalTable: "Articles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ArticleCompatibilites_ModelesVehicules_ModeleVehiculeId",
                        column: x => x.ModeleVehiculeId,
                        principalTable: "ModelesVehicules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ArticleEmplacements",
                columns: table => new
                {
                    ArticleId = table.Column<int>(type: "INTEGER", nullable: false),
                    EmplacementId = table.Column<int>(type: "INTEGER", nullable: false),
                    Principal = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ArticleEmplacements", x => new { x.ArticleId, x.EmplacementId });
                    table.ForeignKey(
                        name: "FK_ArticleEmplacements_Articles_ArticleId",
                        column: x => x.ArticleId,
                        principalTable: "Articles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ArticleEmplacements_Emplacements_EmplacementId",
                        column: x => x.EmplacementId,
                        principalTable: "Emplacements",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ArticleCompatibilites_ArticleId",
                table: "ArticleCompatibilites",
                column: "ArticleId");

            migrationBuilder.CreateIndex(
                name: "IX_ArticleCompatibilites_ModeleVehiculeId",
                table: "ArticleCompatibilites",
                column: "ModeleVehiculeId");

            migrationBuilder.CreateIndex(
                name: "IX_ArticleEmplacements_EmplacementId",
                table: "ArticleEmplacements",
                column: "EmplacementId");

            migrationBuilder.CreateIndex(
                name: "IX_ArticleReferences_ArticleId",
                table: "ArticleReferences",
                column: "ArticleId");

            migrationBuilder.CreateIndex(
                name: "IX_ArticleReferences_NumeroNormalise",
                table: "ArticleReferences",
                column: "NumeroNormalise");

            migrationBuilder.CreateIndex(
                name: "IX_Articles_Code",
                table: "Articles",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Articles_CodeBarres",
                table: "Articles",
                column: "CodeBarres");

            migrationBuilder.CreateIndex(
                name: "IX_Articles_CodeNormalise",
                table: "Articles",
                column: "CodeNormalise");

            migrationBuilder.CreateIndex(
                name: "IX_Articles_FamilleId",
                table: "Articles",
                column: "FamilleId");

            migrationBuilder.CreateIndex(
                name: "IX_Articles_MarqueFabricantId",
                table: "Articles",
                column: "MarqueFabricantId");

            migrationBuilder.CreateIndex(
                name: "IX_Depots_Code",
                table: "Depots",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Emplacements_DepotId_Code",
                table: "Emplacements",
                columns: new[] { "DepotId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Emplacements_ZoneId",
                table: "Emplacements",
                column: "ZoneId");

            migrationBuilder.CreateIndex(
                name: "IX_Familles_ParentId_Nom",
                table: "Familles",
                columns: new[] { "ParentId", "Nom" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_KitComposants_ComposantId",
                table: "KitComposants",
                column: "ComposantId");

            migrationBuilder.CreateIndex(
                name: "IX_MarquesFabricants_Nom",
                table: "MarquesFabricants",
                column: "Nom",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MarquesVehicules_Nom",
                table: "MarquesVehicules",
                column: "Nom",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ModelesVehicules_MarqueVehiculeId_Nom",
                table: "ModelesVehicules",
                columns: new[] { "MarqueVehiculeId", "Nom" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MouvementsStock_ArticleId_DateUtc",
                table: "MouvementsStock",
                columns: new[] { "ArticleId", "DateUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_MouvementsStock_DateUtc",
                table: "MouvementsStock",
                column: "DateUtc");

            migrationBuilder.CreateIndex(
                name: "IX_Zones_DepotId_Code",
                table: "Zones",
                columns: new[] { "DepotId", "Code" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ArticleCompatibilites");

            migrationBuilder.DropTable(
                name: "ArticleEmplacements");

            migrationBuilder.DropTable(
                name: "ArticleReferences");

            migrationBuilder.DropTable(
                name: "KitComposants");

            migrationBuilder.DropTable(
                name: "MouvementsStock");

            migrationBuilder.DropTable(
                name: "ModelesVehicules");

            migrationBuilder.DropTable(
                name: "Emplacements");

            migrationBuilder.DropTable(
                name: "Articles");

            migrationBuilder.DropTable(
                name: "MarquesVehicules");

            migrationBuilder.DropTable(
                name: "Zones");

            migrationBuilder.DropTable(
                name: "Familles");

            migrationBuilder.DropTable(
                name: "MarquesFabricants");

            migrationBuilder.DropTable(
                name: "Depots");
        }
    }
}
