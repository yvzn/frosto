using Frosto.Entities;

namespace weather;

/// <summary>Forecasts of a location, with its temperature adjustment and frost threshold applied.</summary>
public class WeatherForecastService(IWeatherForecastProvider provider)
{
	/// <summary>Forecasts of all available days.</summary>
	/// <exception cref="WeatherForecastException">The forecast could not be read, or has no data.</exception>
	public async Task<List<Forecast>> GetForecastsAsync(ILocation location, CancellationToken cancellationToken)
	{
		var forecasts = await provider.GetDailyForecastsAsync(location, cancellationToken);
		if (forecasts.Count is 0)
		{
			throw new WeatherForecastException("Weather forecast has no data");
		}

		return AdjustForLocation(forecasts, location);
	}

	/// <summary>Forecasts of the days at or below the frost threshold. Empty when no frost is expected.</summary>
	/// <exception cref="WeatherForecastException">The forecast could not be read, or has no data.</exception>
	public async Task<List<Forecast>> GetFrostForecastsAsync(ILocation location, CancellationToken cancellationToken)
	{
		var forecasts = await GetForecastsAsync(location, cancellationToken);
		var threshold = Forecast.ThresholdOf(location);

		return [.. forecasts.Where(f => f.Minimum <= threshold)];
	}

	private static List<Forecast> AdjustForLocation(List<Forecast> forecasts, ILocation location)
	{
		if (location.minTemperatureAdjustment is not { } value)
		{
			return forecasts;
		}

		var adjustment = Convert.ToDecimal(value);
		return [.. forecasts.Select(f => f with { Minimum = f.Minimum + adjustment })];
	}
}
