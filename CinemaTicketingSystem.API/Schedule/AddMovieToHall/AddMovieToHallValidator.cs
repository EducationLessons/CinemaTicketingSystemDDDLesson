#region

using CinemaTicketingSystem.Application.Contracts.Schedule;
using FluentValidation;

#endregion

namespace CinemaTicketingSystem.Presentation.API.Schedule.AddMovieToHall;

public class AddMovieToHallValidator : AbstractValidator<AddMovieToHallRequest>
{
    public AddMovieToHallValidator()
    {
        RuleFor(x => x.MovieId).NotEmpty();
        RuleFor(x => x.StartTime).NotEmpty();
        // End time is optional: when omitted it is derived from the movie duration.
        RuleFor(x => x.EndTime).GreaterThan(x => x.StartTime).When(x => x.EndTime.HasValue);
        RuleFor(x => x.Price).NotNull();
        RuleFor(x => x.LastScreeningDate)
            .GreaterThanOrEqualTo(x => x.FirstScreeningDate)
            .When(x => x.FirstScreeningDate.HasValue && x.LastScreeningDate.HasValue);
    }
}