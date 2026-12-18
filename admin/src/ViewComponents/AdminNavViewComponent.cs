using admin.Services;
using Microsoft.AspNetCore.Mvc;

namespace admin.ViewComponents;

public class AdminNavViewComponent(
	SignUpService signUpService,
	CheckSubscriptionService checkSubscriptionService,
	UnsubscribeRequestService unsubscribeRequestService,
	FeedbackService feedbackService,
	ILogger<AdminNavViewComponent> logger) : ViewComponent
{
	// Pages reached from a top-level item, so the item stays highlighted on its detail pages
	private static readonly Dictionary<string, string> SectionByPage = new(StringComparer.OrdinalIgnoreCase)
	{
		["/Index"] = "/Index",
		["/SignUp"] = "/Index",
		["/ProcessMultiple"] = "/Index",
		["/CheckSubscription"] = "/CheckSubscription",
		["/UnsubscribeRequest"] = "/UnsubscribeRequest",
		["/Feedback"] = "/Feedback",
		["/Edit"] = "/Cities",
		["/MoveUsers"] = "/Cities",
		["/BatchResult"] = "/Batch",
	};

	public async Task<IViewComponentResult> InvokeAsync()
	{
		var cancellationToken = HttpContext.RequestAborted;

		var signUps = CountAsync("sign-ups", async () => (await signUpService.GetNewSignUpsAsync(cancellationToken)).Count);
		var checks = CountAsync("check subscription requests", async () => (await checkSubscriptionService.GetCheckSubscriptionRequestsAsync(cancellationToken)).Count);
		var unsubscribes = CountAsync("unsubscribe requests", async () => (await unsubscribeRequestService.GetUnsubscribeRequestsAsync(cancellationToken)).Count);
		var feedback = CountAsync("feedback", async () => (await feedbackService.GetFeedbackAsync(cancellationToken)).Count(x => x.NeedsAttention));

		await Task.WhenAll(signUps, checks, unsubscribes, feedback);

		var currentPage = ViewContext.RouteData.Values["page"] as string ?? string.Empty;
		var section = SectionByPage.TryGetValue(currentPage, out var mapped) ? mapped : currentPage;

		// Unsubscribe by email opened from an unsubscribe request is a step of that request
		if (ViewContext.ViewData.Model is Pages.UnsubscribeEmailModel { RequestId: { Length: > 0 } })
		{
			section = "/UnsubscribeRequest";
		}

		return View(new AdminNavModel(
			section,
			await signUps,
			await checks,
			await unsubscribes,
			await feedback));
	}

	// A failing count must never break page rendering: hide the badge instead
	private async Task<int?> CountAsync(string name, Func<Task<int>> count)
	{
		try
		{
			return await count();
		}
		catch (Exception ex) when (ex is not OperationCanceledException)
		{
			logger.LogWarning(ex, "Could not count {Name} for navigation badge", name);
			return null;
		}
	}
}

public record AdminNavModel(
	string CurrentSection,
	int? SignUpCount,
	int? CheckSubscriptionCount,
	int? UnsubscribeRequestCount,
	int? FeedbackCount)
{
	public static readonly string[] MorePages =
	[
		"/RestrictedEmailDomains", "/UnsubscribeEmail", "/Cities", "/Map", "/MonitoringMap", "/Devices", "/Batch", "/MonitoringCleanup",
	];

	public bool IsActive(string page) => string.Equals(CurrentSection, page, StringComparison.OrdinalIgnoreCase);

	public bool IsMoreActive => MorePages.Any(IsActive);
}
