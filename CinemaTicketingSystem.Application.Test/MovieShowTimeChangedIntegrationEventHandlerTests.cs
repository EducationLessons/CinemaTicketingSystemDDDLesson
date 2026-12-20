using CinemaTicketingSystem.Application.Ticketing.EventHandlers;
using CinemaTicketingSystem.Domain.BoundedContexts.Scheduling.IntegrationEvents;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Shows;
using CinemaTicketingSystem.Domain.Repositories;
using CinemaTicketingSystem.SharedKernel.ValueObjects;
using Moq;

namespace CinemaTicketingSystem.Application.Test;

public class MovieShowTimeChangedIntegrationEventHandlerTests
{
    private static readonly MovieShowTimeChangedIntegrationEvent Message =
        new(Guid.NewGuid(), new TimeOnly(14, 0), new TimeOnly(16, 0));

    private readonly Mock<IGenericRepository<ScheduledMovieShow>> _repository = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();

    private MovieShowTimeChangedIntegrationEventHandler Handler => new(_repository.Object, _unitOfWork.Object);

    [Fact]
    public async Task HandleAsync_MovesTicketingsCopyOfTheShowToTheNewTime()
    {
        ScheduledMovieShow show = new(Message.ScheduleId, Guid.NewGuid(), Guid.NewGuid(), new TimeOnly(10, 0),
            new TimeOnly(12, 0), new Price(10m, "TRY"), SeatLayout.FromCodes(["A:1"]), new DateOnly(2030, 1, 1),
            new DateOnly(2030, 1, 31));
        _repository
            .Setup(repository => repository.GetByIdAsync((object)Message.ScheduleId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(show);

        await Handler.HandleAsync(Message);

        Assert.Equal(new TimeOnly(14, 0), show.StartTime);
        Assert.Equal(new TimeOnly(16, 0), show.EndTime);
        _unitOfWork.Verify(unitOfWork => unitOfWork.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task HandleAsync_WhenTheShowHasNotArrivedYet_FailsSoTheMessageIsDeliveredAgain()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => Handler.HandleAsync(Message));

        _unitOfWork.Verify(unitOfWork => unitOfWork.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }
}
