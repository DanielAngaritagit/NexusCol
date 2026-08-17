using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NexusCol.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class HorarioComercialTenant : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "DiasLaborales",
                table: "Tenants",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<TimeOnly>(
                name: "HoraAperturaLocal",
                table: "Tenants",
                type: "time without time zone",
                nullable: false,
                defaultValue: new TimeOnly(0, 0, 0));

            migrationBuilder.AddColumn<TimeOnly>(
                name: "HoraCierreLocal",
                table: "Tenants",
                type: "time without time zone",
                nullable: false,
                defaultValue: new TimeOnly(0, 0, 0));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DiasLaborales",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "HoraAperturaLocal",
                table: "Tenants");

            migrationBuilder.DropColumn(
                name: "HoraCierreLocal",
                table: "Tenants");
        }
    }
}
