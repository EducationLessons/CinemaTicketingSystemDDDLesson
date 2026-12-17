using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CinemaTicketingSystem.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261217223721_AddScreeningPeriodPaymentWindowAndPaymentRequests : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTime>(
            name: "PaymentDueUtc",
            schema: "Ticketing",
            table: "TicketIssuance",
            type: "datetime2",
            nullable: true);

        migrationBuilder.AddColumn<DateOnly>(
            name: "FirstScreeningDate",
            schema: "scheduling",
            table: "Schedules",
            type: "date",
            nullable: false,
            defaultValue: new DateOnly(1, 1, 1));

        migrationBuilder.AddColumn<DateOnly>(
            name: "LastScreeningDate",
            schema: "scheduling",
            table: "Schedules",
            type: "date",
            nullable: false,
            defaultValue: new DateOnly(1, 1, 1));

        migrationBuilder.AddColumn<DateOnly>(
            name: "FirstScreeningDate",
            schema: "Ticketing",
            table: "ScheduledMovieShows",
            type: "date",
            nullable: false,
            defaultValue: new DateOnly(1, 1, 1));

        migrationBuilder.AddColumn<DateOnly>(
            name: "LastScreeningDate",
            schema: "Ticketing",
            table: "ScheduledMovieShows",
            type: "date",
            nullable: false,
            defaultValue: new DateOnly(1, 1, 1));

        migrationBuilder.AddColumn<string>(
            name: "PaymentReference",
            schema: "Purchases",
            table: "Purchases",
            type: "nvarchar(100)",
            maxLength: 100,
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<DateTime>(
            name: "RefundedAt",
            schema: "Purchases",
            table: "Purchases",
            type: "datetime2",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "Status",
            schema: "Purchases",
            table: "Purchases",
            type: "int",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<DateOnly>(
            name: "EarliestScreeningDate",
            schema: "scheduling",
            table: "MovieSnapshot",
            type: "date",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "ProgramVersion",
            schema: "scheduling",
            table: "CinemaHallSnapshots",
            type: "int",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.CreateTable(
            name: "PaymentRequests",
            schema: "Purchases",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                PayerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Amount = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: false),
                Currency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                PaymentDueUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                Status = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PaymentRequests", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Purchases_TicketIssuanceId",
            schema: "Purchases",
            table: "Purchases",
            column: "TicketIssuanceId",
            unique: true);

        // ---- Written by hand from here on -------------------------------------------------------------------

        // Shows scheduled before screening periods existed play "always"; the same for Ticketing's copies.
        migrationBuilder.Sql("""
            UPDATE [scheduling].[Schedules]
            SET FirstScreeningDate = '2000-01-01', LastScreeningDate = '2099-12-31'
            WHERE FirstScreeningDate = '0001-01-01';

            UPDATE [Ticketing].[ScheduledMovieShows]
            SET FirstScreeningDate = '2000-01-01', LastScreeningDate = '2099-12-31'
            WHERE FirstScreeningDate = '0001-01-01';

            UPDATE [Purchases].[Purchases]
            SET PaymentReference = CONCAT('legacy_', Id)
            WHERE PaymentReference = '';
            """);

        // Unpaid issuances have no payment deadline and no payment request in Purchases: they are cancelled.
        // Seats that were sold twice before this fix keep one paid issuance; the others are cancelled and have
        // to be refunded by hand (they stay in the table with Status = 2 and a purchase row).
        migrationBuilder.Sql("""
            UPDATE [Ticketing].[TicketIssuance] SET Status = 2 WHERE Status = 0;

            WITH sold AS (
                SELECT i.Id,
                       ROW_NUMBER() OVER (PARTITION BY i.ScheduledMovieShowId, i.ScreeningDate, t.[Row], t.[Number]
                                          ORDER BY i.Id) AS n
                FROM [Ticketing].[Tickets] AS t
                JOIN [Ticketing].[TicketIssuance] AS i ON i.Id = t.TicketIssuanceId
                WHERE i.Status = 1)
            UPDATE [Ticketing].[TicketIssuance]
            SET Status = 2
            WHERE Id IN (SELECT Id FROM sold WHERE n > 1);
            """);

        // The last line of defence for "one seat of a screening is sold once": an indexed view over the tickets of
        // every live issuance (0 = waiting for payment, 1 = paid) with a unique index. The seat and the screening
        // live in two tables, so an ordinary unique index cannot express the rule.
        migrationBuilder.Sql("""
            CREATE VIEW [Ticketing].[LiveTicketSeats] WITH SCHEMABINDING AS
            SELECT i.ScheduledMovieShowId, i.ScreeningDate, t.[Row], t.[Number]
            FROM [Ticketing].[Tickets] AS t
            INNER JOIN [Ticketing].[TicketIssuance] AS i ON i.Id = t.TicketIssuanceId
            WHERE i.Status IN (0, 1);
            """);

        migrationBuilder.Sql("""
            CREATE UNIQUE CLUSTERED INDEX [UX_LiveTicketSeats_Screening_Seat]
            ON [Ticketing].[LiveTicketSeats] (ScheduledMovieShowId, ScreeningDate, [Row], [Number]);
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("DROP VIEW IF EXISTS [Ticketing].[LiveTicketSeats];");

        migrationBuilder.DropTable(
            name: "PaymentRequests",
            schema: "Purchases");

        migrationBuilder.DropIndex(
            name: "IX_Purchases_TicketIssuanceId",
            schema: "Purchases",
            table: "Purchases");

        migrationBuilder.DropColumn(
            name: "PaymentDueUtc",
            schema: "Ticketing",
            table: "TicketIssuance");

        migrationBuilder.DropColumn(
            name: "FirstScreeningDate",
            schema: "scheduling",
            table: "Schedules");

        migrationBuilder.DropColumn(
            name: "LastScreeningDate",
            schema: "scheduling",
            table: "Schedules");

        migrationBuilder.DropColumn(
            name: "FirstScreeningDate",
            schema: "Ticketing",
            table: "ScheduledMovieShows");

        migrationBuilder.DropColumn(
            name: "LastScreeningDate",
            schema: "Ticketing",
            table: "ScheduledMovieShows");

        migrationBuilder.DropColumn(
            name: "PaymentReference",
            schema: "Purchases",
            table: "Purchases");

        migrationBuilder.DropColumn(
            name: "RefundedAt",
            schema: "Purchases",
            table: "Purchases");

        migrationBuilder.DropColumn(
            name: "Status",
            schema: "Purchases",
            table: "Purchases");

        migrationBuilder.DropColumn(
            name: "EarliestScreeningDate",
            schema: "scheduling",
            table: "MovieSnapshot");

        migrationBuilder.DropColumn(
            name: "ProgramVersion",
            schema: "scheduling",
            table: "CinemaHallSnapshots");
    }
}
