using mobile_api.Models;
using mobile_api.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;

namespace mobile_api;

/// <summary>Function names start with "Me": they go through <see cref="DeviceAuthentication"/>.</summary>
public class Locations(
	LocationFinder locationFinder,
	weather.WeatherForecastService weatherForecastService,
	ILogger<Locations> logger)
{
	/// <summary>Valid locations and pending signups of the caller.</summary>
	[Function("MeGetLocations")]
	public async Task<IActionResult> GetAsync(
		[HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = ApiRoutes.V1 + "me/locations")]
		HttpRequest request,
		FunctionContext context,
		CancellationToken cancellationToken)
		=> new OkObjectResult(await GetLocationsAsync(context.GetDevice().PartitionKey, cancellationToken));

	/// <summary>Forecasts of all available days. 404 when the location does not belong to the caller.</summary>
	[Function("MeGetLocationForecast")]
	public async Task<IActionResult> GetForecastAsync(
		[HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = ApiRoutes.V1 + "me/locations/{id}/forecast")]
		HttpRequest request,
		string id,
		FunctionContext context,
		CancellationToken cancellationToken)
		=> await GetForecastAsync(context.GetDevice().PartitionKey, id, cancellationToken);

	internal async Task<LocationsResponse> GetLocationsAsync(string email, CancellationToken cancellationToken)
	{
		var locations = locationFinder.GetLocationsAsync(email, cancellationToken);
		var pending = locationFinder.GetPendingSignUpsAsync(email, cancellationToken);
		await Task.WhenAll(locations, pending);

		return new LocationsResponse(
			[.. (await locations)
				.OrderBy(l => l.city, StringComparer.OrdinalIgnoreCase)
				.Select(ToSummary)],
			[.. (await pending).Select(s => new PendingSignUp(s.city, s.country))]);
	}

	internal async Task<IActionResult> GetForecastAsync(string email, string id, CancellationToken cancellationToken)
	{
		var location = await locationFinder.FindLocationAsync(email, id, cancellationToken);
		if (location is null)
		{
			return Problem.NotFound();
		}

		try
		{
			var forecasts = await weatherForecastService.GetForecastsAsync(location, cancellationToken);
			return new OkObjectResult(new ForecastResponse(ToSummary(location), forecasts));
		}
		catch (weather.WeatherForecastException ex)
		{
			logger.LogError(ex, "Failed to get weather for location {LocationId}", location.RowKey);
			return Problem.Result(StatusCodes.Status502BadGateway, "Forecast unavailable");
		}
	}

	private static LocationSummary ToSummary(LocationEntity location)
		=> new(location.RowKey, location.city, location.country, weather.Forecast.ThresholdOf(location), location.temperatureUnit);
}
