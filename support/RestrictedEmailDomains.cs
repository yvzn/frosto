using Azure;
using Azure.Data.Tables;
using Frosto.Entities;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Azure;

namespace support;

public class RestrictedEmailDomains(IAzureClientFactory<TableClient> azureClientFactory)
{
	private static readonly HashSet<string> AllowedOrigins =
	[
		"https://alertegelee.fr",
		"https://www.alertegelee.fr",
		"https://frostalert.net",
		"https://www.frostalert.net",
		"http://localhost:5180",
		"http://localhost:5181",
	];
	private readonly TableClient _tableClient =
		azureClientFactory.CreateClient("restricteddomainTableClient");

	[Function("RestrictedEmailDomains")]
	public async Task<IActionResult> Run(
		[HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "restricted-email-domains")]
		HttpRequest request)
	{
		var domains = new HashSet<string>(StringComparer.Ordinal);
		try
		{
			await foreach (var entity in _tableClient.QueryAsync<RestrictedEmailDomainEntity>(
				filter: entity => entity.PartitionKey == "restricted",
				cancellationToken: request.HttpContext.RequestAborted))
			{
				if (Frosto.Entities.RestrictedEmailDomains.TryNormalizeDomain(
					entity.domain ?? entity.RowKey,
					out var domain))
				{
					domains.Add(domain);
				}
			}
		}
		catch (RequestFailedException ex) when (ex.Status == StatusCodes.Status404NotFound)
		{
		}

		var origin = request.Headers.Origin.ToString();
		if (AllowedOrigins.Contains(origin))
		{
			request.HttpContext.Response.Headers.AccessControlAllowOrigin = origin;
			request.HttpContext.Response.Headers.Vary = "Origin";
		}
		request.HttpContext.Response.Headers.CacheControl = "no-store";
		return new OkObjectResult(new { domains = domains.Order(StringComparer.Ordinal) });
	}
}
