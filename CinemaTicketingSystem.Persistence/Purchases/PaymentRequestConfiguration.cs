#region

using CinemaTicketingSystem.Domain.BoundedContexts.Purchases;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

#endregion

namespace CinemaTicketingSystem.Infrastructure.Persistence.Purchases;

internal class PaymentRequestConfiguration : IEntityTypeConfiguration<PaymentRequest>
{
    public void Configure(EntityTypeBuilder<PaymentRequest> builder)
    {
        builder.ToTable("PaymentRequests", "Purchases");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.Status).IsRequired();
        builder.Property(x => x.PaymentDueUtc).IsRequired();

        builder.Property(x => x.PayerId)
            .HasConversion(
                payerId => payerId.Value,
                value => new PayerId(value)
            );

        builder.OwnsOne(x => x.AmountDue, priceBuilder =>
        {
            priceBuilder.Property(p => p.Amount).HasColumnName("Amount").HasPrecision(9, 2).IsRequired();
            priceBuilder.Property(p => p.Currency).HasColumnName("Currency").HasMaxLength(3).IsRequired();
        });
    }
}
