using admin.Models;
using Azure.Data.Tables;
using Microsoft.Extensions.Azure;

namespace admin.Services;

public class UnsubscribeRequestService(IAzureClientFactory<TableClient> azureClientFactory)
{
	private readonly TableClient _unsubscribeTableClient = azureClientFactory.CreateClient("unsubscribeTableClient");

	public async Task<IList<Unsubscribe>> GetUnsubscribeRequestsAsync(CancellationToken cancellationToken)
	{
		var result = new List<Unsubscribe>();

		await foreach (var entity in _unsubscribeTableClient.QueryAsync<UnsubscribeEntity>(_ => true, cancellationToken: cancellationToken))
		{
			result.Add(EntityToModel(entity));
		}

		return result;
	}

	public async Task<Unsubscribe?> GetUnsubscribeRequestByIdAsync(string id, CancellationToken cancellationToken)
	{
		var (partitionKey, rowKey) = id.ToKeys();

		var response = await _unsubscribeTableClient.GetEntityAsync<UnsubscribeEntity>(partitionKey, rowKey, cancellationToken: cancellationToken);
		if (response.HasValue) {
			return EntityToModel(response.Value);
		}

		return default;
	}

	public async Task DeleteUnsubscribeRequestAsync(string id, CancellationToken cancellationToken)
	{
		var (partitionKey, rowKey) = id.ToKeys();

		await _unsubscribeTableClient.DeleteEntityAsync(partitionKey, rowKey, cancellationToken: cancellationToken);
	}

	private static Unsubscribe EntityToModel(UnsubscribeEntity entity)
	{
		return new()
		{
			user = entity.user ?? "",
			email = entity.email ?? "",
			locid = entity.locid ?? "",
			all = entity.all ?? "",
			reason = entity.reason ?? "",
			origin = entity.origin ?? "",
			lang = entity.lang ?? "",
			PartitionKey = entity.PartitionKey ?? "",
			RowKey = entity.RowKey ?? "",
			Timestamp = entity.Timestamp,
		};
	}
}
