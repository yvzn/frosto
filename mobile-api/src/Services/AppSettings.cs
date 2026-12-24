namespace mobile_api.Services;

internal static class AppSettings
{
	private static readonly string scalewayApiUrl = TryGetEnvironmentVariable("SCALEWAY_API_URL");
	public static string ScalewayApiUrl => scalewayApiUrl;
	private static readonly string scalewayApiKey = TryGetEnvironmentVariable("SCALEWAY_API_KEY");
	public static string ScalewayApiKey => scalewayApiKey;
	private static readonly string scalewayProjectId = TryGetEnvironmentVariable("SCALEWAY_PROJECT_ID");
	public static string ScalewayProjectId => scalewayProjectId;

	// Read on use: a missing value must only break forecasts, not sign-in (the fields above are read together)
	public static string WeatherApiUrl => TryGetEnvironmentVariable("OPEN_METEO_API_URL");

	public static string? AlertsConnectionString => Environment.GetEnvironmentVariable("ALERTS_CONNECTION_STRING");
	public static string? AlertsTableEndpoint => Environment.GetEnvironmentVariable("ALERTS_TABLE_ENDPOINT");

	private static readonly int codesPerEmailPerHour = GetInt("RATE_LIMIT_CODES_PER_EMAIL_PER_HOUR", 3);
	public static int CodesPerEmailPerHour => codesPerEmailPerHour;

	private static readonly int authRequestsPerIpPerHour = GetInt("RATE_LIMIT_AUTH_PER_IP_PER_HOUR", 20);
	public static int AuthRequestsPerIpPerHour => authRequestsPerIpPerHour;

	private static readonly int signUpsPerEmailPerHour = GetInt("RATE_LIMIT_SIGNUPS_PER_EMAIL_PER_HOUR", 3);
	public static int SignUpsPerEmailPerHour => signUpsPerEmailPerHour;

	// Read on use, so tests and a configuration change can switch it. On unless explicitly "false": a missing
	// setting must not open the endpoints. Off for local runs and debug builds, or to roll back (spec 4.5)
	public static bool PlayIntegrityEnabled
		=> !bool.TryParse(Environment.GetEnvironmentVariable("PLAY_INTEGRITY_ENABLED"), out var enabled) || enabled;

	public static string PlayIntegrityPackageName
		=> Environment.GetEnvironmentVariable("PLAY_INTEGRITY_PACKAGE_NAME") is { Length: > 0 } packageName ? packageName : "net.frostalerts.app";

	// Below the daily quota of the Play Integrity API (default 10,000 a day): see GooglePlayIntegrityDecoder.
	// Read on use, like the settings above: a static field would also read the Scaleway settings
	public static int PlayIntegrityDecodesPerHour => GetInt("PLAY_INTEGRITY_DECODES_PER_HOUR", 400);

	/// <summary>Other host than Google, for local runs. Empty: Google.</summary>
	public static string? PlayIntegrityApiUrl => Environment.GetEnvironmentVariable("PLAY_INTEGRITY_API_URL");

	public static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(10);
	public const int MaxCodeAttempts = 5;
	public static readonly TimeSpan DeviceRetention = TimeSpan.FromDays(270);

	private static string TryGetEnvironmentVariable(string variable)
		=> Environment.GetEnvironmentVariable(variable) ?? throw new Exception($"{variable} variable not set");

	private static int GetInt(string variable, int defaultValue)
		=> int.TryParse(Environment.GetEnvironmentVariable(variable), out var value) && value > 0 ? value : defaultValue;
}
