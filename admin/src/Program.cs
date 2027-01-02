using admin.Services;
using Azure.Data.Tables;
using Frosto.Entities;
using Microsoft.Extensions.Azure;

// Required by MimeKit for S/MIME, PGP, DKIM and ARC
MimeKit.Cryptography.CryptographyModule.Initialize();

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorPages();
builder.Services.AddMemoryCache();
builder.Services.AddApplicationInsightsTelemetry();
builder.Services.AddApplicationInsightsTelemetryProcessor<RedactTelemetryProcessor>();

string[] azureStorageTableNames = ["location", "validlocation", "batch", "locationbatch", "signup", "user", "checksubscription", "unsubscribe", "monitoring", "feedback", "restricteddomain", TableNames.Device, TableNames.AppUser, TableNames.AuthCode];

builder.Services.AddAlertsTableServiceClient(
	builder.Configuration["Alerts:TableEndpoint"],
	builder.Configuration.GetConnectionString("Alerts"));

builder.Services.AddAzureClients(clientBuilder =>
{
	foreach (var tableName in azureStorageTableNames)
	{
		clientBuilder
			.AddClient<TableClient, TableClientOptions>(
				(_, _, provider) => provider.GetService<TableServiceClient>()!.GetTableClient(tableName))
		.WithName($"{tableName}TableClient");
	}
});

builder.Services.AddScoped<LocationService>();
builder.Services.AddScoped<GeographicalDataService>();
builder.Services.AddScoped<SignUpService>();
builder.Services.AddScoped<SignUpDiscardService>();
builder.Services.AddScoped<CheckSubscriptionService>();
builder.Services.AddScoped<BatchService>();
builder.Services.AddScoped<GeocodingService>();
builder.Services.AddScoped<UnsubscribeEmailService>();
builder.Services.AddScoped<UnsubscribeRequestService>();
builder.Services.AddScoped<UnsubscribeAutomationService>();
builder.Services.AddScoped<UserService>();
builder.Services.AddScoped<MonitoringService>();
builder.Services.AddScoped<FeedbackService>();
builder.Services.AddScoped<RestrictedEmailDomainService>();
builder.Services.AddScoped<DeviceService>();
builder.Services.AddScoped<AppDataService>();
builder.Services.AddSingleton<JwtValidationService>();
builder.Services.AddScoped<SmtpMailSender>();
builder.Services.AddScoped<MailTemplates>();
builder.Services.AddScoped<ActivationNotifier>();
builder.Services.AddHttpClient(ActivationNotifier.HttpClientName, client => client.Timeout = TimeSpan.FromSeconds(10));

var app = builder.Build();

// Configure the HTTP request pipeline.
app.UseExceptionHandler("/Error");

app.MapStaticAssets();

app.UseRouting();

app.UseAuthorization();

app.MapRazorPages();
app.MapControllers();

#if DEBUG
using (var scope = app.Services.CreateScope())
{
	var services = scope.ServiceProvider;
	var tableServiceClient = services.GetService<TableServiceClient>();
	await Task.WhenAll(
		azureStorageTableNames.Select(
			tableName => tableServiceClient?.CreateTableIfNotExistsAsync(tableName) ?? Task.CompletedTask));
}
#endif

app.Run();
