using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NexusCol.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AgregarRecordatorioReserva : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "RecordatorioEnviadoUtc",
                table: "Reservas",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Reservas_RecordatorioEnviadoUtc_Estado_FechaInicioUtc",
                table: "Reservas",
                columns: new[] { "RecordatorioEnviadoUtc", "Estado", "FechaInicioUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Reservas_RecordatorioEnviadoUtc_Estado_FechaInicioUtc",
                table: "Reservas");

            migrationBuilder.DropColumn(
                name: "RecordatorioEnviadoUtc",
                table: "Reservas");
        }
    }
}
