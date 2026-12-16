namespace weather;

public record Forecast(DateOnly Date, decimal Minimum, decimal Maximum, bool IsApparentTemperature = false)
{
	public static readonly decimal defaultTemperatureThreshold = 1.0m;

	/// <summary>Frost threshold of the location, or the default one.</summary>
	public static decimal ThresholdOf(Frosto.Entities.ILocation? location)
		=> location?.minThreshold is { } threshold ? Convert.ToDecimal(threshold) : defaultTemperatureThreshold;
}
