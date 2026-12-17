#region

using CinemaTicketingSystem.Domain.BoundedContexts.Purchases;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

#endregion

namespace CinemaTicketingSystem.Infrastructure.Persistence.Purchases;

internal class PurchaseConfiguration : IEntityTypeConfiguration<Purchase>
{
    public void Configure(EntityTypeBuilder<Purchase> builder)
    {
        builder.ToTable("Purchases", "Purchases");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();

        builder.Property(x => x.PayerId)
            .HasConversion(
                payerId => payerId.Value,
                value => new PayerId(value)
            );


        builder.Property(x => x.PaymentReference).IsRequired().HasMaxLength(100);
        builder.Property(x => x.Status).IsRequired();

        // One purchase per ticket issuance, whatever the application checked before.
        builder.HasIndex(x => x.TicketIssuanceId).IsUnique();

        builder.OwnsOne(x => x.TotalPrice, priceBuilder =>
        {
            priceBuilder.Property(p => p.Amount)
                .HasColumnName("Amount")
                .HasPrecision(9, 2)
                .IsRequired();

            priceBuilder.Property(p => p.Currency)
                .HasColumnName("Currency")
                .HasMaxLength(3)
                .IsRequired();
        });
    }
}