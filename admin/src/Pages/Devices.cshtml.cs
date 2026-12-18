using admin.Models;
using admin.Services;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace admin.Pages;

public class DevicesModel(DeviceService deviceService) : PageModel
{
	public IList<Device> Devices { get; private set; } = [];

	public DeviceSummary Summary { get; private set; } = DeviceService.Summarize([]);

	public async Task OnGetAsync()
	{
		Devices = await deviceService.GetAllAsync(DateTimeOffset.UtcNow, HttpContext.RequestAborted);
		Summary = DeviceService.Summarize(Devices);
	}
}
