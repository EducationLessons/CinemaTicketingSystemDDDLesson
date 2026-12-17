#region

using Ardalis.GuardClauses;
using CinemaTicketingSystem.SharedKernel;
using CinemaTicketingSystem.SharedKernel.AggregateRoot;
using CinemaTicketingSystem.SharedKernel.ValueObjects;

#endregion

namespace CinemaTicketingSystem.Domain.BoundedContexts.Purchases;

public enum PaymentRequestStatus
{
    Open,
    Paid,
    Cancelled
}

/// <summary>
///     Purchases' own copy of something that waits to be paid: who owes how much, and until when. It arrives
///     through an integration event from Ticketing, so a payment is checked without asking another bounded
///     context. Its id is the id of the ticket issuance.
/// </summary>
public class PaymentRequest : AggregateRoot<Guid>
{
    protected PaymentRequest()
    {
    }

    public PaymentRequest(Guid ticketIssuanceId, PayerId payerId, Price amountDue, DateTime paymentDueUtc)
    {
        Id = Guard.Against.Default(ticketIssuanceId, nameof(ticketIssuanceId));
        PayerId = Guard.Against.Null(payerId, nameof(payerId));
        AmountDue = Guard.Against.Null(amountDue, nameof(amountDue)).Copy();
        PaymentDueUtc = paymentDueUtc;
        Status = PaymentRequestStatus.Open;
    }

    public PayerId PayerId { get; private set; } = null!;
    public Price AmountDue { get; private set; } = null!;
    public DateTime PaymentDueUtc { get; private set; }
    public PaymentRequestStatus Status { get; private set; }

    public bool IsOwedBy(PayerId payerId)
    {
        return PayerId == payerId;
    }

    /// <summary>A payment is accepted only once, in time, and for exactly the amount that is due.</summary>
    public DomainResult EnsurePayable(Price amountOffered)
    {
        if (Status == PaymentRequestStatus.Paid)
            return DomainResult.Failure(ErrorCodes.TicketIssuanceAlreadyPaid);

        if (Status == PaymentRequestStatus.Cancelled)
            return DomainResult.Failure(ErrorCodes.TicketIssuanceCancelled);

        if (DomainClock.UtcNow > PaymentDueUtc)
            return DomainResult.Failure(ErrorCodes.PaymentWindowExpired);

        return amountOffered != AmountDue
            ? DomainResult.Failure(ErrorCodes.PurchasePriceMismatch, amountOffered.Amount, amountOffered.Currency,
                AmountDue.Amount, AmountDue.Currency)
            : DomainResult.Success();
    }

    public void MarkPaid()
    {
        Status = PaymentRequestStatus.Paid;
    }

    /// <summary>Called when Ticketing cancelled the issuance. A request that was already paid stays paid.</summary>
    public void Cancel()
    {
        if (Status == PaymentRequestStatus.Open) Status = PaymentRequestStatus.Cancelled;
    }
}
