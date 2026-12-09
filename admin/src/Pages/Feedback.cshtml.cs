using admin.Models;
using admin.Services;
using Azure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System.Text.Json;

namespace admin.Pages;

public class FeedbackModel(FeedbackService feedbackService, ILogger<FeedbackModel> logger) : PageModel
{
	public IList<Feedback> Feedback { get; private set; } = [];
	public string? SelectedSentiment { get; private set; }
	public string SelectedView { get; private set; } = "triage";
	public int PositiveCount { get; private set; }
	public int NegativeCount { get; private set; }
	public bool CanUndoDelete { get; private set; }

	[TempData] public string? DeletedFeedbackJson { get; set; }
	[TempData] public string? Message { get; set; }
	[TempData] public string? Error { get; set; }

	public async Task OnGetAsync(string? view, string? sentiment)
	{
		SelectedView = NormalizeView(view);
		SelectedSentiment = NormalizeSentiment(sentiment);
		var entries = await feedbackService.GetFeedbackAsync(HttpContext.RequestAborted);
		PositiveCount = entries.Count(x => x.Sentiment == "positive");
		NegativeCount = entries.Count(x => x.Sentiment == "negative");
		Feedback = [.. entries.Where(x => x.IsInView(SelectedView))
			.Where(x => SelectedSentiment is null || x.Sentiment == SelectedSentiment)
			.OrderByDescending(x => x.SubmittedAt)];
		CanUndoDelete = !string.IsNullOrEmpty(DeletedFeedbackJson);
		if (CanUndoDelete) TempData.Keep(nameof(DeletedFeedbackJson));
	}

	public async Task<IActionResult> OnPostUpdateAsync(string id, string action, bool needsReply, bool saveIdea, string? view, string? sentiment)
	{
		if (action == "triage" && !needsReply && !saveIdea)
		{
			Error = "Select Needs reply or Save idea, or use Archive if no action is needed.";
			return RedirectToPage(new { view = NormalizeView(view), sentiment = NormalizeSentiment(sentiment) });
		}
		try
		{
			await feedbackService.UpdateAsync(id, action, needsReply, saveIdea, HttpContext.RequestAborted);
			Message = "Feedback updated.";
		}
		catch (Exception ex) when (ex is RequestFailedException or InvalidOperationException or ArgumentException)
		{
			logger.LogWarning(ex, "Could not update feedback {FeedbackId}", id);
			Error = "Feedback could not be updated. It may have changed; refresh and try again.";
		}
		return RedirectToPage(new { view = NormalizeView(view), sentiment = NormalizeSentiment(sentiment) });
	}

	public async Task<IActionResult> OnPostArchiveSelectedAsync(string[] ids, string? view, string? sentiment)
	{
		var succeeded = 0;
		var failed = 0;
		foreach (var id in ids.Distinct())
		{
			try
			{
				await feedbackService.UpdateAsync(id, "archive", false, false, HttpContext.RequestAborted);
				succeeded++;
			}
			catch (Exception ex) when (ex is RequestFailedException or InvalidOperationException or ArgumentException)
			{
				logger.LogWarning(ex, "Could not archive feedback {FeedbackId}", id);
				failed++;
			}
		}
		if (succeeded > 0) Message = $"Archived {succeeded} feedback item(s).";
		if (failed > 0) Error = $"{failed} item(s) could not be archived. Check for outstanding work or refresh and retry.";
		if (succeeded == 0 && failed == 0) Error = "Select feedback to archive.";
		return RedirectToPage(new { view = NormalizeView(view), sentiment = NormalizeSentiment(sentiment) });
	}

	public async Task<IActionResult> OnPostDeleteAsync(string id, string? view, string? sentiment)
	{
		try
		{
			var deleted = await feedbackService.DeleteAsync(id, HttpContext.RequestAborted);
			DeletedFeedbackJson = JsonSerializer.Serialize(deleted);
			Message = "Feedback deleted.";
		}
		catch (Exception ex) when (ex is RequestFailedException or InvalidOperationException or ArgumentException)
		{
			logger.LogWarning(ex, "Could not delete feedback {FeedbackId}", id);
			Error = "Feedback could not be deleted. It may have changed; refresh and try again.";
		}
		return RedirectToPage(new { view = NormalizeView(view), sentiment = NormalizeSentiment(sentiment) });
	}

	public async Task<IActionResult> OnPostUndoAsync(string? view, string? sentiment)
	{
		try
		{
			var feedback = string.IsNullOrEmpty(DeletedFeedbackJson) ? null : JsonSerializer.Deserialize<Feedback>(DeletedFeedbackJson);
			if (feedback is null) throw new InvalidOperationException("The deleted feedback is no longer available.");
			await feedbackService.RestoreAsync(feedback, HttpContext.RequestAborted);
			DeletedFeedbackJson = null;
			Message = "Feedback restored.";
		}
		catch (Exception ex) when (ex is RequestFailedException or InvalidOperationException or ArgumentException or JsonException)
		{
			logger.LogWarning(ex, "Could not undo feedback deletion");
			if (!string.IsNullOrEmpty(DeletedFeedbackJson)) TempData.Keep(nameof(DeletedFeedbackJson));
			Error = "Feedback could not be restored. It may already exist; refresh and try again.";
		}
		return RedirectToPage(new { view = NormalizeView(view), sentiment = NormalizeSentiment(sentiment) });
	}

	private static string NormalizeView(string? view) => view is "reply" or "ideas" or "archived" or "all" ? view : "triage";
	private static string? NormalizeSentiment(string? sentiment) => sentiment is "positive" or "negative" ? sentiment : null;
}
