using System.ComponentModel.DataAnnotations;
using admin.Models;
using admin.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace admin.Pages;

public class FindByEmailModel(LocationService locationService, DeviceService deviceService) : PageModel
{
	[BindProperty(SupportsGet = true)]
	[EmailAddress]
	public string Email { get; set; } = string.Empty;

	public bool EmailSubmitted { get; private set; }

	public IList<Location> MatchingLocations { get; private set; } = [];

	public IList<Device> Devices { get; private set; } = [];

	/// <summary>Null for website users, who never signed in to the app.</summary>
	public AppUser? AppUser { get; private set; }

	/// <summary>How batch sends this user's alerts now: same rule as batch.</summary>
	public AlertDelivery Delivery => AppUserEntity.GetDelivery(AppUser?.Channels, ActiveDevices > 0, AppUser?.DeletionRequested == true);

	public int ActiveDevices => Devices.Count(device => device.Status == DeviceStatus.Active);

	/// <summary>An app account row, or devices left without one: both are worth opening.</summary>
	public bool HasAppAccount => AppUser is not null || Devices.Count > 0;

	public async Task OnGetAsync()
	{
		var normalizedEmail = Email.Trim();
		EmailSubmitted = !string.IsNullOrWhiteSpace(normalizedEmail);
		if (!EmailSubmitted)
		{
			MatchingLocations = [];
			return;
		}

		Email = normalizedEmail;
		var cancellationToken = HttpContext.RequestAborted;
		var locations = locationService.FindValidLocationsByUserAsync(Email, cancellationToken);
		var devices = deviceService.GetByEmailAsync(Email, DateTimeOffset.UtcNow, cancellationToken);
		var appUser = deviceService.GetAppUserAsync(Email, cancellationToken);

		MatchingLocations = [.. (await locations).OrderBy(location => location.country).ThenBy(location => location.city)];
		Devices = await devices;
		AppUser = await appUser;
	}
}
