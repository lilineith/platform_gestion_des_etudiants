using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GestionScolarite.Migrations
{
    /// <inheritdoc />
    public partial class InitialScolarite : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "dbo");

            migrationBuilder.CreateTable(
                name: "Enseignant",
                columns: table => new
                {
                    EnseignantId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Specialite = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Enseignant", x => x.EnseignantId);
                });

            migrationBuilder.CreateTable(
                name: "Filiere",
                columns: table => new
                {
                    FiliereId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Nom = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Code = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK__Filiere__06F9FDB4A9188CBF", x => x.FiliereId);
                });

            migrationBuilder.CreateTable(
                name: "SuiviEvaluation",
                schema: "dbo",
                columns: table => new
                {
                    InscriptionId = table.Column<int>(type: "int", nullable: false),
                    Controle = table.Column<decimal>(type: "decimal(4,2)", precision: 4, scale: 2, nullable: true),
                    Examen = table.Column<decimal>(type: "decimal(4,2)", precision: 4, scale: 2, nullable: true),
                    Rattrapage = table.Column<decimal>(type: "decimal(4,2)", precision: 4, scale: 2, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SuiviEvaluation", x => x.InscriptionId);
                });

            migrationBuilder.CreateTable(
                name: "SuiviPresence",
                schema: "dbo",
                columns: table => new
                {
                    InscriptionId = table.Column<int>(type: "int", nullable: false),
                    Seance = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: false),
                    Etat = table.Column<string>(type: "varchar(1)", unicode: false, maxLength: 1, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SuiviPresence", x => new { x.InscriptionId, x.Seance });
                });

            migrationBuilder.CreateTable(
                name: "Etudiant",
                columns: table => new
                {
                    EtudiantId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    Nom = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Prenom = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Email = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    DateNaissance = table.Column<DateOnly>(type: "date", nullable: true),
                    FiliereId = table.Column<int>(type: "int", nullable: false),
                    Telephone = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK__Etudiant__E0BCA2548C3E59F5", x => x.EtudiantId);
                    table.ForeignKey(
                        name: "FK_Etudiant_Filiere",
                        column: x => x.FiliereId,
                        principalTable: "Filiere",
                        principalColumn: "FiliereId");
                });

            migrationBuilder.CreateTable(
                name: "FiliereTraduction",
                columns: table => new
                {
                    FiliereId = table.Column<int>(type: "int", nullable: false),
                    Langue = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Nom = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FiliereTraduction", x => new { x.FiliereId, x.Langue });
                    table.ForeignKey(
                        name: "FK_FiliereTraduction_Filiere",
                        column: x => x.FiliereId,
                        principalTable: "Filiere",
                        principalColumn: "FiliereId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Module",
                columns: table => new
                {
                    ModuleId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Intitule = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Coefficient = table.Column<decimal>(type: "decimal(5,2)", nullable: false),
                    FiliereId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK__Module__2B7477A713D41ADB", x => x.ModuleId);
                    table.ForeignKey(
                        name: "FK_Module_Filiere",
                        column: x => x.FiliereId,
                        principalTable: "Filiere",
                        principalColumn: "FiliereId");
                });

            migrationBuilder.CreateTable(
                name: "EnseignantModule",
                columns: table => new
                {
                    EnseignantId = table.Column<int>(type: "int", nullable: false),
                    ModuleId = table.Column<int>(type: "int", nullable: false),
                    AnneeUniversitaire = table.Column<string>(type: "varchar(9)", unicode: false, maxLength: 9, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EnseignantModule", x => new { x.EnseignantId, x.ModuleId, x.AnneeUniversitaire });
                    table.ForeignKey(
                        name: "FK_EnseignantModule_Enseignant_EnseignantId",
                        column: x => x.EnseignantId,
                        principalTable: "Enseignant",
                        principalColumn: "EnseignantId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_EnseignantModule_Module_ModuleId",
                        column: x => x.ModuleId,
                        principalTable: "Module",
                        principalColumn: "ModuleId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "InscriptionModule",
                columns: table => new
                {
                    InscriptionId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    EtudiantId = table.Column<int>(type: "int", nullable: false),
                    ModuleId = table.Column<int>(type: "int", nullable: false),
                    AnneeUniversitaire = table.Column<string>(type: "varchar(9)", unicode: false, maxLength: 9, nullable: false),
                    DateInscription = table.Column<DateOnly>(type: "date", nullable: false, defaultValueSql: "(getdate())"),
                    Note = table.Column<decimal>(type: "decimal(4,2)", nullable: true),
                    Statut = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false, defaultValue: "Inscrit")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InscriptionModule", x => x.InscriptionId);
                    table.ForeignKey(
                        name: "FK_Inscription_Etudiant",
                        column: x => x.EtudiantId,
                        principalTable: "Etudiant",
                        principalColumn: "EtudiantId");
                    table.ForeignKey(
                        name: "FK_Inscription_Module",
                        column: x => x.ModuleId,
                        principalTable: "Module",
                        principalColumn: "ModuleId");
                });

            migrationBuilder.CreateTable(
                name: "ModuleTraduction",
                columns: table => new
                {
                    ModuleId = table.Column<int>(type: "int", nullable: false),
                    Langue = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Intitule = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ModuleTraduction", x => new { x.ModuleId, x.Langue });
                    table.ForeignKey(
                        name: "FK_ModuleTraduction_Module",
                        column: x => x.ModuleId,
                        principalTable: "Module",
                        principalColumn: "ModuleId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Enseignant_UserId",
                table: "Enseignant",
                column: "UserId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EnseignantModule_ModuleId",
                table: "EnseignantModule",
                column: "ModuleId");

            migrationBuilder.CreateIndex(
                name: "IX_Etudiant_FiliereId",
                table: "Etudiant",
                column: "FiliereId");

            migrationBuilder.CreateIndex(
                name: "UQ__Etudiant__A9D10534F38CF5E2",
                table: "Etudiant",
                column: "Email",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ__Filiere__A25C5AA76A8F896A",
                table: "Filiere",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InscriptionModule_ModuleId",
                table: "InscriptionModule",
                column: "ModuleId");

            migrationBuilder.CreateIndex(
                name: "UQ_Inscription",
                table: "InscriptionModule",
                columns: new[] { "EtudiantId", "ModuleId", "AnneeUniversitaire" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Module_FiliereId",
                table: "Module",
                column: "FiliereId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EnseignantModule");

            migrationBuilder.DropTable(
                name: "FiliereTraduction");

            migrationBuilder.DropTable(
                name: "InscriptionModule");

            migrationBuilder.DropTable(
                name: "ModuleTraduction");

            migrationBuilder.DropTable(
                name: "SuiviEvaluation",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "SuiviPresence",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "Enseignant");

            migrationBuilder.DropTable(
                name: "Etudiant");

            migrationBuilder.DropTable(
                name: "Module");

            migrationBuilder.DropTable(
                name: "Filiere");
        }
    }
}
