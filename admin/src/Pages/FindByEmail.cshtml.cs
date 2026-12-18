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

		MatchingLocations = [.. (await locations).OrderBy(location => location.country).ThenBy(location => location.city)];
		Devices = await devices;
	}
}
