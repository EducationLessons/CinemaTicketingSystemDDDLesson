#region

using Ardalis.GuardClauses;
using CinemaTicketingSystem.Domain.BoundedContexts.Catalog.IntegrationEvents;
using CinemaTicketingSystem.SharedKernel.AggregateRoot;
using CinemaTicketingSystem.SharedKernel.Exceptions;
using CinemaTicketingSystem.SharedKernel.ValueObjects;

#endregion

namespace CinemaTicketingSystem.Domain.BoundedContexts.Catalog;

public class Cinema : AggregateRoot<Guid>
{
    private readonly List<CinemaHall> cinemaHalls = [];


    protected Cinema()
    {
    }


    // Constructor
    public Cinema(string name, Address address)
    {
        Id = Guid.CreateVersion7();
        Name = Guard.Against.NullOrWhiteSpace(name, nameof(name));
        Address = Guard.Against.Null(address, nameof(address));
    }

    public string Name { get; private set; } = null!;
    public Address Address { get; private set; } = null!;
    public IReadOnlyCollection<CinemaHall> Halls => cinemaHalls.AsReadOnly();

    // Business behavior methods
    public void UpdateName(string newName)
    {
        Name = Guard.Against.NullOrWhiteSpace(newName, nameof(newName));
    }

    public void UpdateAddress(Address newAddress)
    {
        Address = Guard.Against.Null(newAddress, nameof(newAddress));
    }

    public void AddHall(CinemaHall hall)
    {
        Guard.Against.Null(hall, nameof(hall));

        if (HasHallNamed(hall.Name)) throw new CinemaHallAlreadyExistsException(hall.Name);


        cinemaHalls.Add(hall);

        // Scheduling keeps a snapshot of every hall.
        AddIntegrationEvent(new CinemaHallCreatedIntegrationEvent(hall.Id, (int)hall.SupportedTechnologies,
            hall.Capacity, SeatLayout.From(hall.Seats.Select(seat => seat.SeatPosition)).Codes.ToArray()));
    }

    /// <summary>Hall names are unique within a cinema, whatever their letter case.</summary>
    public bool HasHallNamed(string hallName)
    {
        return cinemaHalls.Any(hall => hall.Name.Equals(hallName, StringComparison.OrdinalIgnoreCase));
    }

    public void RemoveHall(Guid hallId)
    {
        CinemaHall? hall = cinemaHalls.FirstOrDefault(h => h.Id == hallId);

        if (hall is null)
            throw new CinemaHallNotFoundException(hallId);

        cinemaHalls.Remove(hall);
    }

    public CinemaHall? GetHall(Guid hallId)
    {
        return cinemaHalls.FirstOrDefault(h => h.Id == hallId);
    }

    public int GetTotalCapacity()
    {
        return cinemaHalls.Sum(h => h.Capacity);
    }

    public IEnumerable<CinemaHall> GetAvailableHalls()
    {
        return cinemaHalls.Where(h => h.IsOperational);
    }
}