using Azure.Data.Tables;
using Frosto.Entities;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Azure;
using System;
using System.Threading.Tasks;

namespace batch;

public class PurgeFeedbackEmail(IAzureClientFactory<TableClient> azureClientFactory)
{
	private readonly TableClient feedbackEntities = azureClientFactory.CreateClient("feedbackTableClient");

	[Function("PurgeFeedbackEmail")]
	public async Task RunAsync(
		[TimerTrigger("0 3 * * *")] TimerInfo _)
	{
		var cutoff = DateTimeOffset.UtcNow.AddDays(-30);

		await foreach (var entity in feedbackEntities.QueryAsync<FeedbackEntity>(feedback => feedback.email != null))
		{
			var submittedAt = entity.submittedAt ?? entity.Timestamp;
			if (submittedAt is null || submittedAt >= cutoff)
			{
				continue;
			}
			// Replace a dynamically read entity so removing email preserves unknown columns.
			var current = await feedbackEntities.GetEntityAsync<TableEntity>(entity.PartitionKey, entity.RowKey);
			if (!PrepareForPurge(current.Value, cutoff))
			{
				continue;
			}
			await feedbackEntities.UpdateEntityAsync(current.Value, current.Value.ETag, TableUpdateMode.Replace);
		}
	}

	public static bool PrepareForPurge(TableEntity entity, DateTimeOffset cutoff)
	{
		if (!entity.TryGetValue("email", out var email) || email is null)
			return false;
		var submittedAt = entity.GetDateTimeOffset("submittedAt") ?? entity.Timestamp;
		if (submittedAt is null || submittedAt >= cutoff)
			return false;
		entity["submittedAt"] = submittedAt;
		entity.Remove("email");
		return true;
	}
}
