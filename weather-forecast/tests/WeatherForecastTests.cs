using System.Net;
using Frosto.Entities;
using Microsoft.Extensions.DependencyInjection;
using weather.OpenMeteo;

namespace weather.Tests;

/// <summary>Service and Open-Meteo provider together, as registered by the apps, with a fake weather API.</summary>
public class WeatherForecastTests
{
	private const string ApiUrl = "https://weather.example.com/?lat={0}&lon={1}&tz={2}&apikey=secret";

	private const string Json = """
		{
			"hourly": {
				"time": ["2026-12-15T00:00", "2026-12-15T12:00", "2026-12-16T00:00"],
				"soil_temperature_0cm": [1, 5, null],
				"soil_temperature_6cm": [3, 4, 2],
				"apparent_temperature": [-3, 2, 4]
			},
			"daily": {
				"time": ["2026-12-15", "2026-12-16", "2026-12-17"],
				"temperature_2m_min": [0, 1, 3],
				"temperature_2m_max": [6, 7, 8],
				"apparent_temperature_min": [-1, 2, null],
				"apparent_temperature_max": [5, 9, null]
			}
		}
		""";

	private static readonly DateOnly Day1 = new(2026, 12, 15);

	[Fact]
	public async Task MergesAllSeriesIntoOneForecastPerDay()
	{
		var forecasts = await CreateSut(Json).GetForecastsAsync(Location(), CancellationToken.None);

		Assert.Equal(
		[
			new Forecast(Day1, -3, 6, IsApparentTemperature: true),
			new Forecast(Day1.AddDays(1), 1, 9, IsApparentTemperature: true),
			new Forecast(Day1.AddDays(2), 3, 8),
		], forecasts);
	}

	[Fact]
	public async Task IgnoresMissingAndNullSeries()
	{
		var sut = CreateSut("""{"daily":{"time":["2026-12-15"],"temperature_2m_min":[-2.5],"temperature_2m_max":[4],"apparent_temperature_min":null}}""");

		Assert.Equal([new Forecast(Day1, -2.5m, 4)], await sut.GetForecastsAsync(Location(), CancellationToken.None));
	}

	[Fact]
	public async Task AdjustsMinimumOnly()
	{
		var forecasts = await CreateSut(Json).GetForecastsAsync(Location(minTemperatureAdjustment: -0.5), CancellationToken.None);

		Assert.Equal((-3.5m, 6m), (forecasts[0].Minimum, forecasts[0].Maximum));
	}

	[Theory]
	[InlineData(null, null, 2)] // default threshold 1: day 2 is equal to it
	[InlineData(0.9, null, 1)]
	[InlineData(3.0, null, 3)]
	[InlineData(-10.0, null, 0)]
	[InlineData(1.5, 0.5, 2)] // threshold applies after the adjustment
	[InlineData(1.4, 0.5, 1)]
	public async Task FrostForecastsAreAtOrBelowThreshold(double? minThreshold, double? adjustment, int expectedDays)
	{
		var forecasts = await CreateSut(Json).GetFrostForecastsAsync(Location(minThreshold, adjustment), CancellationToken.None);

		Assert.Equal(Enumerable.Range(0, expectedDays).Select(Day1.AddDays), forecasts.Select(f => f.Date));
	}

	[Theory]
	[InlineData(HttpStatusCode.InternalServerError, "error")]
	[InlineData(HttpStatusCode.OK, "not json")]
	[InlineData(HttpStatusCode.OK, "null")]
	[InlineData(HttpStatusCode.OK, "{}")]
	public async Task FailsWithoutRevealingTheUrl(HttpStatusCode status, string content)
	{
		var sut = CreateSut(content, status);

		var exception = await Assert.ThrowsAsync<WeatherForecastException>(() => sut.GetFrostForecastsAsync(Location(), CancellationToken.None));

		Assert.DoesNotContain("secret", exception.ToString());
	}

	[Theory]
	[InlineData("not a url, secret")]
	[InlineData("https://weather.example.com/{9}?apikey=secret")]
	public async Task FailsWithoutRevealingTheUrlWhenItIsMalformed(string weatherApiUrl)
	{
		var location = Location();
		location.weatherApiUrl = weatherApiUrl;

		var exception = await Assert.ThrowsAsync<WeatherForecastException>(() => CreateSut(Json).GetForecastsAsync(location, CancellationToken.None));

		Assert.DoesNotContain("secret", exception.ToString());
	}

	[Fact]
	public async Task CallerCancellationIsNotAFailure()
	{
		await Assert.ThrowsAnyAsync<OperationCanceledException>(
			() => CreateSut(Json).GetForecastsAsync(Location(), new CancellationToken(canceled: true)));
	}

	[Fact]
	public void BuildsUrlFromLocation()
	{
		var location = Location();
		Assert.Equal(
			"https://weather.example.com/?lat=48.85&lon=2.35&tz=Europe/Berlin&apikey=secret",
			OpenMeteoForecastProvider.BuildRequestUri(location, ApiUrl).AbsoluteUri);

		location.timezone = "Europe/Paris";
		location.weatherApiUrl = "https://other.example.com/{0}/{1}/{2}";
		Assert.Equal(
			"https://other.example.com/48.85/2.35/Europe/Paris",
			OpenMeteoForecastProvider.BuildRequestUri(location, ApiUrl).AbsoluteUri);
	}

	[Theory]
	[InlineData(null)]
	[InlineData("48.85")]
	[InlineData("north,south")]
	public void RejectsInvalidCoordinates(string? coordinates)
	{
		Assert.Throws<WeatherForecastException>(
			() => OpenMeteoForecastProvider.BuildRequestUri(new LocationEntity { coordinates = coordinates }, ApiUrl));
	}

	private static LocationEntity Location(double? minThreshold = null, double? minTemperatureAdjustment = null)
		=> new() { coordinates = "48.85, 2.35", minThreshold = minThreshold, minTemperatureAdjustment = minTemperatureAdjustment };

	private static WeatherForecastService CreateSut(string content, HttpStatusCode status = HttpStatusCode.OK)
	{
		var services = new ServiceCollection();
		services.AddWeatherForecast(options => options.ApiUrl = ApiUrl)
			.ConfigurePrimaryHttpMessageHandler(() => new StubHandler(status, content));
		return services.BuildServiceProvider().GetRequiredService<WeatherForecastService>();
	}

	private sealed class StubHandler(HttpStatusCode status, string content) : HttpMessageHandler
	{
		protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
			=> Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(content) });
	}
}
