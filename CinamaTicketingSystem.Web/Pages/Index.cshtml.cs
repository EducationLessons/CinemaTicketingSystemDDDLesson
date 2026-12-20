using CinemaTicketingSystem.Web.Services;

namespace CinemaTicketingSystem.Web.Pages;

public class IndexModel(CinemaApiClient api) : AppPageModel
{
    public List<ShowSummary> Shows { get; private set; } = [];
    public string? LoadError { get; private set; }

    public async Task OnGetAsync()
    {
        ApiResult<List<ShowSummary>> result = await api.GetShowsAsync();
        if (result.IsSuccess) Shows = result.Data ?? [];
        else LoadError = result.Error;
    }
}
