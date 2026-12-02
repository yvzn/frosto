using admin.Models;
using Azure;
using Azure.Data.Tables;
using Frosto.Entities;
using Microsoft.Extensions.Azure;

namespace admin.Services;

public class RestrictedEmailDomainService(IAzureClientFactory<TableClient> azureClientFactory)
{
	private readonly TableClient _tableClient = azureClientFactory.CreateClient("restricteddomainTableClient");

	public async Task<IList<RestrictedEmailDomain>> GetAsync(CancellationToken cancellationToken)
	{
		var domainEntities = new List<RestrictedEmailDomainEntity>();
		try
		{
			domainEntities = await RestrictedEmailDomains.ReadEntriesAsync(
				_tableClient,
				cancellationToken);
		}
		catch (RequestFailedException ex) when (ex.Status == 404)
		{
			return [];
		}

		return [.. domainEntities
			.Select(entity => new RestrictedEmailDomain
			{
				Domain = entity.domain!,
				Reason = entity.reason ?? string.Empty,
				StartedAt = entity.startedAt ?? entity.Timestamp ?? DateTimeOffset.MinValue,
				ReviewAt = entity.reviewAt ?? DateTimeOffset.MinValue,
			})];
	}

	public async Task<string?> AddAsync(
		string value,
		string reason,
		DateOnly reviewDate,
		CancellationToken cancellationToken)
	{
		if (!RestrictedEmailDomains.TryNormalizeDomain(value, out var domain) ||
			string.IsNullOrWhiteSpace(reason) ||
			reviewDate == default ||
			reviewDate < DateOnly.FromDateTime(DateTime.UtcNow))
		{
			return null;
		}

		await _tableClient.CreateIfNotExistsAsync(cancellationToken);
		var startedAt = DateTimeOffset.UtcNow;
		try
		{
			var existing = await _tableClient.GetEntityAsync<RestrictedEmailDomainEntity>(
				RestrictedEmailDomains.PartitionKey,
				domain,
				cancellationToken: cancellationToken);
			startedAt = existing.Value.startedAt
				?? existing.Value.Timestamp
				?? startedAt;
		}
		catch (RequestFailedException ex) when (ex.Status == 404)
		{
		}

		var entity = new RestrictedEmailDomainEntity
		{
			PartitionKey = RestrictedEmailDomains.PartitionKey,
			RowKey = domain,
			domain = domain,
			reason = reason.Trim(),
			startedAt = startedAt,
			reviewAt = new DateTimeOffset(reviewDate.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero),
		};
		await _tableClient.UpsertEntityAsync(entity, TableUpdateMode.Replace, cancellationToken);
		return domain;
	}

	public async Task<string?> UnblockAsync(string value, bool reviewed, CancellationToken cancellationToken)
	{
		if (!reviewed || !RestrictedEmailDomains.TryNormalizeDomain(value, out var domain))
		{
			return null;
		}

		await _tableClient.DeleteEntityAsync(
			RestrictedEmailDomains.PartitionKey,
			domain,
			cancellationToken: cancellationToken);
		return domain;
	}
}
