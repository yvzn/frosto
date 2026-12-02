using admin.Models;
using Azure;
using Azure.Data.Tables;
using Frosto.Entities;
using Microsoft.Extensions.Azure;

namespace admin.Services;

public class RestrictedEmailDomainService(IAzureClientFactory<TableClient> azureClientFactory)
{
	private const string Partition = "restricted";
	private readonly TableClient _tableClient = azureClientFactory.CreateClient("restricteddomainTableClient");

	public async Task<IList<RestrictedEmailDomain>> GetAsync(CancellationToken cancellationToken)
	{
		var domains = new List<RestrictedEmailDomain>();
		try
		{
			await foreach (var entity in _tableClient.QueryAsync<RestrictedEmailDomainEntity>(
				filter: entity => entity.PartitionKey == Partition,
				cancellationToken: cancellationToken))
			{
				if (!RestrictedEmailDomains.TryNormalizeDomain(entity.domain ?? entity.RowKey, out var domain))
				{
					continue;
				}

				domains.Add(new RestrictedEmailDomain
				{
					Domain = domain,
					Reason = entity.reason ?? string.Empty,
					StartedAt = entity.startedAt ?? entity.Timestamp ?? DateTimeOffset.MinValue,
					ReviewAt = entity.reviewAt ?? DateTimeOffset.MinValue,
				});
			}
		}
		catch (RequestFailedException ex) when (ex.Status == 404)
		{
			return domains;
		}

		return domains;
	}

	public async Task<bool> AddAsync(
		string value,
		string reason,
		DateOnly reviewDate,
		CancellationToken cancellationToken)
	{
		if (!RestrictedEmailDomains.TryNormalizeDomain(value, out var domain) ||
			string.IsNullOrWhiteSpace(reason) ||
			reviewDate == default)
		{
			return false;
		}

		await _tableClient.CreateIfNotExistsAsync(cancellationToken);
		var entity = new RestrictedEmailDomainEntity
		{
			PartitionKey = Partition,
			RowKey = domain,
			domain = domain,
			reason = reason.Trim(),
			startedAt = DateTimeOffset.UtcNow,
			reviewAt = new DateTimeOffset(reviewDate.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero),
		};
		await _tableClient.UpsertEntityAsync(entity, TableUpdateMode.Replace, cancellationToken);
		return true;
	}

	public async Task<bool> UnblockAsync(string value, bool reviewed, CancellationToken cancellationToken)
	{
		if (!reviewed || !RestrictedEmailDomains.TryNormalizeDomain(value, out var domain))
		{
			return false;
		}

		await _tableClient.DeleteEntityAsync(Partition, domain, cancellationToken: cancellationToken);
		return true;
	}
}
