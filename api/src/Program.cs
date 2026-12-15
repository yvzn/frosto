using System;
using System.Reflection;
using api.Data;
using Azure.Data.Tables;
using Frosto.Entities;
using Microsoft.Extensions.Azure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using weather;

var host = new HostBuilder()
	.ConfigureFunctionsWebApplication()
	.ConfigureServices(services =>
	{
		services.AddAlertsTableServiceClient(
			Environment.GetEnvironmentVariable("ALERTS_TABLE_ENDPOINT"),
			Environment.GetEnvironmentVariable("ALERTS_CONNECTION_STRING"));

		services.AddAzureClients(clientBuilder =>
		{
			string[] tableNames = ["location", "validlocation", "user", "signup"];
			foreach (var tableName in tableNames)
			{
				clientBuilder
					.AddClient<TableClient, TableClientOptions>(
						(_, _, provider) => provider.GetService<TableServiceClient>()!.GetTableClient(tableName))
				.WithName($"{tableName}TableClient");
			}
		});

		// A person is waiting for the answer: few retries, short timeouts
		services.AddWeatherForecast(options => options.ApiUrl = AppSettings.WeatherApiUrl)
			.ConfigureHttpClient(client => client.DefaultRequestHeaders.UserAgent.ParseAdd(
				$"Frosto/{Assembly.GetExecutingAssembly().GetName().Version} (https://github.com/yvzn/frosto)"))
			.AddStandardResilienceHandler(options =>
			{
				options.AttemptTimeout.Timeout = TimeSpan.FromSeconds(5);
				options.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(15);
			});
	})
	.ConfigureLogging(logging =>
	{
		logging.SetMinimumLevel(LogLevel.Warning);
		logging.AddFilter("Function", LogLevel.Warning);
	})
	.Build();

host.Run();
