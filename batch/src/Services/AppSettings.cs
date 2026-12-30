using System;

namespace batch.Services;

internal static class AppSettings
{
	private static readonly string weatherApiUrl = TryGetEnvironmentVariable("OPEN_METEO_API_URL");
	public static string WeatherApiUrl => weatherApiUrl;

	private static readonly string smtpUrl = TryGetEnvironmentVariable("SMTP_URL");
	public static string SmtpUrl => smtpUrl;
	private static readonly string smtpLogin = TryGetEnvironmentVariable("SMTP_LOGIN");
	public static string SmtpLogin => smtpLogin;
	private static readonly string smtpPassword = TryGetEnvironmentVariable("SMTP_PASSWORD");
	public static string SmtpPassword => smtpPassword;

	private static readonly string scalewayApiUrl = TryGetEnvironmentVariable("SCALEWAY_API_URL");
	public static string ScalewayApiUrl => scalewayApiUrl;
	private static readonly string scalewayApiKey = TryGetEnvironmentVariable("SCALEWAY_API_KEY");
	public static string ScalewayApiKey => scalewayApiKey;
	private static readonly string scalewayProjectId = TryGetEnvironmentVariable("SCALEWAY_PROJECT_ID");
	public static string ScalewayProjectId => scalewayProjectId;

	/// <summary>Optional, for local runs: another host than Firebase to send the push notifications.</summary>
	public static string? FcmApiUrl => Environment.GetEnvironmentVariable("FCM_API_URL");

	public static readonly string unsubscribeUrl = TryGetEnvironmentVariable("UNSUBSCRIBE_URL");
	public static string UnsubscribeUrl => unsubscribeUrl;

	private static readonly string internalApiKey = TryGetEnvironmentVariable("INTERNAL_API_KEY");
	public static string InternalApiKey => internalApiKey;

	private static readonly string internalProtocol = TryGetEnvironmentVariable("INTERNAL_PROTOCOL");
	public static string InternalProtocol => internalProtocol;

	public static string? AlertsConnectionString => Environment.GetEnvironmentVariable("ALERTS_CONNECTION_STRING");
	public static string? AlertsTableEndpoint => Environment.GetEnvironmentVariable("ALERTS_TABLE_ENDPOINT");

	private static readonly int periodInDays = int.Parse(TryGetEnvironmentVariable("PERIOD_IN_DAYS"));
	public static int PeriodInDays => periodInDays;

	private static readonly string siteFrUrl = TryGetEnvironmentVariable("SITE_FR_URL");
	public static string SiteFrUrl => siteFrUrl;

	private static readonly string siteEnUrl = TryGetEnvironmentVariable("SITE_EN_URL");
	public static string SiteEnUrl => siteEnUrl;

	/// <summary>Optional, temporary: "true" replaces the feedback links of the alert mails with an invitation to test the Android app.</summary>
	public static bool AndroidTestInvite
		=> bool.TryParse(Environment.GetEnvironmentVariable("ANDROID_TEST_INVITE"), out var enabled) && enabled;

	// Fixed epoch date shared across all Function App instances. Never change after go-live.
	public static readonly DateTime EpochDate = new(1980, 9, 11, 1, 0, 0, DateTimeKind.Utc);

	// Winter months for each hemisphere (months when frost is possible)
	public static readonly int[] NorthernWinterMonths = [11, 12, 1, 2, 3, 4, 5];
	public static readonly int[] SouthernWinterMonths = [5, 6, 7, 8, 9, 10, 11];

	private static string TryGetEnvironmentVariable(string variable)
		=> Environment.GetEnvironmentVariable(variable) ?? throw new Exception($"{variable} variable not set");
}
