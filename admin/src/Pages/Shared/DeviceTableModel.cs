using admin.Models;

namespace admin.Pages.Shared;

public record DeviceTableModel(IList<Device> Devices, bool ShowEmail)
{
	public static string Label(DeviceStatus status) => status switch
	{
		DeviceStatus.Active => "active",
		DeviceStatus.Stale => "stale",
		DeviceStatus.NoPush => "no push",
		_ => status.ToString(),
	};
}
