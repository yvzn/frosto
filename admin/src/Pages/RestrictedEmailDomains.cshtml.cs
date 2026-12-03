using admin.Models;
using admin.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace admin.Pages;

public class RestrictedEmailDomainsModel(RestrictedEmailDomainService service) : PageModel
{
	public IList<RestrictedEmailDomain> Domains { get; private set; } = [];

	public async Task OnGetAsync() => await LoadDomainsAsync();

	public async Task<IActionResult> OnPostAddAsync(string domain, string reason, DateOnly reviewDate)
	{
		var normalizedDomain = await service.AddAsync(
			domain,
			reason,
			reviewDate,
			HttpContext.RequestAborted);
		if (normalizedDomain is null)
		{
			TempData.SetStatusMessage("Enter a valid domain, reason and review date that is not in the past.", StatusMessageKind.Danger);
		}
		else
		{
			TempData.SetStatusMessage($"{normalizedDomain} restricted.");
		}
		return RedirectToPage();
	}

	public async Task<IActionResult> OnPostUnblockAsync(string domain, bool reviewed)
	{
		var normalizedDomain = await service.UnblockAsync(
			domain,
			reviewed,
			HttpContext.RequestAborted);
		if (normalizedDomain is null)
		{
			TempData.SetStatusMessage("Review is required before unblocking a domain.", StatusMessageKind.Danger);
		}
		else
		{
			TempData.SetStatusMessage($"{normalizedDomain} unblocked.");
		}
		return RedirectToPage();
	}

	private async Task LoadDomainsAsync() =>
		Domains = [.. (await service.GetAsync(HttpContext.RequestAborted))
			.OrderBy(item => item.Domain, StringComparer.Ordinal)];
}
