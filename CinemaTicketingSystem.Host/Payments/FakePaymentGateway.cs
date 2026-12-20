#region

using CinemaTicketingSystem.Application.Contracts.Contracts;

#endregion

namespace CinemaTicketingSystem.WebApi.Host.Payments;

/// <summary>
///     A stand-in for a real payment provider, for development, the web app and the .http scenarios. It approves
///     every card except two test numbers and only logs what a real provider would do. No card data is kept.
/// </summary>
public sealed class FakePaymentGateway(ILogger<FakePaymentGateway> logger) : IPaymentGateway
{
    /// <summary>A valid card number that this gateway always declines, to try the "payment declined" path.</summary>
    public const string DeclinedCardNumber = "4000000000000002";

    /// <summary>A valid card number that never has enough money, to try the "insufficient funds" path.</summary>
    public const string InsufficientFundsCardNumber = "4000000000009995";

    public Task<PaymentResult> ChargeAsync(PaymentCard card, decimal amount, string currency,
        CancellationToken cancellationToken = default)
    {
        string lastFour = card.Number.Length >= 4 ? card.Number[^4..] : card.Number;

        if (card.Number == DeclinedCardNumber)
        {
            logger.LogInformation("[Payment] declined {Amount} {Currency} on card ending {LastFour}", amount,
                currency, lastFour);
            return Task.FromResult(PaymentResult.Declined("card_declined"));
        }

        if (card.Number == InsufficientFundsCardNumber)
        {
            logger.LogInformation("[Payment] insufficient funds for {Amount} {Currency} on card ending {LastFour}",
                amount, currency, lastFour);
            return Task.FromResult(PaymentResult.Declined(PaymentResult.InsufficientFundsReason));
        }

        string reference = $"pay_{Guid.CreateVersion7():N}";

        logger.LogInformation("[Payment] charged {Amount} {Currency} on card ending {LastFour} ({Reference})",
            amount, currency, lastFour, reference);

        return Task.FromResult(PaymentResult.Approved(reference));
    }

    public Task RefundAsync(string paymentReference, CancellationToken cancellationToken = default)
    {
        logger.LogInformation("[Payment] refunded {Reference}", paymentReference);
        return Task.CompletedTask;
    }
}
