using System.Linq;
using admin.Models;
using admin.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Configuration;
using Microsoft.AspNetCore.Mvc.Rendering;
using Azure;

namespace admin.Pages;

public class SignUpModel(
	LocationService locationService,
	GeocodingService geocodingService,
	GeographicalDataService geographicalDataService,
	SignUpService signUpService,
	SignUpDiscardService discardService,
	ActivationNotifier activationNotifier,
	IConfiguration configuration,
	ILogger<SignUpModel> logger) : PageModel
{
	public static IReadOnlyDictionary<string, string> GeocodingCountryTranslations { get; } =
		new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
		{
			["united states"] = "United states of america",
			["belgium"] = "Belgique",
			["germany"] = "Deutschland"
		};

	[BindProperty]
	public Location ValidLocation { get; set; } = new();

	[BindProperty]
	public bool ConfirmDuplicate { get; set; }

	[BindProperty]
	public bool CleanUpLocationAndUsers { get; set; }

	public string? ValidLocationExists { get; set; }

	public bool ValidLocationDisabled { get; private set; }

	public bool ScrollToConfirmDuplicate { get; set; }

	public SelectList ChannelOptions { get; set; } = new(ChannelService.GetChannelList());

	public ICollection<string> CountryList { get; set; } = [];

	public ICollection<string> TimezoneList { get; set; } = [];

	public ICollection<Geocoding> GeocodingResults { get; private set; } = [];

	public IReadOnlyList<string> ReviewNotes { get; private set; } = [];

	public string? ReviewComment { get; private set; }

	public string AzureMapsSubscriptionKey => _azureMapsSubscriptionKey;

	private readonly string _azureMapsSubscriptionKey = configuration.GetConnectionString("AzureMaps") ?? string.Empty;

	public async Task OnGetAsync(string id)
	{
		ValidLocation = await locationService.GetLocationAsync(id, HttpContext.RequestAborted) ?? new();
		if (string.IsNullOrWhiteSpace(ValidLocation.channel))
		{
			ValidLocation.channel = ChannelService.DefaultChannel;
		}

		await PopulateReferenceDataAsync(HttpContext.RequestAborted);
	}

	private static string Capitalize(string s)
	{
		var trimmed = s.Trim();

		if (string.IsNullOrWhiteSpace(trimmed))
		{
			return trimmed;
		}

		if (trimmed.Length == 1)
		{
			return trimmed.ToUpper();
		}

		return char.ToUpper(trimmed[0]) + trimmed[1..].ToLower();
	}

	public async Task<IActionResult> OnPostAsync()
	{
		if (!ModelState.IsValid)
		{
			await PopulateReferenceDataAsync(HttpContext.RequestAborted);
			return Page();
		}

		var existingLocation = await FindDuplicateLocationAsync(HttpContext.RequestAborted);
		if (existingLocation is not null)
		{
			if (LocationDuplicateValidator.RequiresDuplicateConfirmation(ValidLocation, existingLocation.Id, ConfirmDuplicate))
			{
				ModelState.AddModelError(nameof(ValidLocation),
					LocationDuplicateValidator.GetDuplicateMessage(ValidLocation, existingLocation.Id, existingLocation.disabled));
				ValidLocationExists = existingLocation.Id;
				ScrollToConfirmDuplicate = true;
				await PopulateReferenceDataAsync(HttpContext.RequestAborted);
				return Page();
			}

			logger.LogInformation(
				"Confirmed duplicate sign-up for {City}, {Country} before creating valid location",
				ValidLocation.city,
				ValidLocation.country);
		}

		logger.LogInformation("Saving location {LocationId}", ValidLocation?.Id);
		var savedId = await locationService.CreateValidLocationAsync(ValidLocation, HttpContext.RequestAborted);
		await signUpService.DeleteSignUpAsync(ValidLocation?.Id, HttpContext.RequestAborted);

		var activation = await activationNotifier.NotifyAsync(
			LocationService.ParseUsers(ValidLocation?.users), ValidLocation!, DateTimeOffset.UtcNow, HttpContext.RequestAborted);

		TempData.SetStatusMessage(
			$"Validated {ValidLocation?.city} ({ValidLocation?.RowKey})." + (activation.IsEmpty ? "" : $" {activation}"),
			"Edit location",
			Url.Page("./Edit", new { id = savedId }));
		return RedirectToPage("./Index");
	}

	public async Task<IActionResult> OnPostDiscardAsync()
	{
		logger.LogInformation("Discarding sign-up {LocationId}", ValidLocation?.Id);
		var result = await discardService.DiscardAsync(ValidLocation?.Id ?? string.Empty, CleanUpLocationAndUsers, HttpContext.RequestAborted);
		var message = $"Discarded sign-up {ValidLocation?.city} ({ValidLocation?.RowKey}).";
		if (CleanUpLocationAndUsers)
		{
			message += result.CleanUpActions.Count == 0
				? " No location or user records to clean up."
				: " Clean-up: " + string.Join("; ", result.CleanUpActions) + ".";
		}
		TempData.SetStatusMessage(message);
		return RedirectToPage("./Index");
	}

	private async Task<Location?> FindDuplicateLocationAsync(CancellationToken cancellationToken)
	{
		if (string.IsNullOrWhiteSpace(ValidLocation?.city) || string.IsNullOrWhiteSpace(ValidLocation.country))
		{
			return null;
		}

		return await locationService.FindValidLocationAsync(
			Capitalize(ValidLocation.city),
			Capitalize(ValidLocation.country),
			cancellationToken);
	}

	private async Task PopulateReferenceDataAsync(CancellationToken cancellationToken)
	{
		ValidLocationExists = null;
		ValidLocationDisabled = false;

		if (!string.IsNullOrWhiteSpace(ValidLocation?.city) && !string.IsNullOrWhiteSpace(ValidLocation.country))
		{
			var existingLocation = await FindDuplicateLocationAsync(cancellationToken);
			ValidLocationExists = existingLocation?.Id;
			ValidLocationDisabled = existingLocation?.disabled == true;
		}

		CountryList = await geographicalDataService.GetCountryListAsync(cancellationToken);
		TimezoneList = await geographicalDataService.GetCommonTimezonesAsync(cancellationToken);
		GeocodingResults = GetGeocodingResults(ValidLocation);
		await PopulateReviewNotesAsync(cancellationToken);
	}

	private async Task PopulateReviewNotesAsync(CancellationToken cancellationToken)
	{
		ReviewNotes = [];
		ReviewComment = null;

		if (string.IsNullOrWhiteSpace(ValidLocation?.Id))
		{
			return;
		}

		try
		{
			var signUp = await signUpService.GetSignUpAsync(ValidLocation.Id, cancellationToken);
			if (signUp is not null)
			{
				ReviewNotes = InputReview.GetNotes(signUp.comment, signUp.duration, signUp.country, CountryList);
				ReviewComment = signUp.comment;
			}
		}
		catch (RequestFailedException ex)
		{
			logger.LogWarning(ex, "Could not load sign-up {LocationId}", ValidLocation.Id);
		}
	}

	private Geocoding[] GetGeocodingResults(Location? location)
	{
		if (location is null)
		{
			return [];
		}

		if (string.IsNullOrWhiteSpace(location.city) || string.IsNullOrWhiteSpace(location.country))
		{
			return [];
		}

		try
		{
			return [.. geocodingService.GetGeocoding(location).DistinctBy(g => (g.Latitude, g.Longitude)) ];
		}
		catch (RequestFailedException ex)
		{
			logger.LogWarning(ex, "Geocoding lookup failed for {City}, {Country}", location.city, location.country);
		}
		catch (Exception ex)
		{
			logger.LogError(ex, "Unexpected error while retrieving geocoding for {City}, {Country}", location.city, location.country);
		}

		return [];
	}
}
