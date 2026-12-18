namespace admin.Pages.Shared;

/// <summary>Where an unsubscribe request comes from: the mobile app, or the website (form or email link).</summary>
public static class UnsubscribeOrigin
{
	public const string App = "app";

	public static string Label(string? origin) => origin switch
	{
		App => "app",
		null or "" => "—",
		_ => "website",
	};

	public static string BadgeCss(string? origin) => origin switch
	{
		App => "text-bg-primary",
		null or "" => "text-bg-light",
		_ => "text-bg-secondary",
	};
}
