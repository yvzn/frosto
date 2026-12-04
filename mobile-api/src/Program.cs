using System.Reflection;
using Azure.Data.Tables;
using mobile_api.Services;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Azure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

string[] tableNames = [TableNames.AuthCode, TableNames.Device, TableNames.AppUser, TableNames.RateLimit];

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

		services.AddApplicationInsightsTelemetryWorkerService();
		services.ConfigureFunctionsApplicationInsights();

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

host.Run();
