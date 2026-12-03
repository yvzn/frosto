using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace admin.Pages;

/// <summary>
/// One-shot confirmation shown after a redirect (post/redirect/get).
/// Stored in TempData so the text never appears in the URL and is shown only once.
/// </summary>
public static class StatusMessage
{
	internal const string TextKey = "StatusMessage.Text";
	internal const string LinkTextKey = "StatusMessage.LinkText";
	internal const string LinkUrlKey = "StatusMessage.LinkUrl";

	public static void SetStatusMessage(this ITempDataDictionary tempData, string text, string? linkText = null, string? linkUrl = null)
	{
		tempData[TextKey] = text;
		if (!string.IsNullOrWhiteSpace(linkText) && !string.IsNullOrWhiteSpace(linkUrl))
		{
			tempData[LinkTextKey] = linkText;
			tempData[LinkUrlKey] = linkUrl;
		}
	}
}
