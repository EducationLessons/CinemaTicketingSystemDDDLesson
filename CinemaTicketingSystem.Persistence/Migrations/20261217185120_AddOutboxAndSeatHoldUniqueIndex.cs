using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CinemaTicketingSystem.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261217185120_AddOutboxAndSeatHoldUniqueIndex : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "messaging");

        migrationBuilder.CreateTable(
            name: "OutboxMessages",
            schema: "messaging",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                EventName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                Payload = table.Column<string>(type: "nvarchar(max)", nullable: false),
                OccurredOnUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                ProcessedOnUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Attempts = table.Column<int>(type: "int", nullable: false),
                LastError = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OutboxMessages", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_OutboxMessages_ProcessedOnUtc_OccurredOnUtc",
            schema: "messaging",
            table: "OutboxMessages",
            columns: new[] { "ProcessedOnUtc", "OccurredOnUtc" });

        // Written by hand: Row/Number belong to the owned SeatPosition, and EF cannot model an index that spans
        // the owner and an owned type. The index is the last line of defence for the rule "one seat of a
        // screening is held by at most one customer"; expired holds are deleted before a seat is held again.
        // Seat holds live for a few minutes, so existing rows (which may contain duplicates) are discarded.
        migrationBuilder.Sql("DELETE FROM [Ticketing].[SeatHolds];");

        migrationBuilder.CreateIndex(
            name: "UX_SeatHolds_Screening_Seat",
            schema: "Ticketing",
            table: "SeatHolds",
            columns: new[] { "ScheduledMovieShowId", "ScreeningDate", "Row", "Number" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "UX_SeatHolds_Screening_Seat",
            schema: "Ticketing",
            table: "SeatHolds");

        migrationBuilder.DropTable(
            name: "OutboxMessages",
            schema: "messaging");
    }
}
