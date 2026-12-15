namespace weather.OpenMeteo;

public class OpenMeteoOptions
{
	/// <summary>Format string: {0} latitude, {1} longitude, {2} time zone. A location can override it (weatherApiUrl).</summary>
	public string ApiUrl { get; set; } = string.Empty;
}
