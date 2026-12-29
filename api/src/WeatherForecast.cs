using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Azure.Data.Tables;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Azure;
using Microsoft.Extensions.Logging;

namespace api;

public class WeatherForecast
{
	private readonly TableClient validLocationEntities;
	private readonly weather.WeatherForecastService weatherForecastService;
	private readonly ILogger<WeatherForecast> logger;

	public WeatherForecast(
		IAzureClientFactory<TableClient> azureClientFactory,
		weather.WeatherForecastService weatherForecastService,
		ILogger<WeatherForecast> logger)
	{
		validLocationEntities = azureClientFactory.CreateClient("validlocationTableClient");
		this.weatherForecastService = weatherForecastService;
		this.logger = logger;

#if DEBUG
		_ = Task.WhenAll(
			validLocationEntities.CreateIfNotExistsAsync()
		);
#endif
	}

	[Function("WeatherForecast")]
	public async Task<IActionResult> Run(
		[HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "weather-forecast")]
		HttpRequest request,
		CancellationToken cancellationToken)
	{
		var queryParameters = request.Query;
		if (!IsValid(queryParameters))
		{
			logger.LogWarning("Failed to decode location p={PartitionKey} r={RowKey}", queryParameters["p"], queryParameters["r"]);
			return new BadRequestResult();
		}

		var (PartitionKey, RowKey) = Decode(queryParameters);

		Azure.Response<LocationEntity> location;

		try
		{
			location = await validLocationEntities.GetEntityAsync<LocationEntity>(PartitionKey, RowKey, cancellationToken: cancellationToken);
		}
		catch (Azure.RequestFailedException ex) when (ex.Status == 404)
		{
			logger.LogWarning(ex, "Failed to get location {PartitionKey} {RowKey}", PartitionKey, RowKey);
			return new BadRequestResult();
		}

		var locationResponse = location.GetRawResponse();
		if (locationResponse.IsError)
		{
			logger.LogError("Failed to get location {PartitionKey} {RowKey} {StatusCode} [{ResponseContent}]", PartitionKey, RowKey, locationResponse.Status, Frosto.EmailAddresses.EmailAddress.Redact(Encoding.UTF8.GetString(locationResponse.Content)));
			return new BadRequestResult();
		}

		try
		{
			var forecasts = await weatherForecastService.GetForecastsAsync(location.Value, cancellationToken);

			return new OkObjectResult(new
			{
				location = new
				{
					location.Value.city,
					location.Value.country,
					temperatureThreshold = weather.Forecast.ThresholdOf(location.Value),
					location.Value.temperatureUnit,
				},
				forecasts
			});
		}
		catch (weather.WeatherForecastException ex)
		{
			logger.LogError(ex, "Failed to get weather for {Coordinates}", location.Value.coordinates);
			return new StatusCodeResult(StatusCodes.Status502BadGateway);
		}
	}

	private static (string PartitionKey, string RowKey) Decode(IQueryCollection queryParameters)
		=> (
			queryParameters["p"]!,
			queryParameters["r"]!
		);

	private static bool IsValid(IQueryCollection queryParameters)
		=> !string.IsNullOrWhiteSpace(queryParameters["p"])
			&& !string.IsNullOrWhiteSpace(queryParameters["r"]);
}
