using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NexusCol.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AgregarAseguradorasYAfiliacion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "AseguradoraId",
                table: "Usuarios",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NumeroAfiliacion",
                table: "Usuarios",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "RegimenAfiliacion",
                table: "Usuarios",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "AseguradoraId",
                table: "Pagos",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AseguradoraNombre",
                table: "Pagos",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "MontoCubierto",
                table: "Pagos",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "PorcentajeCubierto",
                table: "Pagos",
                type: "numeric(5,2)",
                precision: 5,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.CreateTable(
                name: "Aseguradoras",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Nombre = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Nit = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    PorcentajeCobertura = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    Activa = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Aseguradoras", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Aseguradoras_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalTable: "Tenants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Aseguradoras_TenantId_Nit",
                table: "Aseguradoras",
                columns: new[] { "TenantId", "Nit" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Aseguradoras");

            migrationBuilder.DropColumn(
                name: "AseguradoraId",
                table: "Usuarios");

            migrationBuilder.DropColumn(
                name: "NumeroAfiliacion",
                table: "Usuarios");

            migrationBuilder.DropColumn(
                name: "RegimenAfiliacion",
                table: "Usuarios");

            migrationBuilder.DropColumn(
                name: "AseguradoraId",
                table: "Pagos");

            migrationBuilder.DropColumn(
                name: "AseguradoraNombre",
                table: "Pagos");

            migrationBuilder.DropColumn(
                name: "MontoCubierto",
                table: "Pagos");

            migrationBuilder.DropColumn(
                name: "PorcentajeCubierto",
                table: "Pagos");
        }
    }
}
