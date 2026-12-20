namespace mobile_api.Models;

public record AuthCodeRequest(string? email, string? lang, bool? userConsent);

public record AuthVerifyRequest(string? email, string? code, string? installId);

public record AuthVerifyResponse(string deviceToken);

public record PutDeviceRequest(string? fcmToken, string? lang, string? appVersion);

public record LocationsResponse(IReadOnlyList<LocationSummary> locations, IReadOnlyList<PendingSignUp> pending);

/// <summary><c>id</c> is only used to call the forecast endpoint: the app never shows it.</summary>
public record LocationSummary(string id, string? city, string? country, decimal temperatureThreshold, string? temperatureUnit);

public record ForecastResponse(LocationSummary location, List<weather.Forecast> forecasts);

public record PendingSignUp(string? city, string? country);

public record SignUpRequest(string? city, string? zipCode, string? country, string? temperatureUnit, string? lang);

public record SignUpResponse(string signupId);

public record DeleteAccountRequest(string? reason);

internal static class Lang
{
	public static string Normalize(string? lang) => "en".Equals(lang?.Trim(), StringComparison.OrdinalIgnoreCase) ? "en" : "fr";
}

internal class ScalewayApiEmailRequest
{
	public ScalewayApiIdentity? from { get; set; }
	public ICollection<ScalewayApiIdentity> to { get; set; } = [];
	public string? subject { get; set; }
	public string? project_id { get; set; }
	public string? text { get; set; }
	public string? html { get; set; }
}

internal class ScalewayApiIdentity
{
	public string? name { get; set; }
	public string? email { get; set; }
}
