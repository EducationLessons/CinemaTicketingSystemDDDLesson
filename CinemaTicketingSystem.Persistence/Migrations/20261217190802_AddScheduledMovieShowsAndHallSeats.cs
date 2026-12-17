using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CinemaTicketingSystem.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261217190802_AddScheduledMovieShowsAndHallSeats : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "Seats",
            schema: "scheduling",
            table: "CinemaHallSnapshots",
            type: "nvarchar(max)",
            nullable: false,
            defaultValue: "");

        migrationBuilder.CreateTable(
            name: "ScheduledMovieShows",
            schema: "Ticketing",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                MovieId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                HallId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                StartTime = table.Column<TimeOnly>(type: "time", nullable: false),
                EndTime = table.Column<TimeOnly>(type: "time", nullable: false),
                TicketAmount = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: false),
                TicketCurrency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                HallSeats = table.Column<string>(type: "nvarchar(max)", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ScheduledMovieShows", x => x.Id);
            });

            // One-off backfill for databases created before this migration. From now on both tables are filled by
            // integration events (CinemaHallCreatedIntegrationEvent, MovieScheduledIntegrationEvent); this copies what
            // those events would have carried for the halls and schedules that already exist.
            migrationBuilder.Sql("""
                UPDATE snapshot
                SET Seats = ISNULL((SELECT STRING_AGG(CONCAT(RTRIM(seat.[Row]), ':', seat.[Number]), ',')
                                    FROM [catalogs].[Seats] AS seat
                                    WHERE seat.CinemaHallId = snapshot.Id), '')
                FROM [scheduling].[CinemaHallSnapshots] AS snapshot;
                """);

            migrationBuilder.Sql("""
                INSERT INTO [Ticketing].[ScheduledMovieShows]
                    (Id, MovieId, HallId, StartTime, EndTime, TicketAmount, TicketCurrency, HallSeats)
                SELECT schedule.Id, schedule.MovieId, schedule.HallId, schedule.ShowTime_StartTime,
                       schedule.ShowTime_EndTime, schedule.Amount, schedule.Currency, ISNULL(snapshot.Seats, '')
                FROM [scheduling].[Schedules] AS schedule
                LEFT JOIN [scheduling].[CinemaHallSnapshots] AS snapshot ON snapshot.Id = schedule.HallId;
                """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "ScheduledMovieShows",
            schema: "Ticketing");

        migrationBuilder.DropColumn(
            name: "Seats",
            schema: "scheduling",
            table: "CinemaHallSnapshots");
    }
}
