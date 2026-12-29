using System;
using System.Reflection;
using Azure.Data.Tables;
using batch.Services;
using batch.Services.SendMail;
using batch.Services.SendPush;
using Frosto.Entities;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Azure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using weather;

// Required by MimeKit for S/MIME, PGP, DKIM and ARC
MimeKit.Cryptography.CryptographyModule.Initialize();

var host = new HostBuilder()
	.ConfigureFunctionsWebApplication()
	.ConfigureServices(services =>
	{
		services.AddMemoryCache();

		services.AddHttpClient("default", client =>
		{
			client.DefaultRequestHeaders.UserAgent.ParseAdd(
				$"Frosto/{Assembly.GetExecutingAssembly().GetName().Version} (https://github.com/yvzn/frosto)");
		});

		services.AddHttpClient(InternalRequestUri.HttpClientName, client =>
		{
			client.DefaultRequestHeaders.UserAgent.ParseAdd(
				$"Frosto/{Assembly.GetExecutingAssembly().GetName().Version} (https://github.com/yvzn/frosto)");
			InternalRequestUri.Authenticate(client, AppSettings.InternalApiKey);
		});

		services.AddWeatherForecast(options => options.ApiUrl = AppSettings.WeatherApiUrl)
			.ConfigureHttpClient(client =>
			{
				client.DefaultRequestHeaders.UserAgent.ParseAdd(
					$"Frosto/{Assembly.GetExecutingAssembly().GetName().Version} (https://github.com/yvzn/frosto)");
				// Each attempt has its own timeout in the policy, but it stops at the response headers.
				// This one also covers the body. It includes the retries: keep it longer than all of them.
				client.Timeout = TimeSpan.FromMinutes(5);
			})
			.AddResilienceHandler("external-http", RetryStrategy.ConfigureExternalHttp);

		// Same overall timeout as the weather client: longer than all the retries
		services.AddHttpClient(PushSender.HttpClientName, client => client.Timeout = TimeSpan.FromMinutes(5))
			.AddResilienceHandler("push-http", RetryStrategy.ConfigurePushHttp);

		services.AddApplicationInsightsTelemetryWorkerService();
		services.ConfigureFunctionsApplicationInsights();
		services.AddApplicationInsightsTelemetryProcessor<MaskTableKeysProcessor>();

		services.AddAlertsTableServiceClient(
			AppSettings.AlertsTableEndpoint,
			AppSettings.AlertsConnectionString);

		services.AddAzureClients(clientBuilder =>
		{
			string[] tableNames = ["validlocation", "batch", "locationbatch", "monitoring", "feedback", "restricteddomain", TableNames.Device, TableNames.AppUser];
      
			foreach (var tableName in tableNames)
			{
				clientBuilder
					.AddClient<TableClient, TableClientOptions>(
						(_, _, provider) => provider.GetService<TableServiceClient>()!.GetTableClient(tableName))
				.WithName($"{tableName}TableClient");
			}
		});

		services.AddSingleton<Unsubscribe>();
		services.AddSingleton<RestrictedEmailDomainReader>();
		services.AddSingleton<PushSender>();
		services.AddKeyedScoped<IMailSender, SmtpMailSender>("smtp");
		services.AddKeyedScoped<IMailSender, ScalewayMailSender>("scaleway");
		services.AddKeyedScoped<IMailSender, ScalewayMailSender>("default");
	})
	.ConfigureLogging(logging =>
	{
		logging.SetMinimumLevel(LogLevel.Warning);
		logging.AddFilter("Function", LogLevel.Warning);
		logging.AddFilter("System.Net.Http.HttpClient", LogLevel.Warning);
	})
	.Build();

host.Run();
