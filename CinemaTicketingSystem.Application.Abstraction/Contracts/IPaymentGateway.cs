namespace CinemaTicketingSystem.Application.Contracts.Contracts;

public record PaymentCard(string Number, string HolderName, string ExpirationDate, string SecurityNumber);

public record PaymentResult(bool IsApproved, string? PaymentReference, string? DeclineReason)
{
    /// <summary>The decline reason a provider gives when the card has not enough money.</summary>
    public const string InsufficientFundsReason = "insufficient_funds";

    public bool IsInsufficientFunds => !IsApproved && DeclineReason == InsufficientFundsReason;

    public static PaymentResult Approved(string paymentReference)
    {
        return new PaymentResult(true, paymentReference, null);
    }

    public static PaymentResult Declined(string reason)
    {
        return new PaymentResult(false, null, reason);
    }
}

/// <summary>
///     The payment provider, seen from Purchases. Card data is handed to the provider and never stored; only the
///     provider's reference of the charge is kept.
/// </summary>
public interface IPaymentGateway
{
    Task<PaymentResult> ChargeAsync(PaymentCard card, decimal amount, string currency,
        CancellationToken cancellationToken = default);

    Task RefundAsync(string paymentReference, CancellationToken cancellationToken = default);
}
