using admin.Models;
using admin.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace admin.Pages;

public class CheckSubscriptionModel(
	CheckSubscriptionService checkSubscriptionService,
	LocationService locationService,
	SmtpMailSender mailSender,
	MailTemplates mailTemplates,
	IConfiguration configuration,
	ILogger<CheckSubscriptionModel> logger) : PageModel
{
	[BindProperty]
	public CheckSubscription? SelectedRequest { get; set; }

	public string SelectedRequestLang => string.IsNullOrEmpty(SelectedRequest?.lang) ? "fr" : SelectedRequest.lang;

	public string SelectedRequestSource => SelectedRequest?.source ?? string.Empty;

	public string ContactEmail =>
		"en".Equals(SelectedRequestLang, StringComparison.OrdinalIgnoreCase)
			? System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(ContactDataService.FromEnglish))
			: System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(ContactDataService.FromFrench));

	public string? AppLinkBase =>
		"en".Equals(SelectedRequestLang, StringComparison.OrdinalIgnoreCase)
			? configuration["SiteEnUrl"]
			: configuration["SiteFrUrl"];

	private (string subject, string htmlBody, string textBody)? _emailTemplate;

	private (string subject, string htmlBody, string textBody) GetEmailTemplate() =>
		_emailTemplate ??= mailTemplates.For(SelectedRequestLang).SubscriptionConfirmation(
			ActiveLocations,
			ContactEmail,
			addLinkToApp: "app".Equals(SelectedRequestSource, StringComparison.OrdinalIgnoreCase),
			includeBodyTag: false);

	public string EmailSubject => ShowResults && HasActiveLocations
		? GetEmailTemplate().subject
		: string.Empty;

	public string EmailHtmlBodyContent => ShowResults && HasActiveLocations
		? GetEmailTemplate().htmlBody
		: string.Empty;

	public IList<CheckSubscription> CheckSubscriptionRequests { get; private set; } = [];

	public IList<Location> FoundLocations { get; private set; } = [];

	public IList<Location> ActiveLocations => FoundLocations.Where(location => !location.disabled).ToList();

	public bool HasActiveLocations => FoundLocations.Any(location => !location.disabled);

	public string? SearchError { get; private set; }

	public bool ShowResults { get; private set; }

	public bool MailSent { get; private set; }
	public string? MailError { get; private set; }

	public async Task OnGetAsync()
	{
		await LoadCheckSubscriptionRequestsAsync(HttpContext.RequestAborted);
	}

	public async Task<IActionResult> OnPostSearchAsync()
	{
		if (SelectedRequest == null || string.IsNullOrWhiteSpace(SelectedRequest.Id))
		{
			return Page();
		}

		// Load the selected request from the list
		await LoadCheckSubscriptionRequestsAsync(HttpContext.RequestAborted);
		var selected = CheckSubscriptionRequests.FirstOrDefault(r => r.Id == SelectedRequest.Id);
		if (selected == null)
		{
			return Page();
		}

		SelectedRequest = selected;

		// Search for locations with this email
		try
		{
			if (string.IsNullOrWhiteSpace(SelectedRequest.email))
			{
				SearchError = "No email address found in the request.";
				ShowResults = true;
				return Page();
			}

			FoundLocations = await locationService.FindValidLocationsByUserAsync(SelectedRequest.email, HttpContext.RequestAborted);

			if (FoundLocations.Count == 0)
			{
				SearchError = $"No active locations found for {SelectedRequest.email}. User is not subscribed to any service.";
			}

			ShowResults = true;
			logger.LogInformation("Searched locations for check subscription request {RequestId}, found {Count} locations", SelectedRequest.Id, FoundLocations.Count);
		}
		catch (Exception ex)
		{
			SearchError = $"An error occurred while searching: {ex.Message}";
			logger.LogError(ex, "Error searching locations for check subscription request {RequestId}", SelectedRequest.Id);
			ShowResults = true;
		}

		return Page();
	}

	public async Task<IActionResult> OnPostSendMailAsync()
	{
		if (SelectedRequest == null || string.IsNullOrWhiteSpace(SelectedRequest.Id))
		{
			return Page();
		}

		await LoadCheckSubscriptionRequestsAsync(HttpContext.RequestAborted);
		var selected = CheckSubscriptionRequests.FirstOrDefault(r => r.Id == SelectedRequest.Id);
		if (selected != null)
		{
			SelectedRequest = selected;
		}

		if (string.IsNullOrWhiteSpace(SelectedRequest.email))
		{
			MailError = "No email address found in the request.";
			ShowResults = true;
			return Page();
		}

		FoundLocations = await locationService.FindValidLocationsByUserAsync(SelectedRequest.email, HttpContext.RequestAborted);
		ShowResults = true;

		if (!HasActiveLocations)
		{
			if (FoundLocations.Count == 0)
			{
				SearchError = $"No active locations found for {SelectedRequest.email}. User is not subscribed to any service.";
			}
			return Page();
		}

		var (subject, htmlBody, textBody) = mailTemplates.For(SelectedRequestLang).SubscriptionConfirmation(
			ActiveLocations,
			ContactEmail,
			addLinkToApp: "app".Equals(SelectedRequestSource, StringComparison.OrdinalIgnoreCase));

		logger.LogInformation("Sending confirmation mail for check subscription request {RequestId}", SelectedRequest.Id);
		var (success, error) = await mailSender.SendMailAsync(SelectedRequest.email, subject, textBody, htmlBody, HttpContext.RequestAborted);

		if (success)
		{
			MailSent = true;
		}
		else
		{
			MailError = error ?? "Failed to send mail.";
			logger.LogWarning("Failed to send confirmation mail for check subscription request {RequestId}: {Error}", SelectedRequest.Id, EmailAddress.Redact(error));
		}

		return Page();
	}

	public async Task<IActionResult> OnPostCompleteAsync()
	{
		if (SelectedRequest == null || string.IsNullOrWhiteSpace(SelectedRequest.Id))
		{
			return Page();
		}

		logger.LogInformation("Marking check subscription request as completed {RequestId}", SelectedRequest.Id);
		await checkSubscriptionService.DeleteCheckSubscriptionAsync(SelectedRequest.Id, HttpContext.RequestAborted);

		TempData.SetStatusMessage($"Request completed and deleted for {SelectedRequest.email}.");
		return RedirectToPage("./CheckSubscription");
	}

	private async Task LoadCheckSubscriptionRequestsAsync(CancellationToken cancellationToken)
	{
		CheckSubscriptionRequests = await checkSubscriptionService.GetCheckSubscriptionRequestsAsync(cancellationToken);
	}
}
