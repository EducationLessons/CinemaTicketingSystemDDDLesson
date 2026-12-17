#region

using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Reservations;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

#endregion

namespace CinemaTicketingSystem.Infrastructure.Persistence.Ticketing.Configurations;

internal class ReservationConfiguration : IEntityTypeConfiguration<Reservation>
{
    public void Configure(EntityTypeBuilder<Reservation> builder)
    {
        builder.ToTable("Reservations", "Ticketing");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.ScheduledMovieShowId).IsRequired();
        builder.Property(x => x.CustomerId).IsRequired();
        builder.Property(x => x.ReservationTime);
        builder.Property(x => x.ExpirationTime);
        builder.Property(x => x.Status).IsRequired();
        builder.Property(x => x.ScreeningDate).IsRequired();

        builder.Property(x => x.CustomerId)
            .HasConversion(
                customerId => customerId.Value,
                value => new CustomerId(value)
            );

        builder.HasMany(x => x.ReservationSeatList).WithOne(y => y.Reservation);

        builder.Metadata.FindNavigation(nameof(Reservation.ReservationSeatList))!.SetField("_reservationSeatList");

        // The aggregate is always loaded whole; no lazy loading.
        builder.Navigation(x => x.ReservationSeatList).AutoInclude();
    }
}