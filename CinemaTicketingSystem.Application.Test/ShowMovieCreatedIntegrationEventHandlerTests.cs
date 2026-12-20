using CinemaTicketingSystem.Application.Ticketing.EventHandlers;
using CinemaTicketingSystem.Domain.BoundedContexts.Catalog.IntegrationEvents;
using CinemaTicketingSystem.Domain.BoundedContexts.Ticketing.Shows;
using CinemaTicketingSystem.Domain.Repositories;
using Moq;

namespace CinemaTicketingSystem.Application.Test;

public class ShowMovieCreatedIntegrationEventHandlerTests
{
    private static readonly MovieCreatedIntegrationEvent Message = new(Guid.NewGuid(), "Inception", 148, 1, null);
    private readonly Mock<IGenericRepository<ShowMovie>> _repository = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();

    private ShowMovieCreatedIntegrationEventHandler Handler => new(_repository.Object, _unitOfWork.Object);

    [Fact]
    public async Task HandleAsync_KeepsTicketingsOwnCopyOfTheMovie()
    {
        await Handler.HandleAsync(Message);

        _repository.Verify(repository => repository.AddAsync(
            It.Is<ShowMovie>(movie => movie.Id == Message.MovieId && movie.Title == "Inception"),
            It.IsAny<CancellationToken>()), Times.Once);
        _unitOfWork.Verify(unitOfWork => unitOfWork.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task HandleAsync_IgnoresARedeliveredMessage()
    {
        _repository.Setup(repository => repository.GetByIdAsync((object)Message.MovieId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ShowMovie(Message.MovieId, Message.Title));

        await Handler.HandleAsync(Message);

        _repository.Verify(repository => repository.AddAsync(It.IsAny<ShowMovie>(), It.IsAny<CancellationToken>()),
            Times.Never);
        _unitOfWork.Verify(unitOfWork => unitOfWork.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }
}
