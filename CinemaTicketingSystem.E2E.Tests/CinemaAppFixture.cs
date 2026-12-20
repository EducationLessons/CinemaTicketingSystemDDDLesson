using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Aspire.Hosting;

namespace CinemaTicketingSystem.E2E.Tests;

/// <summary>
///     Starts the whole system from the AppHost (SQL Server, RabbitMQ, migrator, API, web) once for every test,
///     puts one show on the programme through the API, and opens a headless browser.
/// </summary>
public sealed class CinemaAppFixture : IAsyncLifetime
{
    private static readonly TimeSpan StartupTimeout = TimeSpan.FromMinutes(5);
    private IPlaywright? _playwright;

    public DistributedApplication App { get; private set; } = null!;
    public Uri WebUrl { get; private set; } = null!;
    public HttpClient Api { get; private set; } = null!;
    public IBrowser Browser { get; private set; } = null!;
    public SeededShow Show { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        // Throw-away SQL Server and RabbitMQ: a test run neither sees nor leaves data in the development database.
        IDistributedApplicationTestingBuilder builder =
            await DistributedApplicationTestingBuilder.CreateAsync<Projects.CinemaTicketingSystem_AppHost>(
                ["Containers:Persistent=false"]);

        App = await builder.BuildAsync();
        using CancellationTokenSource startup = new(StartupTimeout);
        await App.StartAsync(startup.Token);
        await App.ResourceNotifications.WaitForResourceHealthyAsync("api", startup.Token);
        await App.ResourceNotifications.WaitForResourceHealthyAsync("web", startup.Token);

        WebUrl = App.GetEndpoint("web", "http");
        Api = App.CreateHttpClient("api", "http");

        if (Microsoft.Playwright.Program.Main(["install", "chromium"]) != 0)
            throw new InvalidOperationException("Playwright could not install Chromium.");
        _playwright = await Playwright.CreateAsync();
        Browser = await _playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Headless = true });

        Show = await SeedShowAsync();
    }

    public async Task DisposeAsync()
    {
        if (Browser is not null) await Browser.DisposeAsync();
        _playwright?.Dispose();
        Api?.Dispose();
        if (App is not null) await App.DisposeAsync();
    }

    /// <summary>A customer account made through the API, for tests that start by signing in.</summary>
    public async Task<(string Email, string Password)> CreateAccountAsync()
    {
        string email = $"e2e-{Guid.NewGuid():N}@example.com";
        const string password = "Sinema12!";
        HttpResponseMessage response = await Api.PostAsJsonAsync("api/v1/accounts/auth/signup",
            new { email, password, firstName = "Test", lastName = "Müşteri" });
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (email, password);
    }

    /// <summary>
    ///     Catalog: a cinema with a 12-seat hall and a movie. Scheduling: the movie at 20:00 every day for two months.
    ///     The contexts learn about each other through RabbitMQ, so each step waits until the previous one arrived.
    /// </summary>
    private async Task<SeededShow> SeedShowAsync()
    {
        string suffix = Guid.NewGuid().ToString("N")[..6];
        string cinemaName = $"E2E Sinema {suffix}";
        string title = $"E2E Film {suffix}";
        DateOnly today = DateOnly.FromDateTime(DateTime.UtcNow);

        await PostAsync("api/v1/catalogs/cinemas", new
        {
            name = cinemaName,
            address = new
            {
                country = "Turkey", city = "Istanbul", district = "Kadıköy", street = "Test Sokak 1", postalCode = "34710",
                description = "E2E test sineması"
            }
        });
        Guid cinemaId = FindId(await GetJsonAsync("api/v1/catalogs/cinemas"), "name", cinemaName);

        object[] seats = [.. new[] { "A", "B" }.SelectMany(row => Enumerable.Range(1, 6)
            .Select(number => (object)new { row, number, seatType = 0 }))];
        await PostAsync($"api/v1/catalogs/cinemas/{cinemaId}/hall",
            new { name = "Salon 1", technologies = new[] { 1 }, seatList = seats });
        Guid hallId = FindId(await GetJsonAsync($"api/v1/catalogs/cinemas/{cinemaId}/hall"), "name", "Salon 1");

        await PostAsync("api/v1/catalogs/movies", new
        {
            title, originalTitle = title, description = "E2E test filmi", earliestShowingDate = today.AddDays(1),
            duration = "01:30:00", posterImageUrl = "https://example.com/poster.png", supportedTechnology = 1
        });
        Guid movieId = FindId(await GetJsonAsync("api/v1/catalogs/movies"), "title", title);

        object schedule = new
        {
            movieId, startTime = "20:00:00", endTime = (string?)null, price = new { amount = 120m, currency = "TRY" },
            firstScreeningDate = today.AddDays(2), lastScreeningDate = today.AddDays(60)
        };
        await Eventually(async () =>
            (await Api.PostAsJsonAsync($"api/v1/schedules/halls/{hallId}/movies", schedule)).StatusCode ==
            HttpStatusCode.NoContent, "the hall and the movie to reach Scheduling");

        Guid showId = Guid.Empty;
        await Eventually(async () =>
        {
            JsonNode shows = await GetJsonAsync("api/v1/ticketing/shows");
            JsonNode? show = shows.AsArray().FirstOrDefault(item => item?["movieTitle"]?.GetValue<string>() == title);
            if (show is null) return false;
            showId = show["scheduledMovieShowId"]!.GetValue<Guid>();
            return true;
        }, "the show and the movie title to reach Ticketing");

        return new SeededShow(showId, title, 120m, today.AddDays(2));
    }

    private async Task PostAsync(string path, object body)
    {
        HttpResponseMessage response = await Api.PostAsJsonAsync(path, body);
        Assert.True(response.IsSuccessStatusCode, $"POST {path}: {(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}");
    }

    private async Task<JsonNode> GetJsonAsync(string path)
    {
        return JsonNode.Parse(await Api.GetStringAsync(path))!;
    }

    /// <summary>Finds an item by one of its fields in a list, wherever the list sits in the answer.</summary>
    private static Guid FindId(JsonNode node, string field, string value)
    {
        IEnumerable<JsonNode?> items = node is JsonArray array
            ? array
            : node.AsObject().Select(pair => pair.Value).OfType<JsonArray>().SelectMany(list => list);
        return items.First(item => item?[field]?.GetValue<string>() == value)!["id"]!.GetValue<Guid>();
    }

    public static async Task Eventually(Func<Task<bool>> condition, string what, int seconds = 60)
    {
        DateTime until = DateTime.UtcNow.AddSeconds(seconds);
        while (DateTime.UtcNow < until)
        {
            if (await condition()) return;
            await Task.Delay(500);
        }

        throw new TimeoutException($"Waited {seconds}s for {what}.");
    }
}

public sealed record SeededShow(Guid Id, string Title, decimal TicketPrice, DateOnly FirstScreeningDate)
{
    /// <summary>Each test books on its own day, so tests never compete for the same seats.</summary>
    public DateOnly Day(int offset)
    {
        return FirstScreeningDate.AddDays(offset);
    }
}

[CollectionDefinition(Name)]
public sealed class CinemaAppCollection : ICollectionFixture<CinemaAppFixture>
{
    public const string Name = "Cinema app";
}
