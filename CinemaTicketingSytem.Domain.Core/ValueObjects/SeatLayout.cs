using System.Globalization;
namespace CinemaTicketingSystem.SharedKernel.ValueObjects;

/// <summary>
///     The set of seats of a hall, as it is copied from Catalog to the contexts that only need to know which seats
///     exist. Immutable; stored and published as seat codes ("A:1").
/// </summary>
public sealed class SeatLayout : ValueObject
{
    private const char CodeSeparator = ':';
    private const char ListSeparator = ',';

    public static readonly SeatLayout Empty = new([]);

    private readonly HashSet<string> _codes;

    private SeatLayout(IEnumerable<string> codes)
    {
        _codes = new HashSet<string>(codes, StringComparer.Ordinal);
    }

    public int Count => _codes.Count;

    /// <summary>False for snapshots taken before seats were copied; such a layout cannot answer <see cref="Contains" />.</summary>
    public bool IsKnown => _codes.Count > 0;

    public IReadOnlyCollection<string> Codes => _codes.Order(StringComparer.Ordinal).ToArray();

    /// <summary>The seats of the layout, row by row.</summary>
    public IReadOnlyList<SeatPosition> Seats =>
    [
        .. _codes.Select(code => code.Split(CodeSeparator))
            .Select(parts => new SeatPosition(parts[0], int.Parse(parts[1], CultureInfo.InvariantCulture)))
            .OrderBy(seat => seat.Row, StringComparer.Ordinal).ThenBy(seat => seat.Number)
    ];

    public static SeatLayout From(IEnumerable<SeatPosition> seats)
    {
        return new SeatLayout(seats.Select(CodeOf));
    }

    public static SeatLayout FromCodes(IEnumerable<string>? codes)
    {
        return codes is null ? Empty : new SeatLayout(codes.Where(code => !string.IsNullOrWhiteSpace(code)));
    }

    public static SeatLayout Parse(string? value)
    {
        return string.IsNullOrWhiteSpace(value)
            ? Empty
            : new SeatLayout(value.Split(ListSeparator, StringSplitOptions.RemoveEmptyEntries));
    }

    public bool Contains(SeatPosition seat)
    {
        return _codes.Contains(CodeOf(seat));
    }

    public override string ToString()
    {
        return string.Join(ListSeparator, Codes);
    }

    private static string CodeOf(SeatPosition seat)
    {
        return $"{seat.Row}{CodeSeparator}{seat.Number}";
    }

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        return Codes;
    }
}
