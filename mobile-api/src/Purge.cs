using Azure;
using Azure.Data.Tables;
using mobile_api.Services;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Azure;
using Microsoft.Extensions.Logging;

namespace mobile_api;

/// <summary>Daily cleanup: expired codes, old rate limit counters, devices not seen for 270 days.</summary>
public class Purge(IAzureClientFactory<TableClient> azureClientFactory, ILogger<Purge> logger)
{
	private readonly TableClient authCodeEntities = azureClientFactory.CreateClient($"{TableNames.AuthCode}TableClient");
	private readonly TableClient rateLimitEntities = azureClientFactory.CreateClient($"{TableNames.RateLimit}TableClient");
	private readonly TableClient deviceEntities = azureClientFactory.CreateClient($"{TableNames.Device}TableClient");

	[Function("Purge")]
	public async Task RunAsync(
		[TimerTrigger("0 30 3 * * *")] TimerInfo timer,
		CancellationToken cancellationToken)
	{
		var now = DateTimeOffset.UtcNow;

		var codes = await DeleteAsync(authCodeEntities, authCodeEntities.QueryAsync<AuthCodeEntity>(
			c => c.expiresAt < now, select: ["PartitionKey", "RowKey"], cancellationToken: cancellationToken), cancellationToken);

		var counterLimit = now.AddDays(-1);
		var counters = await DeleteAsync(rateLimitEntities, rateLimitEntities.QueryAsync<RateLimitEntity>(
			r => r.Timestamp < counterLimit, select: ["PartitionKey", "RowKey"], cancellationToken: cancellationToken), cancellationToken);

		var deviceLimit = now.Subtract(AppSettings.DeviceRetention);
		var devices = await DeleteAsync(deviceEntities, deviceEntities.QueryAsync<DeviceEntity>(
			d => d.lastSeen < deviceLimit, select: ["PartitionKey", "RowKey"], cancellationToken: cancellationToken), cancellationToken);

		logger.LogInformation("Purged {Codes} codes, {Counters} rate limit counters, {Devices} devices", codes, counters, devices);
	}

	private static async Task<int> DeleteAsync<T>(TableClient tableClient, AsyncPageable<T> entities, CancellationToken cancellationToken)
		where T : ITableEntity
	{
		var count = 0;
		await foreach (var entity in entities)
		{
			try
			{
				await tableClient.DeleteEntityAsync(entity.PartitionKey, entity.RowKey, ETag.All, cancellationToken);
				count++;
			}
			catch (RequestFailedException ex) when (ex.Status == 404)
			{
				// already deleted
			}
		}
		return count;
	}
}
