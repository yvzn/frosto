using System.ComponentModel.DataAnnotations;
using admin.Models;
using admin.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace admin.Pages;

/// <summary>Read-only details of the mobile app account of one email: channel, delivery and devices.</summary>
public class AppAccountModel(DeviceService deviceService) : PageModel
{
	[BindProperty(SupportsGet = true)]
	[EmailAddress]
	public string Email { get; set; } = string.Empty;

	/// <summary>Null for website users, who never signed in to the app.</summary>
	public AppUser? AppUser { get; private set; }

	public IList<Device> Devices { get; private set; } = [];

	public int ActiveDevices => Devices.Count(device => device.Status == DeviceStatus.Active);

	/// <summary>How batch sends this user's alerts now: same rule as batch.</summary>
	public AlertDelivery Delivery => AppUserEntity.GetDelivery(AppUser?.Channels, ActiveDevices > 0, AppUser?.DeletionRequested == true);

	public bool IsPushOnly => AppUser?.Channels == AppUserEntity.ChannelsPush;

	public bool Found => AppUser is not null || Devices.Count > 0;

	public async Task OnGetAsync()
	{
		Email = Email.Trim();
		if (string.IsNullOrEmpty(Email) || !ModelState.IsValid)
		{
			return;
		}

		var cancellationToken = HttpContext.RequestAborted;
		var devices = deviceService.GetByEmailAsync(Email, DateTimeOffset.UtcNow, cancellationToken);
		var appUser = deviceService.GetAppUserAsync(Email, cancellationToken);

		Devices = await devices;
		AppUser = await appUser;
	}
}
