using System.Globalization;
using System.Net.Http.Json;
using Frosto.Entities;
using Microsoft.Extensions.Options;

namespace weather.OpenMeteo;

internal class OpenMeteoForecastProvider(HttpClient httpClient, IOptions<OpenMeteoOptions> options) : IWeatherForecastProvider
{
	private const string DefaultTimeZone = "Europe/Berlin";

	public async Task<List<Forecast>> GetDailyForecastsAsync(ILocation location, CancellationToken cancellationToken)
	{
		try
		{
			var requestUri = BuildRequestUri(location, options.Value.ApiUrl);

			using var response = await httpClient.GetAsync(requestUri, cancellationToken);
			if (!response.IsSuccessStatusCode)
			{
				var content = await response.Content.ReadAsStringAsync(cancellationToken);
				throw new WeatherForecastException($"Open-Meteo answered HTTP {(int)response.StatusCode} [{content}]");
			}

			var result = await response.Content.ReadFromJsonAsync<OpenMeteoApiResult>(cancellationToken);
			return result is null ? [] : ToDailyForecasts(result);
		}
		catch (Exception ex) when (ex is not WeatherForecastException && !cancellationToken.IsCancellationRequested)
		{
			throw new WeatherForecastException("Failed to call Open-Meteo or to read its answer", ex);
		}
	}

	internal static Uri BuildRequestUri(ILocation location, string defaultApiUrl)
	{
		var coordinates = location.coordinates?.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries) ?? [];
		if (coordinates.Length < 2
			|| !decimal.TryParse(coordinates[0], CultureInfo.InvariantCulture, out var latitude)
			|| !decimal.TryParse(coordinates[1], CultureInfo.InvariantCulture, out var longitude))
		{
			throw new WeatherForecastException($"Invalid coordinates [{location.coordinates}]: expected comma-separated numbers");
		}

		return new Uri(string.Format(
			CultureInfo.InvariantCulture,
			location.weatherApiUrl ?? defaultApiUrl,
			latitude,
			longitude,
			location.timezone ?? DefaultTimeZone));
	}

	/// <summary>One forecast per day: the lowest minimum and the highest maximum of all available series.</summary>
	private static List<Forecast> ToDailyForecasts(OpenMeteoApiResult result)
	{
		var (hourly, daily) = (result.hourly, result.daily);

		IEnumerable<Forecast> forecasts =
		[
			.. FromHourly(hourly.time, hourly.soil_temperature_0cm),
			.. FromHourly(hourly.time, hourly.soil_temperature_6cm),
			.. FromHourly(hourly.time, hourly.apparent_temperature, isApparentTemperature: true),
			.. FromDaily(daily.time, daily.temperature_2m_min, daily.temperature_2m_max),
			.. FromDaily(daily.time, daily.apparent_temperature_min, daily.apparent_temperature_max, isApparentTemperature: true),
		];

		return [.. forecasts
			.GroupBy(f => f.Date)
			.Select(day =>
			{
				var min = day.MinBy(f => f.Minimum)!;
				var max = day.MaxBy(f => f.Maximum)!;
				return new Forecast(day.Key, min.Minimum, max.Maximum, min.IsApparentTemperature || max.IsApparentTemperature);
			})];
	}

	// A series is null when the API answers null for it
	private static IEnumerable<Forecast> FromHourly(IList<DateTime> times, IList<decimal?>? temperatures, bool isApparentTemperature = false)
		=> times
			.Zip(temperatures ?? [])
			.Where(hour => hour.Second.HasValue)
			.GroupBy(hour => DateOnly.FromDateTime(hour.First), hour => hour.Second!.Value)
			.Select(day => new Forecast(day.Key, day.Min(), day.Max(), isApparentTemperature));

	private static IEnumerable<Forecast> FromDaily(IList<DateOnly> times, IList<decimal?>? minimums, IList<decimal?>? maximums, bool isApparentTemperature = false)
		=> times
			.Zip(minimums ?? [], maximums ?? [])
			.Where(day => day.Second.HasValue && day.Third.HasValue)
			.Select(day => new Forecast(day.First, day.Second!.Value, day.Third!.Value, isApparentTemperature));
}
