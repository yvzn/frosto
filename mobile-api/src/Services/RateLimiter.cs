using System.Globalization;
using Azure;
using Azure.Data.Tables;
using Microsoft.Extensions.Azure;

namespace mobile_api.Services;

public class RateLimiter(IAzureClientFactory<TableClient> azureClientFactory)
{
	private const int MaxConcurrencyRetries = 5;

	private readonly TableClient rateLimitEntities = azureClientFactory.CreateClient($"{TableNames.RateLimit}TableClient");

	public static string EmailKey(string normalizedEmail) => $"email:{Secrets.Hash(normalizedEmail)}";

	public static string SignUpKey(string normalizedEmail) => $"signup:{Secrets.Hash(normalizedEmail)}";

	/// <summary>The IP address is never stored in clear: see <see cref="IpHashKey"/>.</summary>
	public static string IpKey(string ip) => IpKey(ip, IpHashKey.FromEnvironment());

	internal static string IpKey(string ip, byte[] hashKey) => $"ip:{Secrets.Hash(ip, hashKey)}";

	/// <summary>Hourly window, UTC, e.g. 2026120114.</summary>
	public static string Window(DateTimeOffset now) => now.UtcDateTime.ToString("yyyyMMddHH", CultureInfo.InvariantCulture);

	public static TimeSpan UntilNextWindow(DateTimeOffset now)
	{
		var utc = now.UtcDateTime;
		var windowStart = new DateTime(utc.Year, utc.Month, utc.Day, utc.Hour, 0, 0, DateTimeKind.Utc);
		return windowStart.AddHours(1) - utc;
	}

	/// <summary>
	/// Counts one request for <paramref name="key"/> in the current window.
	/// Returns null when allowed, or the time to wait when the limit is reached.
	/// </summary>
	public async Task<TimeSpan?> HitAsync(string key, int limit, CancellationToken cancellationToken)
	{
		var now = DateTimeOffset.UtcNow;
		var window = Window(now);

		for (var attempt = 0; attempt < MaxConcurrencyRetries; attempt++)
		{
			try
			{
				var existing = await rateLimitEntities.GetEntityIfExistsAsync<RateLimitEntity>(key, window, cancellationToken: cancellationToken);
				if (!existing.HasValue || existing.Value is null)
				{
					await rateLimitEntities.AddEntityAsync(new RateLimitEntity { PartitionKey = key, RowKey = window, count = 1 }, cancellationToken);
					return null;
				}

				var entity = existing.Value;
				if (entity.count >= limit)
				{
					return UntilNextWindow(now);
				}

				entity.count++;
				await rateLimitEntities.UpdateEntityAsync(entity, entity.ETag, TableUpdateMode.Replace, cancellationToken);
				return null;
			}
			catch (RequestFailedException ex) when (ex.Status is 409 or 412)
			{
				// Concurrent request on the same counter: read it again
			}
		}

		// Heavy contention on a single counter is itself suspicious
		return UntilNextWindow(now);
	}
}
