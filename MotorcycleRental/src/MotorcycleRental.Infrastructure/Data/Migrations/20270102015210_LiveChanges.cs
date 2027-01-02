using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MotorcycleRental.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class LiveChanges : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "LiveChanges",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    RecordId = table.Column<Guid>(type: "uuid", nullable: false),
                    PaymentStatus = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    Available = table.Column<bool>(type: "boolean", nullable: true),
                    Subject = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LiveChanges", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_LiveChanges_CreatedAt",
                table: "LiveChanges",
                column: "CreatedAt");

            // Written in the statement that stores the fact (D304): no trip more, and no write of these tables can forget it.
            // clock_timestamp() and not now(), which is the start of the transaction. A sentence in each place of the C# that
            // stores one of these facts points here.
            migrationBuilder.Sql("""
                CREATE FUNCTION live_change_of_rental() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    INSERT INTO "LiveChanges" ("Id", "Kind", "RecordId", "Available", "CreatedAt")
                    VALUES (gen_random_uuid(), 'Availability', NEW."MotorcycleId", NEW."Status" <> 'Active', clock_timestamp());
                    RETURN NULL;
                END $$;

                CREATE TRIGGER live_change_rented AFTER INSERT ON "Rentals" FOR EACH ROW
                    WHEN (NEW."Status" = 'Active') EXECUTE FUNCTION live_change_of_rental();

                CREATE TRIGGER live_change_returned AFTER UPDATE ON "Rentals" FOR EACH ROW
                    WHEN (OLD."Status" = 'Active' AND NEW."Status" <> 'Active') EXECUTE FUNCTION live_change_of_rental();

                -- A driver with no "Subject" gives no row: nobody can sign in as them
                CREATE FUNCTION live_change_of_payment() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    INSERT INTO "LiveChanges" ("Id", "Kind", "RecordId", "PaymentStatus", "Subject", "CreatedAt")
                    SELECT gen_random_uuid(), 'Payment', NEW."RentalId", NEW."Status", d."Subject", clock_timestamp()
                    FROM "Rentals" r JOIN "Drivers" d ON d."Id" = r."DriverId"
                    WHERE r."Id" = NEW."RentalId" AND d."Subject" IS NOT NULL;
                    RETURN NULL;
                END $$;

                CREATE TRIGGER live_change_payment AFTER UPDATE ON "Payments" FOR EACH ROW
                    WHEN (OLD."Status" <> NEW."Status") EXECUTE FUNCTION live_change_of_payment();

                CREATE FUNCTION live_change_of_notification() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    INSERT INTO "LiveChanges" ("Id", "Kind", "RecordId", "CreatedAt")
                    VALUES (gen_random_uuid(), 'Notification', NEW."Id", clock_timestamp());
                    RETURN NULL;
                END $$;

                CREATE TRIGGER live_change_notification AFTER INSERT ON "MotorcycleEvents" FOR EACH ROW
                    EXECUTE FUNCTION live_change_of_notification();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER live_change_rented ON "Rentals";
                DROP TRIGGER live_change_returned ON "Rentals";
                DROP TRIGGER live_change_payment ON "Payments";
                DROP TRIGGER live_change_notification ON "MotorcycleEvents";
                DROP FUNCTION live_change_of_rental();
                DROP FUNCTION live_change_of_payment();
                DROP FUNCTION live_change_of_notification();
                """);

            migrationBuilder.DropTable(
                name: "LiveChanges");
        }
    }
}
