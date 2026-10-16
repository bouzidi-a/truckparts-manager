using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace TruckParts.Data.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class Initiale : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:PostgresExtension:citext", ",,");

            migrationBuilder.CreateTable(
                name: "Clients",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Code = table.Column<string>(type: "citext", maxLength: 20, nullable: false),
                    Type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Nom = table.Column<string>(type: "citext", maxLength: 150, nullable: false),
                    NomRecherche = table.Column<string>(type: "citext", maxLength: 150, nullable: false),
                    FormeJuridique = table.Column<string>(type: "citext", maxLength: 40, nullable: true),
                    Activite = table.Column<string>(type: "citext", maxLength: 100, nullable: true),
                    Contact = table.Column<string>(type: "citext", maxLength: 100, nullable: true),
                    Telephone = table.Column<string>(type: "citext", maxLength: 30, nullable: true),
                    Telephone2 = table.Column<string>(type: "citext", maxLength: 30, nullable: true),
                    TelephonesRecherche = table.Column<string>(type: "citext", maxLength: 70, nullable: false),
                    Email = table.Column<string>(type: "citext", maxLength: 100, nullable: true),
                    Adresse = table.Column<string>(type: "citext", maxLength: 200, nullable: true),
                    Ville = table.Column<string>(type: "citext", maxLength: 80, nullable: true),
                    Rc = table.Column<string>(type: "citext", maxLength: 30, nullable: true),
                    Nif = table.Column<string>(type: "citext", maxLength: 30, nullable: true),
                    Nis = table.Column<string>(type: "citext", maxLength: 30, nullable: true),
                    Ai = table.Column<string>(type: "citext", maxLength: 30, nullable: true),
                    NiveauPrix = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    RemisePct = table.Column<long>(type: "bigint", nullable: false),
                    PlafondCredit = table.Column<long>(type: "bigint", nullable: false),
                    DelaiPaiementJours = table.Column<int>(type: "integer", nullable: false),
                    Bloque = table.Column<bool>(type: "boolean", nullable: false),
                    SoldeInitial = table.Column<long>(type: "bigint", nullable: false),
                    EstComptoir = table.Column<bool>(type: "boolean", nullable: false),
                    Notes = table.Column<string>(type: "citext", maxLength: 2000, nullable: true),
                    Actif = table.Column<bool>(type: "boolean", nullable: false),
                    CreeLeUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    ModifieLeUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Clients", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Compteurs",
                columns: table => new
                {
                    TypeDocument = table.Column<string>(type: "citext", maxLength: 10, nullable: false),
                    Annee = table.Column<int>(type: "integer", nullable: false),
                    Version = table.Column<int>(type: "integer", nullable: false),
                    Dernier = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Compteurs", x => new { x.TypeDocument, x.Annee });
                });

            migrationBuilder.CreateTable(
                name: "Depots",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Code = table.Column<string>(type: "citext", maxLength: 10, nullable: false),
                    Nom = table.Column<string>(type: "citext", maxLength: 80, nullable: false),
                    Adresse = table.Column<string>(type: "citext", maxLength: 200, nullable: true),
                    Actif = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Depots", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Familles",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Nom = table.Column<string>(type: "citext", maxLength: 80, nullable: false),
                    ParentId = table.Column<int>(type: "integer", nullable: true)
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
                name: "Fournisseurs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Code = table.Column<string>(type: "citext", maxLength: 20, nullable: false),
                    Nom = table.Column<string>(type: "citext", maxLength: 150, nullable: false),
                    NomRecherche = table.Column<string>(type: "citext", maxLength: 150, nullable: false),
                    Contact = table.Column<string>(type: "citext", maxLength: 100, nullable: true),
                    Telephone = table.Column<string>(type: "citext", maxLength: 30, nullable: true),
                    Telephone2 = table.Column<string>(type: "citext", maxLength: 30, nullable: true),
                    TelephonesRecherche = table.Column<string>(type: "citext", maxLength: 70, nullable: false),
                    Email = table.Column<string>(type: "citext", maxLength: 100, nullable: true),
                    Adresse = table.Column<string>(type: "citext", maxLength: 200, nullable: true),
                    Ville = table.Column<string>(type: "citext", maxLength: 80, nullable: true),
                    Pays = table.Column<string>(type: "citext", maxLength: 60, nullable: false),
                    EstImport = table.Column<bool>(type: "boolean", nullable: false),
                    Devise = table.Column<string>(type: "citext", maxLength: 5, nullable: false),
                    DelaiLivraisonJours = table.Column<int>(type: "integer", nullable: false),
                    ConditionsPaiement = table.Column<string>(type: "citext", maxLength: 200, nullable: true),
                    Rc = table.Column<string>(type: "citext", maxLength: 30, nullable: true),
                    Nif = table.Column<string>(type: "citext", maxLength: 30, nullable: true),
                    Nis = table.Column<string>(type: "citext", maxLength: 30, nullable: true),
                    Ai = table.Column<string>(type: "citext", maxLength: 30, nullable: true),
                    Rib = table.Column<string>(type: "citext", maxLength: 40, nullable: true),
                    SoldeInitial = table.Column<long>(type: "bigint", nullable: false),
                    Notes = table.Column<string>(type: "citext", maxLength: 2000, nullable: true),
                    Actif = table.Column<bool>(type: "boolean", nullable: false),
                    CreeLeUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    ModifieLeUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Fournisseurs", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Images",
                columns: table => new
                {
                    Nom = table.Column<string>(type: "citext", maxLength: 120, nullable: false),
                    Contenu = table.Column<byte[]>(type: "bytea", nullable: false),
                    ModifieeLeUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Images", x => x.Nom);
                });

            migrationBuilder.CreateTable(
                name: "Inventaires",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Numero = table.Column<string>(type: "citext", maxLength: 20, nullable: false),
                    Libelle = table.Column<string>(type: "citext", maxLength: 120, nullable: false),
                    Perimetre = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    PerimetreValeur = table.Column<string>(type: "citext", maxLength: 40, nullable: true),
                    Statut = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    CreeLeUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    ValideLeUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    NomUtilisateur = table.Column<string>(type: "citext", maxLength: 50, nullable: false),
                    NomValidePar = table.Column<string>(type: "citext", maxLength: 50, nullable: true),
                    Note = table.Column<string>(type: "citext", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Inventaires", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "JournalAudit",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    DateUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    UtilisateurId = table.Column<int>(type: "integer", nullable: true),
                    NomUtilisateur = table.Column<string>(type: "citext", maxLength: 50, nullable: false),
                    Action = table.Column<string>(type: "citext", maxLength: 80, nullable: false),
                    Entite = table.Column<string>(type: "citext", maxLength: 60, nullable: false),
                    EntiteId = table.Column<string>(type: "citext", maxLength: 60, nullable: true),
                    Details = table.Column<string>(type: "citext", nullable: true),
                    Poste = table.Column<string>(type: "citext", maxLength: 60, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_JournalAudit", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MarquesFabricants",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Nom = table.Column<string>(type: "citext", maxLength: 80, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MarquesFabricants", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MarquesVehicules",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Nom = table.Column<string>(type: "citext", maxLength: 80, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MarquesVehicules", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ModelesDocuments",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Nom = table.Column<string>(type: "citext", maxLength: 80, nullable: false),
                    Type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    ParDefaut = table.Column<bool>(type: "boolean", nullable: false),
                    Actif = table.Column<bool>(type: "boolean", nullable: false),
                    VersionCourante = table.Column<int>(type: "integer", nullable: false),
                    Depart = table.Column<string>(type: "citext", maxLength: 20, nullable: false),
                    CreeLeUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ModelesDocuments", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Parametres",
                columns: table => new
                {
                    Cle = table.Column<string>(type: "citext", maxLength: 100, nullable: false),
                    Valeur = table.Column<string>(type: "citext", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Parametres", x => x.Cle);
                });

            migrationBuilder.CreateTable(
                name: "Roles",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Code = table.Column<string>(type: "citext", maxLength: 30, nullable: false),
                    Nom = table.Column<string>(type: "citext", maxLength: 60, nullable: false),
                    Systeme = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Roles", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SessionsCaisse",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    UtilisateurId = table.Column<int>(type: "integer", nullable: false),
                    NomUtilisateur = table.Column<string>(type: "citext", maxLength: 50, nullable: false),
                    OuvertureUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    FondInitial = table.Column<long>(type: "bigint", nullable: false),
                    ClotureUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    Attendu = table.Column<long>(type: "bigint", nullable: true),
                    Compte = table.Column<long>(type: "bigint", nullable: true),
                    Ecart = table.Column<long>(type: "bigint", nullable: true),
                    Note = table.Column<string>(type: "citext", maxLength: 300, nullable: true),
                    NumeroZ = table.Column<string>(type: "citext", maxLength: 20, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SessionsCaisse", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RelancesClients",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ClientId = table.Column<int>(type: "integer", nullable: false),
                    Niveau = table.Column<int>(type: "integer", nullable: false),
                    DateUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    MontantEchu = table.Column<long>(type: "bigint", nullable: false),
                    Documents = table.Column<string>(type: "citext", maxLength: 1000, nullable: false),
                    NomUtilisateur = table.Column<string>(type: "citext", maxLength: 50, nullable: false),
                    ModeleVersionId = table.Column<int>(type: "integer", nullable: true)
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

            migrationBuilder.CreateTable(
                name: "BonsTransfert",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Numero = table.Column<string>(type: "citext", maxLength: 20, nullable: false),
                    DateUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    DepotSourceId = table.Column<int>(type: "integer", nullable: false),
                    DepotSourceNom = table.Column<string>(type: "citext", maxLength: 80, nullable: false),
                    DepotDestinationId = table.Column<int>(type: "integer", nullable: false),
                    DepotDestinationNom = table.Column<string>(type: "citext", maxLength: 80, nullable: false),
                    Transporteur = table.Column<string>(type: "citext", maxLength: 150, nullable: true),
                    Note = table.Column<string>(type: "citext", maxLength: 1000, nullable: true),
                    UtilisateurId = table.Column<int>(type: "integer", nullable: true),
                    NomUtilisateur = table.Column<string>(type: "citext", maxLength: 50, nullable: false),
                    NombreImpressions = table.Column<int>(type: "integer", nullable: false),
                    ModeleVersionId = table.Column<int>(type: "integer", nullable: true)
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
                name: "Zones",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    DepotId = table.Column<int>(type: "integer", nullable: false),
                    Code = table.Column<string>(type: "citext", maxLength: 10, nullable: false),
                    Nom = table.Column<string>(type: "citext", maxLength: 80, nullable: false),
                    Type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Vendable = table.Column<bool>(type: "boolean", nullable: false)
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
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Version = table.Column<int>(type: "integer", nullable: false),
                    Code = table.Column<string>(type: "citext", maxLength: 40, nullable: false),
                    CodeNormalise = table.Column<string>(type: "citext", maxLength: 40, nullable: false),
                    Designation = table.Column<string>(type: "citext", maxLength: 200, nullable: false),
                    DesignationRecherche = table.Column<string>(type: "citext", maxLength: 200, nullable: false),
                    FamilleId = table.Column<int>(type: "integer", nullable: true),
                    MarqueFabricantId = table.Column<int>(type: "integer", nullable: true),
                    Etat = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Unite = table.Column<string>(type: "citext", maxLength: 10, nullable: false),
                    CodeBarres = table.Column<string>(type: "citext", maxLength: 40, nullable: true),
                    GarantieMois = table.Column<int>(type: "integer", nullable: false),
                    PoidsKg = table.Column<long>(type: "bigint", nullable: true),
                    Photo = table.Column<string>(type: "citext", maxLength: 260, nullable: true),
                    Notes = table.Column<string>(type: "citext", maxLength: 2000, nullable: true),
                    PrixAchatDernier = table.Column<long>(type: "bigint", nullable: false),
                    Pmp = table.Column<long>(type: "bigint", nullable: false),
                    PrixDetail = table.Column<long>(type: "bigint", nullable: false),
                    PrixGarage = table.Column<long>(type: "bigint", nullable: false),
                    PrixRevendeur = table.Column<long>(type: "bigint", nullable: false),
                    MontantConsigne = table.Column<long>(type: "bigint", nullable: false),
                    EstKit = table.Column<bool>(type: "boolean", nullable: false),
                    StockQte = table.Column<long>(type: "bigint", nullable: false),
                    StockMin = table.Column<long>(type: "bigint", nullable: false),
                    StockMax = table.Column<long>(type: "bigint", nullable: false),
                    Actif = table.Column<bool>(type: "boolean", nullable: false),
                    CreeLeUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    ModifieLeUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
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
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    MarqueVehiculeId = table.Column<int>(type: "integer", nullable: false),
                    Nom = table.Column<string>(type: "citext", maxLength: 80, nullable: false),
                    Moteur = table.Column<string>(type: "citext", maxLength: 80, nullable: true),
                    Puissance = table.Column<string>(type: "citext", maxLength: 40, nullable: true)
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
                name: "ModelesVersions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ModeleId = table.Column<int>(type: "integer", nullable: false),
                    Numero = table.Column<int>(type: "integer", nullable: false),
                    Contenu = table.Column<string>(type: "citext", nullable: false),
                    NomUtilisateur = table.Column<string>(type: "citext", maxLength: 50, nullable: false),
                    CreeLeUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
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

            migrationBuilder.CreateTable(
                name: "RolePermissions",
                columns: table => new
                {
                    RoleId = table.Column<int>(type: "integer", nullable: false),
                    Permission = table.Column<string>(type: "citext", maxLength: 60, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RolePermissions", x => new { x.RoleId, x.Permission });
                    table.ForeignKey(
                        name: "FK_RolePermissions_Roles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "Roles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Utilisateurs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    NomUtilisateur = table.Column<string>(type: "citext", maxLength: 50, nullable: false),
                    NomComplet = table.Column<string>(type: "citext", maxLength: 100, nullable: false),
                    MotDePasseHash = table.Column<string>(type: "citext", maxLength: 200, nullable: false),
                    Actif = table.Column<bool>(type: "boolean", nullable: false),
                    DoitChangerMotDePasse = table.Column<bool>(type: "boolean", nullable: false),
                    RoleId = table.Column<int>(type: "integer", nullable: false),
                    CreeLeUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    DerniereConnexionUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Utilisateurs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Utilisateurs_Roles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "Roles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Depenses",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    DateUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    Categorie = table.Column<string>(type: "citext", maxLength: 60, nullable: false),
                    Montant = table.Column<long>(type: "bigint", nullable: false),
                    Mode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Note = table.Column<string>(type: "citext", maxLength: 300, nullable: true),
                    SessionCaisseId = table.Column<int>(type: "integer", nullable: true),
                    UtilisateurId = table.Column<int>(type: "integer", nullable: true),
                    NomUtilisateur = table.Column<string>(type: "citext", maxLength: 50, nullable: false)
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
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Numero = table.Column<string>(type: "citext", maxLength: 20, nullable: false),
                    DateUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    ClientId = table.Column<int>(type: "integer", nullable: false),
                    Sens = table.Column<int>(type: "integer", nullable: false),
                    Mode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Montant = table.Column<long>(type: "bigint", nullable: false),
                    NumeroCheque = table.Column<string>(type: "citext", maxLength: 30, nullable: true),
                    Banque = table.Column<string>(type: "citext", maxLength: 60, nullable: true),
                    DateEcheanceUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    SessionCaisseId = table.Column<int>(type: "integer", nullable: true),
                    UtilisateurId = table.Column<int>(type: "integer", nullable: true),
                    NomUtilisateur = table.Column<string>(type: "citext", maxLength: 50, nullable: false),
                    Note = table.Column<string>(type: "citext", maxLength: 300, nullable: true)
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
                name: "ReglementsFournisseurs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Numero = table.Column<string>(type: "citext", maxLength: 20, nullable: false),
                    DateUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    FournisseurId = table.Column<int>(type: "integer", nullable: false),
                    Sens = table.Column<int>(type: "integer", nullable: false),
                    Mode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Montant = table.Column<long>(type: "bigint", nullable: false),
                    NumeroCheque = table.Column<string>(type: "citext", maxLength: 40, nullable: true),
                    Banque = table.Column<string>(type: "citext", maxLength: 80, nullable: true),
                    DateEcheanceUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    SessionCaisseId = table.Column<int>(type: "integer", nullable: true),
                    UtilisateurId = table.Column<int>(type: "integer", nullable: true),
                    NomUtilisateur = table.Column<string>(type: "citext", maxLength: 50, nullable: false),
                    Note = table.Column<string>(type: "citext", maxLength: 500, nullable: true)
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
                name: "Emplacements",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    DepotId = table.Column<int>(type: "integer", nullable: false),
                    ZoneId = table.Column<int>(type: "integer", nullable: false),
                    Code = table.Column<string>(type: "citext", maxLength: 30, nullable: false),
                    Allee = table.Column<string>(type: "citext", maxLength: 10, nullable: true),
                    Travee = table.Column<string>(type: "citext", maxLength: 4, nullable: true),
                    Niveau = table.Column<string>(type: "citext", maxLength: 4, nullable: true),
                    Casier = table.Column<string>(type: "citext", maxLength: 4, nullable: true),
                    OrdreParcours = table.Column<int>(type: "integer", nullable: false),
                    PoidsMax = table.Column<long>(type: "bigint", nullable: true),
                    Actif = table.Column<bool>(type: "boolean", nullable: false),
                    Notes = table.Column<string>(type: "citext", maxLength: 500, nullable: true)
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
                name: "ArticleFournisseurs",
                columns: table => new
                {
                    ArticleId = table.Column<int>(type: "integer", nullable: false),
                    FournisseurId = table.Column<int>(type: "integer", nullable: false),
                    ReferenceFournisseur = table.Column<string>(type: "citext", maxLength: 60, nullable: true),
                    ReferenceNormalisee = table.Column<string>(type: "citext", maxLength: 60, nullable: false),
                    DernierPrix = table.Column<long>(type: "bigint", nullable: false),
                    DelaiJours = table.Column<int>(type: "integer", nullable: true),
                    Prefere = table.Column<bool>(type: "boolean", nullable: false)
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

            migrationBuilder.CreateTable(
                name: "ArticleReferences",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ArticleId = table.Column<int>(type: "integer", nullable: false),
                    Type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Marque = table.Column<string>(type: "citext", maxLength: 80, nullable: false),
                    Numero = table.Column<string>(type: "citext", maxLength: 60, nullable: false),
                    NumeroNormalise = table.Column<string>(type: "citext", maxLength: 60, nullable: false)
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
                name: "ClientFavoris",
                columns: table => new
                {
                    ClientId = table.Column<int>(type: "integer", nullable: false),
                    ArticleId = table.Column<int>(type: "integer", nullable: false)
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
                name: "KitComposants",
                columns: table => new
                {
                    KitId = table.Column<int>(type: "integer", nullable: false),
                    ComposantId = table.Column<int>(type: "integer", nullable: false),
                    Quantite = table.Column<long>(type: "bigint", nullable: false)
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
                name: "LignesInventaires",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    InventaireId = table.Column<int>(type: "integer", nullable: false),
                    ArticleId = table.Column<int>(type: "integer", nullable: false),
                    Code = table.Column<string>(type: "citext", maxLength: 40, nullable: false),
                    Designation = table.Column<string>(type: "citext", maxLength: 200, nullable: false),
                    Emplacement = table.Column<string>(type: "citext", maxLength: 40, nullable: true),
                    OrdreParcours = table.Column<int>(type: "integer", nullable: false),
                    QuantiteTheorique = table.Column<long>(type: "bigint", nullable: false),
                    QuantiteComptee = table.Column<long>(type: "bigint", nullable: true),
                    CompteeLeUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    CompteePar = table.Column<string>(type: "citext", maxLength: 50, nullable: true),
                    CoutUnitaire = table.Column<long>(type: "bigint", nullable: false),
                    Ajoutee = table.Column<bool>(type: "boolean", nullable: false)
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

            migrationBuilder.CreateTable(
                name: "LignesTransfert",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    BonId = table.Column<int>(type: "integer", nullable: false),
                    Ordre = table.Column<int>(type: "integer", nullable: false),
                    ArticleId = table.Column<int>(type: "integer", nullable: false),
                    Code = table.Column<string>(type: "citext", maxLength: 40, nullable: false),
                    Designation = table.Column<string>(type: "citext", maxLength: 200, nullable: false),
                    Quantite = table.Column<long>(type: "bigint", nullable: false),
                    EmplacementSource = table.Column<string>(type: "citext", maxLength: 30, nullable: false),
                    EmplacementDestination = table.Column<string>(type: "citext", maxLength: 30, nullable: false),
                    CoutUnitaire = table.Column<long>(type: "bigint", nullable: false)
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

            migrationBuilder.CreateTable(
                name: "MouvementsStock",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ArticleId = table.Column<int>(type: "integer", nullable: false),
                    DateUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    Type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Quantite = table.Column<long>(type: "bigint", nullable: false),
                    StockApres = table.Column<long>(type: "bigint", nullable: false),
                    CoutUnitaire = table.Column<long>(type: "bigint", nullable: false),
                    Document = table.Column<string>(type: "citext", maxLength: 40, nullable: true),
                    Motif = table.Column<string>(type: "citext", maxLength: 200, nullable: true),
                    EmplacementSourceId = table.Column<int>(type: "integer", nullable: true),
                    EmplacementDestinationId = table.Column<int>(type: "integer", nullable: true),
                    UtilisateurId = table.Column<int>(type: "integer", nullable: true),
                    NomUtilisateur = table.Column<string>(type: "citext", maxLength: 50, nullable: false)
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
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ArticleId = table.Column<int>(type: "integer", nullable: false),
                    ModeleVehiculeId = table.Column<int>(type: "integer", nullable: false),
                    AnneeDebut = table.Column<int>(type: "integer", nullable: true),
                    AnneeFin = table.Column<int>(type: "integer", nullable: true),
                    Note = table.Column<string>(type: "citext", maxLength: 200, nullable: true)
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
                name: "VehiculesClients",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ClientId = table.Column<int>(type: "integer", nullable: false),
                    ModeleVehiculeId = table.Column<int>(type: "integer", nullable: true),
                    Immatriculation = table.Column<string>(type: "citext", maxLength: 30, nullable: true),
                    ImmatriculationRecherche = table.Column<string>(type: "citext", maxLength: 30, nullable: false),
                    Vin = table.Column<string>(type: "citext", maxLength: 30, nullable: true),
                    NumeroParc = table.Column<string>(type: "citext", maxLength: 20, nullable: true),
                    Annee = table.Column<int>(type: "integer", nullable: true),
                    Moteur = table.Column<string>(type: "citext", maxLength: 60, nullable: true),
                    Notes = table.Column<string>(type: "citext", maxLength: 200, nullable: true)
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
                name: "DocumentsAchats",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Statut = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Numero = table.Column<string>(type: "citext", maxLength: 20, nullable: true),
                    CreeLeUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    DateUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    FournisseurId = table.Column<int>(type: "integer", nullable: true),
                    FournisseurNom = table.Column<string>(type: "citext", maxLength: 150, nullable: false),
                    ReferenceFournisseur = table.Column<string>(type: "citext", maxLength: 60, nullable: true),
                    CommandeId = table.Column<int>(type: "integer", nullable: true),
                    FactureId = table.Column<int>(type: "integer", nullable: true),
                    Cloturee = table.Column<bool>(type: "boolean", nullable: false),
                    DateEcheanceUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    DateLivraisonPrevueUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    Devise = table.Column<string>(type: "citext", maxLength: 10, nullable: false),
                    TauxChange = table.Column<long>(type: "bigint", nullable: false),
                    TotalMarchandise = table.Column<long>(type: "bigint", nullable: false),
                    TotalFrais = table.Column<long>(type: "bigint", nullable: false),
                    FraisFournisseur = table.Column<long>(type: "bigint", nullable: false),
                    Montant = table.Column<long>(type: "bigint", nullable: false),
                    SensSolde = table.Column<int>(type: "integer", nullable: false),
                    MouvementeStock = table.Column<bool>(type: "boolean", nullable: false),
                    MontantFacture = table.Column<long>(type: "bigint", nullable: true),
                    Motif = table.Column<string>(type: "citext", maxLength: 200, nullable: true),
                    Note = table.Column<string>(type: "citext", maxLength: 1000, nullable: true),
                    UtilisateurId = table.Column<int>(type: "integer", nullable: true),
                    NomUtilisateur = table.Column<string>(type: "citext", maxLength: 50, nullable: false),
                    NombreImpressions = table.Column<int>(type: "integer", nullable: false),
                    ModeleVersionId = table.Column<int>(type: "integer", nullable: true)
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
                name: "ArticleEmplacements",
                columns: table => new
                {
                    ArticleId = table.Column<int>(type: "integer", nullable: false),
                    EmplacementId = table.Column<int>(type: "integer", nullable: false),
                    Version = table.Column<int>(type: "integer", nullable: false),
                    Principal = table.Column<bool>(type: "boolean", nullable: false),
                    Quantite = table.Column<long>(type: "bigint", nullable: false)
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

            migrationBuilder.CreateTable(
                name: "Documents",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Version = table.Column<int>(type: "integer", nullable: false),
                    Type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Statut = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Numero = table.Column<string>(type: "citext", maxLength: 20, nullable: true),
                    CreeLeUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    DateUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    ClientId = table.Column<int>(type: "integer", nullable: false),
                    VehiculeClientId = table.Column<int>(type: "integer", nullable: true),
                    ClientNom = table.Column<string>(type: "citext", maxLength: 150, nullable: false),
                    ClientAdresse = table.Column<string>(type: "citext", maxLength: 300, nullable: true),
                    ClientIdentifiants = table.Column<string>(type: "citext", maxLength: 200, nullable: true),
                    UtilisateurId = table.Column<int>(type: "integer", nullable: true),
                    NomUtilisateur = table.Column<string>(type: "citext", maxLength: 50, nullable: false),
                    OrigineId = table.Column<int>(type: "integer", nullable: true),
                    FactureId = table.Column<int>(type: "integer", nullable: true),
                    Chiffre = table.Column<bool>(type: "boolean", nullable: false),
                    DateValiditeUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    DateEcheanceUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    MouvementeStock = table.Column<bool>(type: "boolean", nullable: false),
                    SensSolde = table.Column<int>(type: "integer", nullable: false),
                    TotalBrut = table.Column<long>(type: "bigint", nullable: false),
                    TotalRemise = table.Column<long>(type: "bigint", nullable: false),
                    TotalConsigne = table.Column<long>(type: "bigint", nullable: false),
                    NetAPayer = table.Column<long>(type: "bigint", nullable: false),
                    TotalAcomptes = table.Column<long>(type: "bigint", nullable: false),
                    Note = table.Column<string>(type: "citext", maxLength: 1000, nullable: true),
                    NombreImpressions = table.Column<int>(type: "integer", nullable: false),
                    ModeleVersionId = table.Column<int>(type: "integer", nullable: true)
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
                        name: "FK_Documents_ModelesVersions_ModeleVersionId",
                        column: x => x.ModeleVersionId,
                        principalTable: "ModelesVersions",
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
                name: "AffectationsReglementsFournisseurs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ReglementId = table.Column<int>(type: "integer", nullable: false),
                    DocumentId = table.Column<int>(type: "integer", nullable: false),
                    Montant = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AffectationsReglementsFournisseurs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AffectationsReglementsFournisseurs_DocumentsAchats_Document~",
                        column: x => x.DocumentId,
                        principalTable: "DocumentsAchats",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AffectationsReglementsFournisseurs_ReglementsFournisseurs_R~",
                        column: x => x.ReglementId,
                        principalTable: "ReglementsFournisseurs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "FraisApproche",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    DocumentId = table.Column<int>(type: "integer", nullable: false),
                    Type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Libelle = table.Column<string>(type: "citext", maxLength: 100, nullable: true),
                    Montant = table.Column<long>(type: "bigint", nullable: false),
                    Repartition = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    PayeAuFournisseur = table.Column<bool>(type: "boolean", nullable: false)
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
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    DocumentId = table.Column<int>(type: "integer", nullable: false),
                    Ordre = table.Column<int>(type: "integer", nullable: false),
                    ArticleId = table.Column<int>(type: "integer", nullable: true),
                    Code = table.Column<string>(type: "citext", maxLength: 40, nullable: false),
                    Designation = table.Column<string>(type: "citext", maxLength: 200, nullable: false),
                    ReferenceFournisseur = table.Column<string>(type: "citext", maxLength: 60, nullable: true),
                    Quantite = table.Column<long>(type: "bigint", nullable: false),
                    PrixUnitaire = table.Column<long>(type: "bigint", nullable: false),
                    RemisePct = table.Column<long>(type: "bigint", nullable: false),
                    Total = table.Column<long>(type: "bigint", nullable: false),
                    Frais = table.Column<long>(type: "bigint", nullable: false),
                    CoutUnitaire = table.Column<long>(type: "bigint", nullable: false),
                    PoidsUnitaireKg = table.Column<long>(type: "bigint", nullable: false),
                    Emplacement = table.Column<string>(type: "citext", maxLength: 40, nullable: true),
                    LigneCommandeId = table.Column<int>(type: "integer", nullable: true),
                    MouvementeStock = table.Column<bool>(type: "boolean", nullable: false)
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
                name: "AffectationsReglements",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ReglementId = table.Column<int>(type: "integer", nullable: false),
                    DocumentId = table.Column<int>(type: "integer", nullable: false),
                    Montant = table.Column<long>(type: "bigint", nullable: false)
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

            migrationBuilder.CreateTable(
                name: "CertificatsGarantie",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Numero = table.Column<string>(type: "citext", maxLength: 20, nullable: false),
                    DocumentId = table.Column<int>(type: "integer", nullable: false),
                    DocumentNumero = table.Column<string>(type: "citext", maxLength: 20, nullable: false),
                    LigneDocumentId = table.Column<int>(type: "integer", nullable: false),
                    ArticleId = table.Column<int>(type: "integer", nullable: true),
                    Code = table.Column<string>(type: "citext", maxLength: 40, nullable: false),
                    Designation = table.Column<string>(type: "citext", maxLength: 200, nullable: false),
                    Reference = table.Column<string>(type: "citext", maxLength: 60, nullable: true),
                    ClientId = table.Column<int>(type: "integer", nullable: false),
                    ClientNom = table.Column<string>(type: "citext", maxLength: 150, nullable: false),
                    NumeroSerie = table.Column<string>(type: "citext", maxLength: 60, nullable: true),
                    DateDebutUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    Mois = table.Column<int>(type: "integer", nullable: false),
                    DateFinUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    Conditions = table.Column<string>(type: "citext", maxLength: 2000, nullable: false),
                    NomUtilisateur = table.Column<string>(type: "citext", maxLength: 50, nullable: false),
                    CreeLeUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    NombreImpressions = table.Column<int>(type: "integer", nullable: false),
                    ModeleVersionId = table.Column<int>(type: "integer", nullable: true)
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
                name: "Consignes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ClientId = table.Column<int>(type: "integer", nullable: false),
                    ArticleId = table.Column<int>(type: "integer", nullable: false),
                    DocumentId = table.Column<int>(type: "integer", nullable: false),
                    Quantite = table.Column<long>(type: "bigint", nullable: false),
                    Montant = table.Column<long>(type: "bigint", nullable: false),
                    Statut = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    DateRetourUtc = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    MontantRembourse = table.Column<long>(type: "bigint", nullable: false),
                    RetourDocumentId = table.Column<int>(type: "integer", nullable: true)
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
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    DocumentId = table.Column<int>(type: "integer", nullable: false),
                    Ordre = table.Column<int>(type: "integer", nullable: false),
                    ArticleId = table.Column<int>(type: "integer", nullable: true),
                    Code = table.Column<string>(type: "citext", maxLength: 40, nullable: false),
                    Designation = table.Column<string>(type: "citext", maxLength: 200, nullable: false),
                    Reference = table.Column<string>(type: "citext", maxLength: 60, nullable: true),
                    Emplacement = table.Column<string>(type: "citext", maxLength: 30, nullable: true),
                    Quantite = table.Column<long>(type: "bigint", nullable: false),
                    PrixUnitaire = table.Column<long>(type: "bigint", nullable: false),
                    RemisePct = table.Column<long>(type: "bigint", nullable: false),
                    ConsigneUnitaire = table.Column<long>(type: "bigint", nullable: false),
                    CoutUnitaire = table.Column<long>(type: "bigint", nullable: false),
                    Total = table.Column<long>(type: "bigint", nullable: false),
                    RetourEnStock = table.Column<bool>(type: "boolean", nullable: false),
                    LigneOrigineId = table.Column<int>(type: "integer", nullable: true)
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

            migrationBuilder.CreateIndex(
                name: "IX_AffectationsReglements_DocumentId",
                table: "AffectationsReglements",
                column: "DocumentId");

            migrationBuilder.CreateIndex(
                name: "IX_AffectationsReglements_ReglementId",
                table: "AffectationsReglements",
                column: "ReglementId");

            migrationBuilder.CreateIndex(
                name: "IX_AffectationsReglementsFournisseurs_DocumentId",
                table: "AffectationsReglementsFournisseurs",
                column: "DocumentId");

            migrationBuilder.CreateIndex(
                name: "IX_AffectationsReglementsFournisseurs_ReglementId",
                table: "AffectationsReglementsFournisseurs",
                column: "ReglementId");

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
                name: "IX_ArticleFournisseurs_FournisseurId",
                table: "ArticleFournisseurs",
                column: "FournisseurId");

            migrationBuilder.CreateIndex(
                name: "IX_ArticleFournisseurs_ReferenceNormalisee",
                table: "ArticleFournisseurs",
                column: "ReferenceNormalisee");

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
                name: "IX_Depots_Code",
                table: "Depots",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Documents_ClientId_Statut",
                table: "Documents",
                columns: new[] { "ClientId", "Statut" });

            migrationBuilder.CreateIndex(
                name: "IX_Documents_FactureId",
                table: "Documents",
                column: "FactureId");

            migrationBuilder.CreateIndex(
                name: "IX_Documents_ModeleVersionId",
                table: "Documents",
                column: "ModeleVersionId");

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
                name: "IX_Fournisseurs_Code",
                table: "Fournisseurs",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Fournisseurs_NomRecherche",
                table: "Fournisseurs",
                column: "NomRecherche");

            migrationBuilder.CreateIndex(
                name: "IX_FraisApproche_DocumentId",
                table: "FraisApproche",
                column: "DocumentId");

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
                name: "IX_JournalAudit_DateUtc",
                table: "JournalAudit",
                column: "DateUtc");

            migrationBuilder.CreateIndex(
                name: "IX_KitComposants_ComposantId",
                table: "KitComposants",
                column: "ComposantId");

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
                name: "IX_LignesDocuments_ArticleId",
                table: "LignesDocuments",
                column: "ArticleId");

            migrationBuilder.CreateIndex(
                name: "IX_LignesDocuments_DocumentId",
                table: "LignesDocuments",
                column: "DocumentId");

            migrationBuilder.CreateIndex(
                name: "IX_LignesInventaires_ArticleId",
                table: "LignesInventaires",
                column: "ArticleId");

            migrationBuilder.CreateIndex(
                name: "IX_LignesInventaires_InventaireId_ArticleId",
                table: "LignesInventaires",
                columns: new[] { "InventaireId", "ArticleId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LignesTransfert_ArticleId",
                table: "LignesTransfert",
                column: "ArticleId");

            migrationBuilder.CreateIndex(
                name: "IX_LignesTransfert_BonId",
                table: "LignesTransfert",
                column: "BonId");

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
                name: "IX_ModelesDocuments_Type_Actif",
                table: "ModelesDocuments",
                columns: new[] { "Type", "Actif" });

            migrationBuilder.CreateIndex(
                name: "IX_ModelesVehicules_MarqueVehiculeId_Nom",
                table: "ModelesVehicules",
                columns: new[] { "MarqueVehiculeId", "Nom" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ModelesVersions_ModeleId_Numero",
                table: "ModelesVersions",
                columns: new[] { "ModeleId", "Numero" },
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

            migrationBuilder.CreateIndex(
                name: "IX_RelancesClients_ClientId_DateUtc",
                table: "RelancesClients",
                columns: new[] { "ClientId", "DateUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Roles_Code",
                table: "Roles",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SessionsCaisse_UtilisateurId_ClotureUtc",
                table: "SessionsCaisse",
                columns: new[] { "UtilisateurId", "ClotureUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Utilisateurs_NomUtilisateur",
                table: "Utilisateurs",
                column: "NomUtilisateur",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Utilisateurs_RoleId",
                table: "Utilisateurs",
                column: "RoleId");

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
                name: "AffectationsReglements");

            migrationBuilder.DropTable(
                name: "AffectationsReglementsFournisseurs");

            migrationBuilder.DropTable(
                name: "ArticleCompatibilites");

            migrationBuilder.DropTable(
                name: "ArticleEmplacements");

            migrationBuilder.DropTable(
                name: "ArticleFournisseurs");

            migrationBuilder.DropTable(
                name: "ArticleReferences");

            migrationBuilder.DropTable(
                name: "CertificatsGarantie");

            migrationBuilder.DropTable(
                name: "ClientFavoris");

            migrationBuilder.DropTable(
                name: "Compteurs");

            migrationBuilder.DropTable(
                name: "Consignes");

            migrationBuilder.DropTable(
                name: "Depenses");

            migrationBuilder.DropTable(
                name: "FraisApproche");

            migrationBuilder.DropTable(
                name: "Images");

            migrationBuilder.DropTable(
                name: "JournalAudit");

            migrationBuilder.DropTable(
                name: "KitComposants");

            migrationBuilder.DropTable(
                name: "LignesAchats");

            migrationBuilder.DropTable(
                name: "LignesDocuments");

            migrationBuilder.DropTable(
                name: "LignesInventaires");

            migrationBuilder.DropTable(
                name: "LignesTransfert");

            migrationBuilder.DropTable(
                name: "MouvementsStock");

            migrationBuilder.DropTable(
                name: "Parametres");

            migrationBuilder.DropTable(
                name: "RelancesClients");

            migrationBuilder.DropTable(
                name: "RolePermissions");

            migrationBuilder.DropTable(
                name: "Utilisateurs");

            migrationBuilder.DropTable(
                name: "Reglements");

            migrationBuilder.DropTable(
                name: "ReglementsFournisseurs");

            migrationBuilder.DropTable(
                name: "Emplacements");

            migrationBuilder.DropTable(
                name: "DocumentsAchats");

            migrationBuilder.DropTable(
                name: "Documents");

            migrationBuilder.DropTable(
                name: "Inventaires");

            migrationBuilder.DropTable(
                name: "BonsTransfert");

            migrationBuilder.DropTable(
                name: "Articles");

            migrationBuilder.DropTable(
                name: "Roles");

            migrationBuilder.DropTable(
                name: "SessionsCaisse");

            migrationBuilder.DropTable(
                name: "Zones");

            migrationBuilder.DropTable(
                name: "Fournisseurs");

            migrationBuilder.DropTable(
                name: "ModelesVersions");

            migrationBuilder.DropTable(
                name: "VehiculesClients");

            migrationBuilder.DropTable(
                name: "Familles");

            migrationBuilder.DropTable(
                name: "MarquesFabricants");

            migrationBuilder.DropTable(
                name: "Depots");

            migrationBuilder.DropTable(
                name: "ModelesDocuments");

            migrationBuilder.DropTable(
                name: "Clients");

            migrationBuilder.DropTable(
                name: "ModelesVehicules");

            migrationBuilder.DropTable(
                name: "MarquesVehicules");
        }
    }
}
