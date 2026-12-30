using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MotorcycleRental.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class LicencePhotoReference : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<uint>(
                name: "xmin",
                table: "Drivers",
                type: "xid",
                rowVersion: true,
                nullable: false,
                defaultValue: 0u);

            // Those files were in the disk of a container and are gone with it (#24). Down does not bring the links back.
            migrationBuilder.Sql("""UPDATE "Drivers" SET "CNHImageUrl" = NULL WHERE "CNHImageUrl" LIKE '/temp-storage/%';""");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "xmin",
                table: "Drivers");
        }
    }
}
