using Microsoft.Extensions.DependencyInjection;
using weather.OpenMeteo;

namespace weather;

public static class ServiceCollectionExtensions
{
	/// <summary>
	/// Registers <see cref="WeatherForecastService"/>. Returns the builder of the HTTP client that calls the weather API:
	/// each app adds its own user agent and resilience (retries, timeouts) to it.
	/// </summary>
	public static IHttpClientBuilder AddWeatherForecast(this IServiceCollection services, Action<OpenMeteoOptions> configure)
	{
		services.Configure(configure);
		services.AddTransient<WeatherForecastService>();
		return services.AddHttpClient<IWeatherForecastProvider, OpenMeteoForecastProvider>();
	}
}
