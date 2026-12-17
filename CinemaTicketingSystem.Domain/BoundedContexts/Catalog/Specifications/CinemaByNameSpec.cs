#region

using CinemaTicketingSystem.Domain.Repositories;

#endregion

namespace CinemaTicketingSystem.Domain.BoundedContexts.Catalog.Specifications;

public sealed class CinemaByNameSpec : Specification<Cinema>
{
    public CinemaByNameSpec(string name)
    {
        AddCriteria(x => x.Name == name);
    }
}
