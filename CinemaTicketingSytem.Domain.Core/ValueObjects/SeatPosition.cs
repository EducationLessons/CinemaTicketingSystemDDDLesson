#region

using Ardalis.GuardClauses;

#endregion

namespace CinemaTicketingSystem.SharedKernel.ValueObjects;

public class SeatPosition : ValueObject
{
    protected SeatPosition()
    {
    }

    public SeatPosition(string row, int number)
    {
        Row = Guard.Against.NullOrWhiteSpace(row, nameof(row), "Row cannot be empty.")
            .ToUpper();
        Number = Guard.Against.NegativeOrZero(number, nameof(number), "Seat number must be positive.");
    }

    public string Row { get; } = null!;
    public int Number { get; }

    protected override IEnumerable<object> GetEqualityComponents()
    {
        yield return Row;
        yield return Number;
    }

    /// <summary>A value object instance has one owner; an entity that keeps a seat position stores a copy.</summary>
    public SeatPosition Copy()
    {
        return new SeatPosition(Row, Number);
    }

    public override string ToString()
    {
        return $"{Row}{Number}";
    }
}