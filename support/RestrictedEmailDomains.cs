using Azure;
using Azure.Data.Tables;
using Frosto.Entities;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Azure;

namespace support;

public class RestrictedEmailDomainsFunction(IAzureClientFactory<TableClient> azureClientFactory)
{
	private readonly TableClient _tableClient =
		azureClientFactory.CreateClient("restricteddomainTableClient");

	[Function("RestrictedEmailDomains")]
	public async Task<IActionResult> Run(
		[HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "restricted-email-domains")]
		HttpRequest request)
	{
		IReadOnlySet<string> domains = new HashSet<string>(StringComparer.Ordinal);
		try
		{
			domains = await RestrictedEmailDomains.ReadAsync(
				_tableClient,
				request.HttpContext.RequestAborted);
		}
		catch (RequestFailedException ex) when (ex.Status == StatusCodes.Status404NotFound)
		{
		}

		request.HttpContext.Response.Headers.CacheControl = "no-store";
		return new OkObjectResult(new { domains = domains.Order(StringComparer.Ordinal) });
	}
}
