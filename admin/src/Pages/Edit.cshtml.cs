using admin.Models;
using admin.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace admin.Pages;

public class EditModel(
	LocationService locationService,
	GeographicalDataService geographicalDataService,
	ActivationNotifier activationNotifier,
	IConfiguration configuration,
	ILogger<EditModel> logger) : PageModel
{
	private readonly LocationService _locationService = locationService;

	private readonly ILogger<EditModel> _logger = logger;

	[BindProperty]
	public Location ValidLocation { get; set; } = new();

	public SelectList ChannelOptions { get; set; } = new(ChannelService.GetChannelList());

	public ICollection<string> CountryList { get; set; } = Array.Empty<string>();

	public ICollection<string> TimezoneList { get; set; } = Array.Empty<string>();

	public string WeatherForecastUrl => GetWeatherForecastUrl();

	public string AzureMapsSubscriptionKey => _azureMapsSubscriptionKey;

	public bool CanMoveUsers { get; private set; }

	private readonly string _azureMapsSubscriptionKey = configuration.GetConnectionString("AzureMaps") ?? string.Empty;

	public async Task OnGetAsync(string id)
	{
		ValidLocation = await _locationService.GetValidLocationAsync(id, HttpContext.RequestAborted) ?? new();
		CanMoveUsers = !string.IsNullOrWhiteSpace(ValidLocation.Id)
			&& LocationService.ParseUsers(ValidLocation.users).Count >= 2;
		CountryList = await geographicalDataService.GetCountryListAsync(HttpContext.RequestAborted);
		TimezoneList = await geographicalDataService.GetCommonTimezonesAsync(HttpContext.RequestAborted);
	}

	public async Task<IActionResult> OnPostAsync()
	{
		if (!ModelState.IsValid)
		{
			return Page();
		}

		_logger.LogInformation("Saving valid location {LocationId}", ValidLocation?.Id);
		var (savedId, addedUsers) = await _locationService.UpdateValidLocationAsync(ValidLocation, HttpContext.RequestAborted);

		// Signup merged into this location: only the added users have just been activated
		var activation = await activationNotifier.NotifyAsync(addedUsers, ValidLocation!, DateTimeOffset.UtcNow, HttpContext.RequestAborted);
		var activationText = activation.IsEmpty ? "" : $" {activation}";

		// A new country changes the location id, which leaves the location without a batch
		if (!string.Equals(savedId, ValidLocation?.Id, StringComparison.OrdinalIgnoreCase))
		{
			TempData.SetStatusMessage(
				$"Updated {ValidLocation?.city} ({ValidLocation?.RowKey}).{activationText} Next step: assign the location to a batch, since its country changed.",
				"Configure batches",
				Url.Page("./Batch"));
		}
		else
		{
			TempData.SetStatusMessage($"Updated {ValidLocation?.city} ({ValidLocation?.RowKey}).{activationText}");
		}
		return RedirectToPage("./Edit", new { id = savedId });
	}

	private string GetWeatherForecastUrl()
	{
		if (string.IsNullOrWhiteSpace(ValidLocation.PartitionKey) || string.IsNullOrWhiteSpace(ValidLocation.RowKey))
		{
			return string.Empty;
		}

		var siteBaseUrl = "en".Equals(ValidLocation.lang, StringComparison.OrdinalIgnoreCase)
			? configuration["SiteEnUrl"]
			: configuration["SiteFrUrl"];
		var baseUrl = siteBaseUrl ?? string.Empty;
		if (!baseUrl.EndsWith('/'))
		{
			baseUrl += "/";
		}

		return $"{baseUrl}app/weather-forecast/{Uri.EscapeDataString(ValidLocation.PartitionKey)}/{Uri.EscapeDataString(ValidLocation.RowKey)}";
	}
}
