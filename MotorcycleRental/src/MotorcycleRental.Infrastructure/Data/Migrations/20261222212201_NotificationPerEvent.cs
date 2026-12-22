using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MotorcycleRental.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class NotificationPerEvent : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "SourceEventId",
                table: "MotorcycleEvents",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "UX_MotorcycleEvents_SourceEventId",
                table: "MotorcycleEvents",
                column: "SourceEventId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_MotorcycleEvents_SourceEventId",
                table: "MotorcycleEvents");

            migrationBuilder.DropColumn(
                name: "SourceEventId",
                table: "MotorcycleEvents");
        }
    }
}
