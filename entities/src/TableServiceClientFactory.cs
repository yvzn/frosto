using Azure.Data.Tables;
using Azure.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace Frosto.Entities;

public static class TableServiceClientFactory
{
	public static IServiceCollection AddAlertsTableServiceClient(
		this IServiceCollection services,
		string? tableEndpoint,
		string? connectionString)
	{
		services.AddSingleton(Create(tableEndpoint, connectionString));
		return services;
	}

	public static TableServiceClient Create(string? tableEndpoint, string? connectionString)
	{
		if (!string.IsNullOrWhiteSpace(tableEndpoint))
		{
			return new TableServiceClient(new Uri(tableEndpoint), new DefaultAzureCredential());
		}

		if (string.IsNullOrWhiteSpace(connectionString))
		{
			throw new InvalidOperationException(
				"Table storage configuration is missing. Set the table endpoint for managed identity, " +
				"or a connection string for local development with Azurite.");
		}

		return new TableServiceClient(connectionString);
	}
}
