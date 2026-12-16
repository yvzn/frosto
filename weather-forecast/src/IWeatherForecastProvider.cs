using Frosto.Entities;

namespace weather;

/// <summary>A source of weather forecasts (one implementation per weather API).</summary>
public interface IWeatherForecastProvider
{
	/// <summary>Raw daily forecasts at the coordinates of the location: no adjustment, no threshold.</summary>
	/// <exception cref="WeatherForecastException">The forecast could not be read.</exception>
	Task<List<Forecast>> GetDailyForecastsAsync(ILocation location, CancellationToken cancellationToken);
}
