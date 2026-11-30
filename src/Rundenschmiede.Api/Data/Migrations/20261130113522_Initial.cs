using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Rundenschmiede.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AspNetRoles",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                    NormalizedName = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                    ConcurrencyStamp = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetRoles", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AspNetUsers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    ProfilOeffentlich = table.Column<bool>(type: "INTEGER", nullable: false),
                    IstPlattformAdmin = table.Column<bool>(type: "INTEGER", nullable: false),
                    UserName = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                    NormalizedUserName = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                    Email = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                    NormalizedEmail = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                    EmailConfirmed = table.Column<bool>(type: "INTEGER", nullable: false),
                    PasswordHash = table.Column<string>(type: "TEXT", nullable: true),
                    SecurityStamp = table.Column<string>(type: "TEXT", nullable: true),
                    ConcurrencyStamp = table.Column<string>(type: "TEXT", nullable: true),
                    PhoneNumber = table.Column<string>(type: "TEXT", nullable: true),
                    PhoneNumberConfirmed = table.Column<bool>(type: "INTEGER", nullable: false),
                    TwoFactorEnabled = table.Column<bool>(type: "INTEGER", nullable: false),
                    LockoutEnd = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                    LockoutEnabled = table.Column<bool>(type: "INTEGER", nullable: false),
                    AccessFailedCount = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUsers", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Einladungen",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Email = table.Column<string>(type: "TEXT", nullable: false),
                    OrganisationId = table.Column<Guid>(type: "TEXT", nullable: false),
                    IstOrgAdmin = table.Column<bool>(type: "INTEGER", nullable: false),
                    TeamId = table.Column<Guid>(type: "TEXT", nullable: true),
                    Rolle = table.Column<int>(type: "INTEGER", nullable: true),
                    Token = table.Column<string>(type: "TEXT", nullable: false),
                    Ablauf = table.Column<DateTime>(type: "TEXT", nullable: false),
                    AngenommenAm = table.Column<DateTime>(type: "TEXT", nullable: true),
                    EingeladenVonId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Version = table.Column<long>(type: "INTEGER", nullable: false),
                    GeaendertAm = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Geloescht = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Einladungen", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Folgen",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    FolgerId = table.Column<Guid>(type: "TEXT", nullable: false),
                    GefolgtId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    Version = table.Column<long>(type: "INTEGER", nullable: false),
                    GeaendertAm = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Geloescht = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Folgen", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Freigaben",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Objekt = table.Column<int>(type: "INTEGER", nullable: false),
                    ObjektId = table.Column<Guid>(type: "TEXT", nullable: false),
                    MitBenutzerId = table.Column<Guid>(type: "TEXT", nullable: false),
                    AngefragtVonId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Status = table.Column<int>(type: "INTEGER", nullable: false),
                    OkTeamleiter = table.Column<bool>(type: "INTEGER", nullable: false),
                    OkOrgAdmin = table.Column<bool>(type: "INTEGER", nullable: false),
                    Version = table.Column<long>(type: "INTEGER", nullable: false),
                    GeaendertAm = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Geloescht = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Freigaben", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Organisationen",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Name = table.Column<string>(type: "TEXT", nullable: false),
                    Gesperrt = table.Column<bool>(type: "INTEGER", nullable: false),
                    Version = table.Column<long>(type: "INTEGER", nullable: false),
                    GeaendertAm = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Geloescht = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Organisationen", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SetupFelder",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    OrganisationId = table.Column<Guid>(type: "TEXT", nullable: true),
                    BenutzerId = table.Column<Guid>(type: "TEXT", nullable: true),
                    Fahrzeugtyp = table.Column<int>(type: "INTEGER", nullable: false),
                    Name = table.Column<string>(type: "TEXT", nullable: false),
                    Einheit = table.Column<string>(type: "TEXT", nullable: true),
                    Gruppe = table.Column<string>(type: "TEXT", nullable: true),
                    Reihenfolge = table.Column<int>(type: "INTEGER", nullable: false),
                    Version = table.Column<long>(type: "INTEGER", nullable: false),
                    GeaendertAm = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Geloescht = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SetupFelder", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Strecken",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Name = table.Column<string>(type: "TEXT", nullable: false),
                    Ort = table.Column<string>(type: "TEXT", nullable: true),
                    Variante = table.Column<string>(type: "TEXT", nullable: true),
                    LaengeMeter = table.Column<int>(type: "INTEGER", nullable: true),
                    Offiziell = table.Column<bool>(type: "INTEGER", nullable: false),
                    ErstelltVonId = table.Column<Guid>(type: "TEXT", nullable: true),
                    Vorgeschlagen = table.Column<bool>(type: "INTEGER", nullable: false),
                    Version = table.Column<long>(type: "INTEGER", nullable: false),
                    GeaendertAm = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Geloescht = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Strecken", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AspNetRoleClaims",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    RoleId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ClaimType = table.Column<string>(type: "TEXT", nullable: true),
                    ClaimValue = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetRoleClaims", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AspNetRoleClaims_AspNetRoles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "AspNetRoles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AspNetUserClaims",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    UserId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ClaimType = table.Column<string>(type: "TEXT", nullable: true),
                    ClaimValue = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUserClaims", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AspNetUserClaims_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AspNetUserLogins",
                columns: table => new
                {
                    LoginProvider = table.Column<string>(type: "TEXT", nullable: false),
                    ProviderKey = table.Column<string>(type: "TEXT", nullable: false),
                    ProviderDisplayName = table.Column<string>(type: "TEXT", nullable: true),
                    UserId = table.Column<Guid>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUserLogins", x => new { x.LoginProvider, x.ProviderKey });
                    table.ForeignKey(
                        name: "FK_AspNetUserLogins_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AspNetUserRoles",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "TEXT", nullable: false),
                    RoleId = table.Column<Guid>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUserRoles", x => new { x.UserId, x.RoleId });
                    table.ForeignKey(
                        name: "FK_AspNetUserRoles_AspNetRoles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "AspNetRoles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AspNetUserRoles_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AspNetUserTokens",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "TEXT", nullable: false),
                    LoginProvider = table.Column<string>(type: "TEXT", nullable: false),
                    Name = table.Column<string>(type: "TEXT", nullable: false),
                    Value = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUserTokens", x => new { x.UserId, x.LoginProvider, x.Name });
                    table.ForeignKey(
                        name: "FK_AspNetUserTokens_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "OrgMitgliedschaften",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    BenutzerId = table.Column<Guid>(type: "TEXT", nullable: false),
                    OrganisationId = table.Column<Guid>(type: "TEXT", nullable: false),
                    IstOrgAdmin = table.Column<bool>(type: "INTEGER", nullable: false),
                    Version = table.Column<long>(type: "INTEGER", nullable: false),
                    GeaendertAm = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Geloescht = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrgMitgliedschaften", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OrgMitgliedschaften_AspNetUsers_BenutzerId",
                        column: x => x.BenutzerId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_OrgMitgliedschaften_Organisationen_OrganisationId",
                        column: x => x.OrganisationId,
                        principalTable: "Organisationen",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Teams",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    OrganisationId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Name = table.Column<string>(type: "TEXT", nullable: false),
                    Farbe = table.Column<string>(type: "TEXT", nullable: true),
                    Version = table.Column<long>(type: "INTEGER", nullable: false),
                    GeaendertAm = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Geloescht = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Teams", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Teams_Organisationen_OrganisationId",
                        column: x => x.OrganisationId,
                        principalTable: "Organisationen",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Fahrzeuge",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    OrganisationId = table.Column<Guid>(type: "TEXT", nullable: true),
                    BenutzerId = table.Column<Guid>(type: "TEXT", nullable: true),
                    Typ = table.Column<int>(type: "INTEGER", nullable: false),
                    Name = table.Column<string>(type: "TEXT", nullable: false),
                    Klasse = table.Column<string>(type: "TEXT", nullable: true),
                    StreckeId = table.Column<Guid>(type: "TEXT", nullable: true),
                    Kartnummer = table.Column<string>(type: "TEXT", nullable: true),
                    Chassis = table.Column<string>(type: "TEXT", nullable: true),
                    Modell = table.Column<string>(type: "TEXT", nullable: true),
                    Version = table.Column<long>(type: "INTEGER", nullable: false),
                    GeaendertAm = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Geloescht = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Fahrzeuge", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Fahrzeuge_Strecken_StreckeId",
                        column: x => x.StreckeId,
                        principalTable: "Strecken",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "TeamMitglieder",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    TeamId = table.Column<Guid>(type: "TEXT", nullable: false),
                    BenutzerId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Rolle = table.Column<int>(type: "INTEGER", nullable: false),
                    Von = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    Bis = table.Column<DateOnly>(type: "TEXT", nullable: true),
                    Version = table.Column<long>(type: "INTEGER", nullable: false),
                    GeaendertAm = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Geloescht = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TeamMitglieder", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TeamMitglieder_AspNetUsers_BenutzerId",
                        column: x => x.BenutzerId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_TeamMitglieder_Teams_TeamId",
                        column: x => x.TeamId,
                        principalTable: "Teams",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Veranstaltungen",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    TeamId = table.Column<Guid>(type: "TEXT", nullable: true),
                    BenutzerId = table.Column<Guid>(type: "TEXT", nullable: true),
                    Name = table.Column<string>(type: "TEXT", nullable: false),
                    StreckeId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Von = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    Bis = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    Version = table.Column<long>(type: "INTEGER", nullable: false),
                    GeaendertAm = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Geloescht = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Veranstaltungen", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Veranstaltungen_Strecken_StreckeId",
                        column: x => x.StreckeId,
                        principalTable: "Strecken",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Veranstaltungen_Teams_TeamId",
                        column: x => x.TeamId,
                        principalTable: "Teams",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "SetupVorlagen",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    FahrzeugId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Name = table.Column<string>(type: "TEXT", nullable: false),
                    Version = table.Column<long>(type: "INTEGER", nullable: false),
                    GeaendertAm = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Geloescht = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SetupVorlagen", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SetupVorlagen_Fahrzeuge_FahrzeugId",
                        column: x => x.FahrzeugId,
                        principalTable: "Fahrzeuge",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Sessions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    VeranstaltungId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Art = table.Column<int>(type: "INTEGER", nullable: false),
                    Name = table.Column<string>(type: "TEXT", nullable: true),
                    Datum = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Wetter = table.Column<string>(type: "TEXT", nullable: true),
                    LuftTemperatur = table.Column<decimal>(type: "TEXT", precision: 5, scale: 1, nullable: true),
                    AsphaltTemperatur = table.Column<decimal>(type: "TEXT", precision: 5, scale: 1, nullable: true),
                    Notizen = table.Column<string>(type: "TEXT", nullable: true),
                    FeldBestzeitMs = table.Column<int>(type: "INTEGER", nullable: true),
                    Oeffentlich = table.Column<bool>(type: "INTEGER", nullable: false),
                    SetupsOeffentlich = table.Column<bool>(type: "INTEGER", nullable: false),
                    Version = table.Column<long>(type: "INTEGER", nullable: false),
                    GeaendertAm = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Geloescht = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Sessions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Sessions_Veranstaltungen_VeranstaltungId",
                        column: x => x.VeranstaltungId,
                        principalTable: "Veranstaltungen",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SetupVorlageWerte",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    SetupVorlageId = table.Column<Guid>(type: "TEXT", nullable: false),
                    SetupFeldId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Wert = table.Column<string>(type: "TEXT", nullable: true),
                    Version = table.Column<long>(type: "INTEGER", nullable: false),
                    GeaendertAm = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Geloescht = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SetupVorlageWerte", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SetupVorlageWerte_SetupFelder_SetupFeldId",
                        column: x => x.SetupFeldId,
                        principalTable: "SetupFelder",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SetupVorlageWerte_SetupVorlagen_SetupVorlageId",
                        column: x => x.SetupVorlageId,
                        principalTable: "SetupVorlagen",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SessionFahrzeuge",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    SessionId = table.Column<Guid>(type: "TEXT", nullable: false),
                    FahrzeugId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Version = table.Column<long>(type: "INTEGER", nullable: false),
                    GeaendertAm = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Geloescht = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SessionFahrzeuge", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SessionFahrzeuge_Fahrzeuge_FahrzeugId",
                        column: x => x.FahrzeugId,
                        principalTable: "Fahrzeuge",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SessionFahrzeuge_Sessions_SessionId",
                        column: x => x.SessionId,
                        principalTable: "Sessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Runden",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    SessionFahrzeugId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Nummer = table.Column<int>(type: "INTEGER", nullable: false),
                    ZeitMs = table.Column<int>(type: "INTEGER", nullable: false),
                    Gueltig = table.Column<bool>(type: "INTEGER", nullable: false),
                    UngueltigGrund = table.Column<int>(type: "INTEGER", nullable: true),
                    Version = table.Column<long>(type: "INTEGER", nullable: false),
                    GeaendertAm = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Geloescht = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Runden", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Runden_SessionFahrzeuge_SessionFahrzeugId",
                        column: x => x.SessionFahrzeugId,
                        principalTable: "SessionFahrzeuge",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Stints",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    SessionFahrzeugId = table.Column<Guid>(type: "TEXT", nullable: false),
                    VonRunde = table.Column<int>(type: "INTEGER", nullable: false),
                    BisRunde = table.Column<int>(type: "INTEGER", nullable: false),
                    FahrerBenutzerId = table.Column<Guid>(type: "TEXT", nullable: true),
                    Notizen = table.Column<string>(type: "TEXT", nullable: true),
                    Version = table.Column<long>(type: "INTEGER", nullable: false),
                    GeaendertAm = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Geloescht = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Stints", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Stints_AspNetUsers_FahrerBenutzerId",
                        column: x => x.FahrerBenutzerId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_Stints_SessionFahrzeuge_SessionFahrzeugId",
                        column: x => x.SessionFahrzeugId,
                        principalTable: "SessionFahrzeuge",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Sektorzeiten",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    RundeId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Nummer = table.Column<int>(type: "INTEGER", nullable: false),
                    ZeitMs = table.Column<int>(type: "INTEGER", nullable: false),
                    Version = table.Column<long>(type: "INTEGER", nullable: false),
                    GeaendertAm = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Geloescht = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Sektorzeiten", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Sektorzeiten_Runden_RundeId",
                        column: x => x.RundeId,
                        principalTable: "Runden",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "StintSetupWerte",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    StintId = table.Column<Guid>(type: "TEXT", nullable: false),
                    SetupFeldId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Wert = table.Column<string>(type: "TEXT", nullable: true),
                    Version = table.Column<long>(type: "INTEGER", nullable: false),
                    GeaendertAm = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Geloescht = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StintSetupWerte", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StintSetupWerte_SetupFelder_SetupFeldId",
                        column: x => x.SetupFeldId,
                        principalTable: "SetupFelder",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_StintSetupWerte_Stints_StintId",
                        column: x => x.StintId,
                        principalTable: "Stints",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AspNetRoleClaims_RoleId",
                table: "AspNetRoleClaims",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "RoleNameIndex",
                table: "AspNetRoles",
                column: "NormalizedName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUserClaims_UserId",
                table: "AspNetUserClaims",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUserLogins_UserId",
                table: "AspNetUserLogins",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUserRoles_RoleId",
                table: "AspNetUserRoles",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "EmailIndex",
                table: "AspNetUsers",
                column: "NormalizedEmail");

            migrationBuilder.CreateIndex(
                name: "UserNameIndex",
                table: "AspNetUsers",
                column: "NormalizedUserName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Einladungen_Token",
                table: "Einladungen",
                column: "Token",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Fahrzeuge_StreckeId",
                table: "Fahrzeuge",
                column: "StreckeId");

            migrationBuilder.CreateIndex(
                name: "IX_Folgen_FolgerId_GefolgtId",
                table: "Folgen",
                columns: new[] { "FolgerId", "GefolgtId" });

            migrationBuilder.CreateIndex(
                name: "IX_OrgMitgliedschaften_BenutzerId_OrganisationId",
                table: "OrgMitgliedschaften",
                columns: new[] { "BenutzerId", "OrganisationId" });

            migrationBuilder.CreateIndex(
                name: "IX_OrgMitgliedschaften_OrganisationId",
                table: "OrgMitgliedschaften",
                column: "OrganisationId");

            migrationBuilder.CreateIndex(
                name: "IX_Runden_SessionFahrzeugId_Nummer",
                table: "Runden",
                columns: new[] { "SessionFahrzeugId", "Nummer" });

            migrationBuilder.CreateIndex(
                name: "IX_Sektorzeiten_RundeId",
                table: "Sektorzeiten",
                column: "RundeId");

            migrationBuilder.CreateIndex(
                name: "IX_SessionFahrzeuge_FahrzeugId",
                table: "SessionFahrzeuge",
                column: "FahrzeugId");

            migrationBuilder.CreateIndex(
                name: "IX_SessionFahrzeuge_SessionId",
                table: "SessionFahrzeuge",
                column: "SessionId");

            migrationBuilder.CreateIndex(
                name: "IX_Sessions_VeranstaltungId",
                table: "Sessions",
                column: "VeranstaltungId");

            migrationBuilder.CreateIndex(
                name: "IX_SetupVorlagen_FahrzeugId",
                table: "SetupVorlagen",
                column: "FahrzeugId");

            migrationBuilder.CreateIndex(
                name: "IX_SetupVorlageWerte_SetupFeldId",
                table: "SetupVorlageWerte",
                column: "SetupFeldId");

            migrationBuilder.CreateIndex(
                name: "IX_SetupVorlageWerte_SetupVorlageId",
                table: "SetupVorlageWerte",
                column: "SetupVorlageId");

            migrationBuilder.CreateIndex(
                name: "IX_Stints_FahrerBenutzerId",
                table: "Stints",
                column: "FahrerBenutzerId");

            migrationBuilder.CreateIndex(
                name: "IX_Stints_SessionFahrzeugId",
                table: "Stints",
                column: "SessionFahrzeugId");

            migrationBuilder.CreateIndex(
                name: "IX_StintSetupWerte_SetupFeldId",
                table: "StintSetupWerte",
                column: "SetupFeldId");

            migrationBuilder.CreateIndex(
                name: "IX_StintSetupWerte_StintId",
                table: "StintSetupWerte",
                column: "StintId");

            migrationBuilder.CreateIndex(
                name: "IX_TeamMitglieder_BenutzerId",
                table: "TeamMitglieder",
                column: "BenutzerId");

            migrationBuilder.CreateIndex(
                name: "IX_TeamMitglieder_TeamId_BenutzerId",
                table: "TeamMitglieder",
                columns: new[] { "TeamId", "BenutzerId" });

            migrationBuilder.CreateIndex(
                name: "IX_Teams_OrganisationId",
                table: "Teams",
                column: "OrganisationId");

            migrationBuilder.CreateIndex(
                name: "IX_Veranstaltungen_StreckeId",
                table: "Veranstaltungen",
                column: "StreckeId");

            migrationBuilder.CreateIndex(
                name: "IX_Veranstaltungen_TeamId",
                table: "Veranstaltungen",
                column: "TeamId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AspNetRoleClaims");

            migrationBuilder.DropTable(
                name: "AspNetUserClaims");

            migrationBuilder.DropTable(
                name: "AspNetUserLogins");

            migrationBuilder.DropTable(
                name: "AspNetUserRoles");

            migrationBuilder.DropTable(
                name: "AspNetUserTokens");

            migrationBuilder.DropTable(
                name: "Einladungen");

            migrationBuilder.DropTable(
                name: "Folgen");

            migrationBuilder.DropTable(
                name: "Freigaben");

            migrationBuilder.DropTable(
                name: "OrgMitgliedschaften");

            migrationBuilder.DropTable(
                name: "Sektorzeiten");

            migrationBuilder.DropTable(
                name: "SetupVorlageWerte");

            migrationBuilder.DropTable(
                name: "StintSetupWerte");

            migrationBuilder.DropTable(
                name: "TeamMitglieder");

            migrationBuilder.DropTable(
                name: "AspNetRoles");

            migrationBuilder.DropTable(
                name: "Runden");

            migrationBuilder.DropTable(
                name: "SetupVorlagen");

            migrationBuilder.DropTable(
                name: "SetupFelder");

            migrationBuilder.DropTable(
                name: "Stints");

            migrationBuilder.DropTable(
                name: "AspNetUsers");

            migrationBuilder.DropTable(
                name: "SessionFahrzeuge");

            migrationBuilder.DropTable(
                name: "Fahrzeuge");

            migrationBuilder.DropTable(
                name: "Sessions");

            migrationBuilder.DropTable(
                name: "Veranstaltungen");

            migrationBuilder.DropTable(
                name: "Strecken");

            migrationBuilder.DropTable(
                name: "Teams");

            migrationBuilder.DropTable(
                name: "Organisationen");
        }
    }
}
