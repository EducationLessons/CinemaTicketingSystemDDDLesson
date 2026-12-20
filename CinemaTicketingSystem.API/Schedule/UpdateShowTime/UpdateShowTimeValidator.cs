#region

using CinemaTicketingSystem.Application.Contracts.Schedule;
using FluentValidation;

#endregion

namespace CinemaTicketingSystem.Presentation.API.Schedule.UpdateShowTime;

public class UpdateShowTimeValidator : AbstractValidator<UpdateShowTimeRequest>
{
    public UpdateShowTimeValidator()
    {
        // End time is optional: when omitted it is derived from the movie duration.
        RuleFor(x => x.EndTime).GreaterThan(x => x.StartTime).When(x => x.EndTime.HasValue);
    }
}
