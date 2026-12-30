using batch.Models;

namespace batch.Services;

/// <summary>
/// Last line of the alert mails, before the unsubscribe link: the feedback links or, while volunteers are wanted
/// for the Android app (<see cref="AppSettings.AndroidTestInvite"/>), a link to the test page.
/// </summary>
internal static class AlertFooter
{
	private const string placeholder = "<|feedback_links|>";

	public static string? InsertHtml(string? body, SingleRecipientNotification notification)
		=> body?.Replace(placeholder, (AppSettings.AndroidTestInvite, notification.lang) switch
		{
			(true, "en") => FormatHtmlInvite("en", AppSettings.SiteEnUrl),
			(true, _) => FormatHtmlInvite("fr", AppSettings.SiteFrUrl),
			(false, "en") => EnglishHtmlFormatter.FormatFeedbackLinks(notification.partitionKey, notification.rowKey),
			(false, _) => FrenchHtmlFormatter.FormatFeedbackLinks(notification.partitionKey, notification.rowKey),
		});

	public static string? InsertText(string? body, SingleRecipientNotification notification)
		=> body?.Replace(placeholder, (AppSettings.AndroidTestInvite, notification.lang) switch
		{
			(true, "en") => FormatTextInvite("en", AppSettings.SiteEnUrl),
			(true, _) => FormatTextInvite("fr", AppSettings.SiteFrUrl),
			(false, "en") => EnglishTextFormatter.FormatFeedbackLinks(notification.partitionKey, notification.rowKey),
			(false, _) => TextFormatter.FormatFeedbackLinks(notification.partitionKey, notification.rowKey),
		});

	internal static string FormatHtmlInvite(string lang, string siteUrl)
	{
		var (question, link) = InviteTexts(lang);
		return $"{question} <a href=\"{siteUrl}android-test.html\" target=\"_blank\" rel=\"noopener noreferrer\">{link}</a>";
	}

	internal static string FormatTextInvite(string lang, string siteUrl)
	{
		var (question, link) = InviteTexts(lang);
		return $"{question} {link}{(lang == "en" ? "" : " ")}: {siteUrl}android-test.html";
	}

	private static (string question, string link) InviteTexts(string lang) => lang == "en"
		? ("Have an Android phone?", "Help us test the app")
		: ("Vous avez un téléphone Android ?", "Aidez-nous à tester l'application");
}
