using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Invernadero.Web.Datos.Migraciones
{
    /// <inheritdoc />
    public partial class Inicial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PerfilesCultivo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Nombre = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    TempMin = table.Column<double>(type: "REAL", nullable: false),
                    TempMax = table.Column<double>(type: "REAL", nullable: false),
                    HumAireMin = table.Column<double>(type: "REAL", nullable: false),
                    HumAireMax = table.Column<double>(type: "REAL", nullable: false),
                    HumSueloMin = table.Column<double>(type: "REAL", nullable: false),
                    HumSueloMax = table.Column<double>(type: "REAL", nullable: false),
                    LuzMin = table.Column<double>(type: "REAL", nullable: false),
                    LuzMax = table.Column<double>(type: "REAL", nullable: false),
                    DuracionRiegoMin = table.Column<int>(type: "INTEGER", nullable: false),
                    EsperaRiegoMin = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PerfilesCultivo", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Usuarios",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Nombre = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Correo = table.Column<string>(type: "TEXT", maxLength: 150, nullable: false),
                    HashContrasena = table.Column<string>(type: "TEXT", nullable: false),
                    Rol = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    Activo = table.Column<bool>(type: "INTEGER", nullable: false),
                    FechaCreacionUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Usuarios", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Zonas",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Nombre = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    Descripcion = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    DispositivoId = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    PerfilCultivoId = table.Column<int>(type: "INTEGER", nullable: false),
                    Modo = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    Activa = table.Column<bool>(type: "INTEGER", nullable: false),
                    CaudalLitrosPorMinuto = table.Column<double>(type: "REAL", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Zonas", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Zonas_PerfilesCultivo_PerfilCultivoId",
                        column: x => x.PerfilCultivoId,
                        principalTable: "PerfilesCultivo",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Actuadores",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ZonaId = table.Column<int>(type: "INTEGER", nullable: false),
                    Tipo = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    Encendido = table.Column<bool>(type: "INTEGER", nullable: false),
                    UltimoCambioUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Actuadores", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Actuadores_Zonas_ZonaId",
                        column: x => x.ZonaId,
                        principalTable: "Zonas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Alertas",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ZonaId = table.Column<int>(type: "INTEGER", nullable: false),
                    Tipo = table.Column<string>(type: "TEXT", maxLength: 30, nullable: false),
                    Variable = table.Column<string>(type: "TEXT", maxLength: 20, nullable: true),
                    Actuador = table.Column<string>(type: "TEXT", maxLength: 20, nullable: true),
                    ValorObservado = table.Column<double>(type: "REAL", nullable: true),
                    Umbral = table.Column<double>(type: "REAL", nullable: true),
                    Severidad = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    Estado = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    Mensaje = table.Column<string>(type: "TEXT", maxLength: 300, nullable: false),
                    FechaCreacionUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    FechaAtencionUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    AtendidaPorUsuarioId = table.Column<int>(type: "INTEGER", nullable: true),
                    Comentario = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Alertas", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Alertas_Usuarios_AtendidaPorUsuarioId",
                        column: x => x.AtendidaPorUsuarioId,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Alertas_Zonas_ZonaId",
                        column: x => x.ZonaId,
                        principalTable: "Zonas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "EventosSistema",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    FechaUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    ZonaId = table.Column<int>(type: "INTEGER", nullable: true),
                    UsuarioId = table.Column<int>(type: "INTEGER", nullable: true),
                    Tipo = table.Column<string>(type: "TEXT", maxLength: 30, nullable: false),
                    Actuador = table.Column<string>(type: "TEXT", maxLength: 20, nullable: true),
                    Accion = table.Column<string>(type: "TEXT", maxLength: 20, nullable: true),
                    Regla = table.Column<string>(type: "TEXT", maxLength: 20, nullable: true),
                    ValorObservado = table.Column<double>(type: "REAL", nullable: true),
                    Descripcion = table.Column<string>(type: "TEXT", maxLength: 300, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EventosSistema", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EventosSistema_Usuarios_UsuarioId",
                        column: x => x.UsuarioId,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_EventosSistema_Zonas_ZonaId",
                        column: x => x.ZonaId,
                        principalTable: "Zonas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Lecturas",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ZonaId = table.Column<int>(type: "INTEGER", nullable: false),
                    DispositivoId = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    FechaUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Temperatura = table.Column<double>(type: "REAL", nullable: false),
                    HumedadAire = table.Column<double>(type: "REAL", nullable: false),
                    HumedadSuelo = table.Column<double>(type: "REAL", nullable: false),
                    Luz = table.Column<double>(type: "REAL", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Lecturas", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Lecturas_Zonas_ZonaId",
                        column: x => x.ZonaId,
                        principalTable: "Zonas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PeriodosRiego",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ZonaId = table.Column<int>(type: "INTEGER", nullable: false),
                    InicioUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                    FinUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                    Origen = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PeriodosRiego", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PeriodosRiego_Zonas_ZonaId",
                        column: x => x.ZonaId,
                        principalTable: "Zonas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RiegosProgramados",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ZonaId = table.Column<int>(type: "INTEGER", nullable: false),
                    HoraLocal = table.Column<TimeOnly>(type: "TEXT", nullable: false),
                    DuracionMin = table.Column<int>(type: "INTEGER", nullable: false),
                    Activo = table.Column<bool>(type: "INTEGER", nullable: false),
                    UltimaEjecucionFechaLocal = table.Column<DateOnly>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RiegosProgramados", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RiegosProgramados_Zonas_ZonaId",
                        column: x => x.ZonaId,
                        principalTable: "Zonas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Actuadores_ZonaId_Tipo",
                table: "Actuadores",
                columns: new[] { "ZonaId", "Tipo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Alertas_AtendidaPorUsuarioId",
                table: "Alertas",
                column: "AtendidaPorUsuarioId");

            migrationBuilder.CreateIndex(
                name: "IX_Alertas_ZonaId_Estado",
                table: "Alertas",
                columns: new[] { "ZonaId", "Estado" });

            migrationBuilder.CreateIndex(
                name: "IX_EventosSistema_FechaUtc",
                table: "EventosSistema",
                column: "FechaUtc");

            migrationBuilder.CreateIndex(
                name: "IX_EventosSistema_UsuarioId",
                table: "EventosSistema",
                column: "UsuarioId");

            migrationBuilder.CreateIndex(
                name: "IX_EventosSistema_ZonaId",
                table: "EventosSistema",
                column: "ZonaId");

            migrationBuilder.CreateIndex(
                name: "IX_Lecturas_ZonaId_FechaUtc",
                table: "Lecturas",
                columns: new[] { "ZonaId", "FechaUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_PerfilesCultivo_Nombre",
                table: "PerfilesCultivo",
                column: "Nombre",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PeriodosRiego_ZonaId_InicioUtc",
                table: "PeriodosRiego",
                columns: new[] { "ZonaId", "InicioUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_RiegosProgramados_ZonaId",
                table: "RiegosProgramados",
                column: "ZonaId");

            migrationBuilder.CreateIndex(
                name: "IX_Usuarios_Correo",
                table: "Usuarios",
                column: "Correo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Zonas_DispositivoId",
                table: "Zonas",
                column: "DispositivoId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Zonas_Nombre",
                table: "Zonas",
                column: "Nombre",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Zonas_PerfilCultivoId",
                table: "Zonas",
                column: "PerfilCultivoId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Actuadores");

            migrationBuilder.DropTable(
                name: "Alertas");

            migrationBuilder.DropTable(
                name: "EventosSistema");

            migrationBuilder.DropTable(
                name: "Lecturas");

            migrationBuilder.DropTable(
                name: "PeriodosRiego");

            migrationBuilder.DropTable(
                name: "RiegosProgramados");

            migrationBuilder.DropTable(
                name: "Usuarios");

            migrationBuilder.DropTable(
                name: "Zonas");

            migrationBuilder.DropTable(
                name: "PerfilesCultivo");
        }
    }
}
