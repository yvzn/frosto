using admin.Models;
using admin.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace admin.Pages;

public class RestrictedEmailDomainsModel(RestrictedEmailDomainService service) : PageModel
{
	public IList<RestrictedEmailDomain> Domains { get; private set; } = [];
	public string? Message { get; private set; }

	public async Task OnGetAsync(string? message)
	{
		Domains = [.. (await service.GetAsync(HttpContext.RequestAborted))
			.OrderBy(domain => domain.Domain, StringComparer.Ordinal)];
		Message = message;
	}

	public async Task<IActionResult> OnPostAddAsync(string domain, string reason, DateOnly reviewDate)
	{
		var added = await service.AddAsync(domain, reason, reviewDate, HttpContext.RequestAborted);
		return RedirectToPage(new { message = added
			? $"{domain.Trim()} restricted."
			: "Enter a valid domain, reason and review date." });
	}

	public async Task<IActionResult> OnPostUnblockAsync(string domain, bool reviewed)
	{
		var unblocked = await service.UnblockAsync(domain, reviewed, HttpContext.RequestAborted);
		return RedirectToPage(new { message = unblocked
			? $"{domain} unblocked."
			: "Review is required before unblocking a domain." });
	}
}
