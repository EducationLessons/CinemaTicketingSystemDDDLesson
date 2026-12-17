#region

using CinemaTicketingSystem.SharedKernel;
using CinemaTicketingSystem.Domain.BoundedContexts.Accounts.ValueObjects;
using CinemaTicketingSystem.SharedKernel.AggregateRoot;

#endregion

namespace CinemaTicketingSystem.Domain.BoundedContexts.Accounts;

public class RefreshToken : AggregateRoot
{
    protected RefreshToken()
    {
    }

    public RefreshToken(string token, DateTime expiration, UserId userId)
    {
        Token = token;
        Expiration = expiration;
        UserId = userId;
    }

    public string Token { get; private set; } = null!;
    public DateTime Expiration { get; private set; }
    public bool IsExpired => DomainClock.UtcNow >= Expiration;
    public UserId UserId { get; private set; } = null!;


    public void Renew(string token, DateTime expiration)
    {
        Token = token;
        Expiration = expiration;
    }

    protected override object?[] GetKeys()
    {
        return [UserId];
    }
}