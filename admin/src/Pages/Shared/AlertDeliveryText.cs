using admin.Models;

namespace admin.Pages.Shared;

/// <summary>Words and styles shown for a mobile app account and how batch sends its alerts.</summary>
public static class AlertDeliveryText
{
	public static string ChannelsLabel(string? channels) => channels switch
	{
		AppUserEntity.ChannelsPush => "push only",
		AppUserEntity.ChannelsBoth => "email + push",
		null or "" => "—",
		_ => channels,
	};

	public static string Label(AlertDelivery delivery) => delivery switch
	{
		AlertDelivery.Push => "push only",
		AlertDelivery.EmailAndPush => "email + push",
		AlertDelivery.Email => "email only",
		AlertDelivery.None => "none",
		_ => delivery.ToString(),
	};

	public static string BadgeCss(AlertDelivery delivery) => delivery switch
	{
		AlertDelivery.Push => "text-bg-primary",
		AlertDelivery.EmailAndPush => "text-bg-success",
		AlertDelivery.None => "text-bg-warning",
		_ => "text-bg-secondary",
	};

	/// <summary>One sentence that answers "how does this person get alerts now?".</summary>
	public static string Summary(AppUser? appUser, AlertDelivery delivery, int activeDevices) => delivery switch
	{
		AlertDelivery.Push => $"Alerts go by push only, to {Devices(activeDevices)}.",
		AlertDelivery.EmailAndPush => $"Alerts go by email and by push, to {Devices(activeDevices)}.",
		AlertDelivery.None => "No alerts: account deletion requested in the app, waiting for the unsubscribe request to be processed.",
		_ when appUser is null => "Alerts go by email only: no app account.",
		_ when appUser.DeletionRequested => "Alerts go by email only until the unsubscribe request is processed: account deletion requested in the app.",
		_ => "Alerts go by email only: no active device.",
	};

	public static string DeviceCount(int active, int total) => $"{active} of {total} active";

	static string Devices(int count) => count == 1 ? "1 active device" : $"{count} active devices";
}
