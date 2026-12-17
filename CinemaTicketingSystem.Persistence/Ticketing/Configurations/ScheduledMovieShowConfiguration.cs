#region

using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Shows;
using CinemaTicketingSystem.SharedKernel.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

#endregion

namespace CinemaTicketingSystem.Infrastructure.Persistence.Ticketing.Configurations;

internal class ScheduledMovieShowConfiguration : IEntityTypeConfiguration<ScheduledMovieShow>
{
    public void Configure(EntityTypeBuilder<ScheduledMovieShow> builder)
    {
        builder.ToTable("ScheduledMovieShows", "Ticketing");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.MovieId).IsRequired();
        builder.Property(x => x.HallId).IsRequired();
        builder.Property(x => x.StartTime).HasColumnType("time").IsRequired();
        builder.Property(x => x.EndTime).HasColumnType("time").IsRequired();
        builder.Property(x => x.FirstScreeningDate).IsRequired();
        builder.Property(x => x.LastScreeningDate).IsRequired();
        builder.Ignore(x => x.HallSeatCount);

        builder.Property(x => x.HallSeats)
            .HasConversion(seats => seats.ToString(), value => SeatLayout.Parse(value))
            .HasColumnName("HallSeats")
            .IsRequired();

        builder.OwnsOne(x => x.TicketPrice, priceBuilder =>
        {
            priceBuilder.Property(p => p.Amount).HasColumnName("TicketAmount").HasPrecision(9, 2).IsRequired();
            priceBuilder.Property(p => p.Currency).HasColumnName("TicketCurrency").HasMaxLength(3).IsRequired();
        });
    }
}
