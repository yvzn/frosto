using System.Net;
using batch.Services;
using Frosto.Entities;
using Microsoft.Extensions.DependencyInjection;
using weather;

namespace batch.Tests;

public class WeatherForecastResilienceTests
{
	private const string Json = """{"daily":{"time":["2026-12-15"],"temperature_2m_min":[-2.5],"temperature_2m_max":[4]}}""";

	[Fact]
	public async Task RetriesWhenWeatherApiFails()
	{
		var handler = new FailsOnceHandler();
		var services = new ServiceCollection();
		services.AddWeatherForecast(options => options.ApiUrl = "https://weather.example.com/?lat={0}&lon={1}&tz={2}")
			.ConfigurePrimaryHttpMessageHandler(() => handler)
			.AddResilienceHandler("external-http", RetryStrategy.ConfigureExternalHttp);
		var sut = services.BuildServiceProvider().GetRequiredService<WeatherForecastService>();

		var forecasts = await sut.GetFrostForecastsAsync(new LocationEntity { coordinates = "48.85,2.35" }, CancellationToken.None);

		Assert.Equal(-2.5m, Assert.Single(forecasts).Minimum);
		Assert.Equal(2, handler.Calls);
	}

	private sealed class FailsOnceHandler : HttpMessageHandler
	{
		public int Calls { get; private set; }

		protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
			=> Task.FromResult(++Calls == 1
				? new HttpResponseMessage(HttpStatusCode.InternalServerError)
				: new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Json) });
	}
}
