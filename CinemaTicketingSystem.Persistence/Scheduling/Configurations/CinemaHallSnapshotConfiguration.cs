#region

using CinemaTicketingSystem.Domain.BoundedContexts.Scheduling;
using CinemaTicketingSystem.SharedKernel.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

#endregion

namespace CinemaTicketingSystem.Infrastructure.Persistence.Scheduling.Configurations;

public class CinemaHallSnapshotConfiguration : IEntityTypeConfiguration<CinemaHallSnapshot>
{
    public void Configure(EntityTypeBuilder<CinemaHallSnapshot> builder)
    {
        // Table configuration
        builder.ToTable("CinemaHallSnapshots", "scheduling");

        // Primary key
        builder.HasKey(ms => ms.Id);

        // Properties
        builder.Property(ms => ms.Id)
            .ValueGeneratedNever();


        builder.Property(ms => ms.SupportedTechnologies);

        // Optimistic concurrency: two requests cannot change one hall's programme at the same moment.
        builder.Property(ms => ms.ProgramVersion).IsConcurrencyToken();

        builder.Property(ms => ms.Seats)
            .HasConversion(seats => seats.ToString(), value => SeatLayout.Parse(value))
            .HasColumnName("Seats")
            .IsRequired()
            .HasDefaultValue(SeatLayout.Empty);
    }
}