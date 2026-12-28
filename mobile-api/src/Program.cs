using System.Reflection;
using Azure.Data.Tables;
using mobile_api.Services;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Azure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using weather;

string[] tableNames =
[
	TableNames.AuthCode, TableNames.Device, TableNames.AppUser, TableNames.RateLimit,
	TableNames.ValidLocation, TableNames.SignUp, TableNames.User, TableNames.Location, TableNames.Unsubscribe,
];

var host = new HostBuilder()
	.ConfigureFunctionsWebApplication(worker =>
	{
		worker.UseWhen<DeviceAuthentication>(DeviceAuthentication.AppliesTo);
	})
	.ConfigureServices(services =>
	{
		services.AddHttpClient("default", client =>
		{
			client.DefaultRequestHeaders.UserAgent.ParseAdd(
				$"Frosto/{Assembly.GetExecutingAssembly().GetName().Version} (https://github.com/yvzn/frosto)");
			client.Timeout = TimeSpan.FromSeconds(15);
		});

		// A person is waiting for the answer: few retries, short timeouts
		var weatherHttpClient = services.AddWeatherForecast(options => options.ApiUrl = AppSettings.WeatherApiUrl);
		weatherHttpClient.AddStandardResilienceHandler(options =>
		{
			options.AttemptTimeout.Timeout = TimeSpan.FromSeconds(5);
			options.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(15);
		});
		// After the resilience handler, which removes the client timeout: its own timeouts stop at the response headers
		weatherHttpClient.ConfigureHttpClient(client =>
		{
			client.DefaultRequestHeaders.UserAgent.ParseAdd(
				$"Frosto/{Assembly.GetExecutingAssembly().GetName().Version} (https://github.com/yvzn/frosto)");
			client.Timeout = TimeSpan.FromSeconds(20);
		});

		services.AddApplicationInsightsTelemetryWorkerService();
		services.ConfigureFunctionsApplicationInsights();
		services.AddApplicationInsightsTelemetryProcessor<MaskTableKeysProcessor>();

		services.AddAlertsTableServiceClient(
			AppSettings.AlertsTableEndpoint,
			AppSettings.AlertsConnectionString);

		services.AddAzureClients(clientBuilder =>
		{
			foreach (var tableName in tableNames)
			{
				clientBuilder
					.AddClient<TableClient, TableClientOptions>(
						(_, _, provider) => provider.GetService<TableServiceClient>()!.GetTableClient(tableName))
				.WithName($"{tableName}TableClient");
			}
		});

		services.AddSingleton<RateLimiter>();
		services.AddSingleton<CodeMailer>();
		services.AddSingleton<LocationFinder>();
		services.AddSingleton<IPlayIntegrityDecoder, GooglePlayIntegrityDecoder>();
		services.AddSingleton<PlayIntegrity>();
	})
	.ConfigureLogging(logging =>
	{
		logging.SetMinimumLevel(LogLevel.Warning);
		logging.AddFilter("Function", LogLevel.Warning);
		logging.AddFilter("System.Net.Http.HttpClient", LogLevel.Warning);
	})
	.Build();

#if DEBUG
var tableServiceClient = host.Services.GetRequiredService<TableServiceClient>();
await Task.WhenAll(tableNames.Select(name => tableServiceClient.CreateTableIfNotExistsAsync(name)));
#endif

if (!IpHashKey.IsConfigured)
{
	host.Services.GetRequiredService<ILoggerFactory>().CreateLogger("mobile_api.Startup").LogWarning(
		"{Setting} is missing or shorter than {MinLength} characters: sign-in limits per IP address are counted by each instance on its own",
		IpHashKey.EnvironmentVariableName, IpHashKey.MinLength);
}

host.Run();
