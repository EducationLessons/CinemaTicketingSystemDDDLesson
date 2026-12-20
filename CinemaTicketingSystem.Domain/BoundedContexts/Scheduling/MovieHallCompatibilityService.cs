#region

using CinemaTicketingSystem.SharedKernel;

#endregion

namespace CinemaTicketingSystem.Domain.BoundedContexts.Scheduling;

public class MovieHallCompatibilityService : IDomainService
{
    private const int MinimumImaxSeatCount = 100;

    /// <summary>
    ///     Checks if the given movie is compatible with the specified cinema hall.
    /// </summary>
    public DomainResult IsCompatible(MovieSnapshot movie, CinemaHallSnapshot hall)
    {
        //    •	hall.SupportedTechnologies = 3(Standard ve IMAX)
        //    •	movie.SupportedTechnology = 2(IMAX)
        //hall.SupportedTechnologies & movie.SupportedTechnology işlemi:
        //    •	3 & 2 = 2


        // Check if the hall supports the movie's required technology
        bool technologySupported = (hall.SupportedTechnologies & movie.SupportedTechnology) == movie.SupportedTechnology;


        if (movie.SupportedTechnology.HasFlag(ScreeningTechnology.IMAX))
            if (hall.SeatCount < MinimumImaxSeatCount)
                return DomainResult.Failure(ErrorCodes.ImaxRequiresMinimumSeats, MinimumImaxSeatCount);

        return !technologySupported
            ? DomainResult.Failure(ErrorCodes.HallTechnologyNotSupported)
            : DomainResult.Success();
    }
}