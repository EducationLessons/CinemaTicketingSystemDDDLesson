using CinemaTicketingSystem.Web.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.Http.Resilience;

var builder = WebApplication.CreateBuilder(args);

// Service discovery, resilience, health checks and OpenTelemetry, shared with the API.
builder.AddServiceDefaults();

// A payment or a booking must not be sent twice because a retry hid the first answer.
builder.Services.ConfigureAll<HttpStandardResilienceOptions>(options => options.Retry.DisableForUnsafeHttpMethods());

builder.Services.Configure<RouteOptions>(options => options.LowercaseUrls = true);
builder.Services.AddRazorPages(options =>
{
    options.Conventions.AuthorizeFolder("/My");
    options.Conventions.AuthorizePage("/Checkout");
});

// The web app keeps its own cookie; inside it is the API's access token, sent with every API call.
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/account/login";
        options.LogoutPath = "/account/logout";
        options.Cookie.Name = "cinema.auth";
        options.SlidingExpiration = false;
    });
builder.Services.AddAuthorization();

builder.Services.AddHttpContextAccessor();
builder.Services.AddTransient<ApiTokenHandler>();
// "api" is the name of the API resource in the AppHost; service discovery turns it into an address.
builder.Services.AddHttpClient<CinemaApiClient>(client =>
    {
        client.BaseAddress = new Uri(builder.Configuration["CinemaApi:BaseAddress"] ?? "https+http://api");
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("tr");
    })
    .AddHttpMessageHandler<ApiTokenHandler>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseRequestLocalization("tr-TR");
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();
app.MapRazorPages().WithStaticAssets();
app.MapDefaultEndpoints();

app.Run();
