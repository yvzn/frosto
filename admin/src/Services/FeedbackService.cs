using admin.Models;
using Azure.Data.Tables;
using Frosto.Entities;
using Microsoft.Extensions.Azure;

namespace admin.Services;

public class FeedbackService(IAzureClientFactory<TableClient> azureClientFactory)
{
	private readonly TableClient _feedbackTableClient = azureClientFactory.CreateClient("feedbackTableClient");

	public async Task<IList<Feedback>> GetFeedbackAsync(CancellationToken cancellationToken)
	{
		var result = new List<Feedback>();
		await foreach (var entity in _feedbackTableClient.QueryAsync<FeedbackEntity>(_ => true, cancellationToken: cancellationToken))
			result.Add(Map(entity));
		return result;
	}

	public async Task UpdateAsync(string id, string action, bool needsReply, bool saveIdea, CancellationToken cancellationToken)
	{
		var (partitionKey, rowKey) = id.ToKeys();
		var entity = (await _feedbackTableClient.GetEntityAsync<FeedbackEntity>(partitionKey, rowKey, cancellationToken: cancellationToken)).Value;
		var feedback = Map(entity);
		feedback.Apply(action, needsReply, saveIdea);
		var submittedAt = feedback.SubmittedAt ?? throw new InvalidOperationException("The feedback submission date is unavailable.");
		var update = new TableEntity(partitionKey, rowKey)
		{
			["submittedAt"] = submittedAt,
			["triageStatus"] = feedback.Triaged ? "triaged" : "new",
			["replyStatus"] = feedback.Reply.ToString(),
			["ideaStatus"] = feedback.Idea.ToString(),
			["archived"] = feedback.Archived,
		};
		await _feedbackTableClient.UpdateEntityAsync(update, entity.ETag, TableUpdateMode.Merge, cancellationToken);
	}

	public async Task<Feedback> DeleteAsync(string id, CancellationToken cancellationToken)
	{
		var (partitionKey, rowKey) = id.ToKeys();
		var entity = (await _feedbackTableClient.GetEntityAsync<FeedbackEntity>(partitionKey, rowKey, cancellationToken: cancellationToken)).Value;
		var feedback = Map(entity);
		await _feedbackTableClient.DeleteEntityAsync(partitionKey, rowKey, entity.ETag, cancellationToken);
		return feedback;
	}

	public async Task RestoreAsync(Feedback feedback, CancellationToken cancellationToken)
	{
		var (partitionKey, rowKey) = feedback.Id.ToKeys();
		if (string.IsNullOrEmpty(partitionKey) || string.IsNullOrEmpty(rowKey))
			throw new InvalidOperationException("The feedback identifier is invalid.");

		var retainEmail = feedback.SubmittedAt is { } submittedAt && submittedAt >= DateTimeOffset.UtcNow.AddDays(-30);
		var entity = new FeedbackEntity
		{
			PartitionKey = partitionKey,
			RowKey = rowKey,
			sentiment = feedback.Sentiment,
			text = feedback.Text,
			email = retainEmail ? feedback.Email : null,
			consent = feedback.Consent,
			lang = feedback.Language,
			source = feedback.Source,
			locationPartitionKey = feedback.LocationPartitionKey,
			locationRowKey = feedback.LocationRowKey,
			duration = feedback.Duration,
			submittedAt = feedback.SubmittedAt,
			triageStatus = feedback.Triaged ? "triaged" : "new",
			replyStatus = feedback.Reply.ToString(),
			ideaStatus = feedback.Idea.ToString(),
			archived = feedback.Archived,
		};
		await _feedbackTableClient.AddEntityAsync(entity, cancellationToken);
	}

	private static Feedback Map(FeedbackEntity entity)
	{
		var triaged = entity.triageStatus switch
		{
			null or "new" => false,
			"triaged" => true,
			_ => throw new InvalidOperationException($"Unknown feedback triage status: {entity.triageStatus}"),
		};
		return new Feedback
		{
			Sentiment = entity.sentiment ?? "",
			Text = entity.text ?? "",
			Email = entity.email ?? "",
			Consent = entity.consent,
			Language = entity.lang ?? "",
			Source = entity.source ?? "",
			LocationPartitionKey = entity.locationPartitionKey ?? "",
			LocationRowKey = entity.locationRowKey ?? "",
			Duration = entity.duration,
			SubmittedAt = entity.submittedAt ?? entity.Timestamp,
			Triaged = triaged,
			Reply = ParseState<ReplyState>(entity.replyStatus),
			Idea = ParseState<IdeaState>(entity.ideaStatus),
			Archived = entity.archived ?? string.IsNullOrWhiteSpace(entity.text),
			PartitionKey = entity.PartitionKey,
			RowKey = entity.RowKey,
			Timestamp = entity.Timestamp,
		};
	}

	private static T ParseState<T>(string? value) where T : struct, Enum =>
		value is null ? default :
		Enum.TryParse<T>(value, out var state) && Enum.IsDefined(state)
			? state
			: throw new InvalidOperationException($"Unknown {typeof(T).Name}: {value}");
}
