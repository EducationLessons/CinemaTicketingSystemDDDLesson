namespace CinemaTicketingSystem.Infrastructure.Messaging.EventFeed;

/// <summary>Reads the bounded context of a type from its namespace, in the names the domain uses.</summary>
public static class BoundedContextNames
{
    private const string DomainMarker = ".BoundedContexts.";
    private const string ApplicationMarker = "CinemaTicketingSystem.Application.";

    // The application layer's folders are not all named like the domain's bounded contexts.
    private static readonly Dictionary<string, string> ApplicationFolders = new()
    {
        ["Purchase"] = "Purchases",
        ["Schedules"] = "Scheduling",
        ["Catalog"] = "Catalog",
        ["Ticketing"] = "Ticketing",
        ["Account"] = "Accounts",
        ["Accounts"] = "Accounts"
    };

    public static string? Of(Type type)
    {
        string? ns = type.Namespace;
        if (ns is null) return null;

        int domain = ns.IndexOf(DomainMarker, StringComparison.Ordinal);
        if (domain >= 0) return FirstSegment(ns[(domain + DomainMarker.Length)..]);

        if (ns.StartsWith(ApplicationMarker, StringComparison.Ordinal) &&
            ApplicationFolders.TryGetValue(FirstSegment(ns[ApplicationMarker.Length..]), out string? name))
            return name;

        return null;
    }

    private static string FirstSegment(string ns)
    {
        int dot = ns.IndexOf('.');
        return dot < 0 ? ns : ns[..dot];
    }
}
