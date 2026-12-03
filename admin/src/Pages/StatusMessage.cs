using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace admin.Pages;

public enum StatusMessageKind
{
	Success,
	Warning,
	Danger,
}

/// <summary>
/// One-shot confirmation shown after a redirect (post/redirect/get).
/// Stored in TempData so the text never appears in the URL and is shown only once.
/// </summary>
public static class StatusMessage
{
	internal const string TextKey = "StatusMessage.Text";
	internal const string KindKey = "StatusMessage.Kind";
	internal const string LinkTextKey = "StatusMessage.LinkText";
	internal const string LinkUrlKey = "StatusMessage.LinkUrl";

	public static void SetStatusMessage(
		this ITempDataDictionary tempData,
		string text,
		string? linkText = null,
		string? linkUrl = null,
		StatusMessageKind kind = StatusMessageKind.Success)
	{
		tempData[TextKey] = text;
		tempData[KindKey] = kind.ToString();
		if (!string.IsNullOrWhiteSpace(linkText) && !string.IsNullOrWhiteSpace(linkUrl))
		{
			tempData[LinkTextKey] = linkText;
			tempData[LinkUrlKey] = linkUrl;
		}
	}

	public static void SetStatusMessage(this ITempDataDictionary tempData, string text, StatusMessageKind kind) =>
		tempData.SetStatusMessage(text, linkText: null, linkUrl: null, kind);

	internal static StatusMessageKind ParseKind(object? value) =>
		Enum.TryParse<StatusMessageKind>(value as string, out var kind) ? kind : StatusMessageKind.Success;
}
