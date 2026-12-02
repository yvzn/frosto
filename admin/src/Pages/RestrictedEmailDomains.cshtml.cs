using admin.Models;
using admin.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace admin.Pages;

public class RestrictedEmailDomainsModel(RestrictedEmailDomainService service) : PageModel
{
	public IList<RestrictedEmailDomain> Domains { get; private set; } = [];
	public string? Message { get; private set; }

	public async Task OnGetAsync() => await LoadDomainsAsync();

	public async Task<IActionResult> OnPostAddAsync(string domain, string reason, DateOnly reviewDate)
	{
		var normalizedDomain = await service.AddAsync(
			domain,
			reason,
			reviewDate,
			HttpContext.RequestAborted);
		Message = normalizedDomain is null
			? "Enter a valid domain, reason and review date that is not in the past."
			: $"{normalizedDomain} restricted.";
		await LoadDomainsAsync();
		return Page();
	}

	public async Task<IActionResult> OnPostUnblockAsync(string domain, bool reviewed)
	{
		var normalizedDomain = await service.UnblockAsync(
			domain,
			reviewed,
			HttpContext.RequestAborted);
		Message = normalizedDomain is null
			? "Review is required before unblocking a domain."
			: $"{normalizedDomain} unblocked.";
		await LoadDomainsAsync();
		return Page();
	}

	private async Task LoadDomainsAsync() =>
		Domains = [.. (await service.GetAsync(HttpContext.RequestAborted))
			.OrderBy(item => item.Domain, StringComparer.Ordinal)];
}
