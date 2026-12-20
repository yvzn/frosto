using Azure;
using Azure.Data.Tables;
using mobile_api.Models;
using mobile_api.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Azure;

namespace mobile_api;

/// <summary>Function names start with "Me": they go through <see cref="DeviceAuthentication"/>.</summary>
public class Account(IAzureClientFactory<TableClient> azureClientFactory)
{
	public const string UnsubscribeOrigin = "app";
	private const int MaxReasonLength = 500;

	private readonly TableClient deviceEntities = azureClientFactory.CreateClient($"{TableNames.Device}TableClient");
	private readonly TableClient authCodeEntities = azureClientFactory.CreateClient($"{TableNames.AuthCode}TableClient");
	private readonly TableClient appUserEntities = azureClientFactory.CreateClient($"{TableNames.AppUser}TableClient");
	private readonly TableClient unsubscribeEntities = azureClientFactory.CreateClient($"{TableNames.Unsubscribe}TableClient");

	/// <summary>
	/// Account deletion (spec 3.6): push stops right away, email alerts once the admin has processed the unsubscribe
	/// request, as for a website unsubscription.
	/// </summary>
	[Function("MeDelete")]
	public async Task<IActionResult> DeleteAsync(
		[HttpTrigger(AuthorizationLevel.Anonymous, "delete", Route = ApiRoutes.V1 + "me")]
		HttpRequest request,
		FunctionContext context,
		CancellationToken cancellationToken)
	{
		// The body is optional: no body, or a body without reason, is fine
		var body = request.ContentLength is > 0 ? await Auth.ReadBodyAsync<DeleteAccountRequest>(request, cancellationToken) : null;
		return await DeleteAsync(context.GetDevice(), body?.reason, cancellationToken);
	}

	internal async Task<IActionResult> DeleteAsync(DeviceEntity device, string? reason, CancellationToken cancellationToken)
	{
		var email = device.PartitionKey;
		var now = DateTimeOffset.UtcNow;

		// The request for the admin first: if a later step fails, the app retries and the devices are still there
		await unsubscribeEntities.AddEntityAsync(new UnsubscribeEntity
		{
			PartitionKey = nameof(UnsubscribeEntity),
			RowKey = Guid.NewGuid().ToString(),
			email = email,
			reason = TrimReason(reason),
			origin = UnsubscribeOrigin,
			lang = Lang.Normalize(device.lang),
		}, cancellationToken);

		// Marker kept until the admin processes the request: no push, and no email fallback for push-only users
		await appUserEntities.UpsertEntityAsync(new AppUserEntity
		{
			PartitionKey = email,
			RowKey = AppUserEntity.RowKeyValue,
			deletionRequestedAt = now,
		}, TableUpdateMode.Merge, cancellationToken);

		var codePartitionKey = AuthCodeEntity.PartitionKeyFor(email);
		await DeleteAllAsync(authCodeEntities, authCodeEntities.QueryAsync<AuthCodeEntity>(
			c => c.PartitionKey == codePartitionKey, select: ["PartitionKey", "RowKey"], cancellationToken: cancellationToken), cancellationToken);

		// Every phone of the user: their sessions are rejected from now on
		await DeleteAllAsync(deviceEntities, deviceEntities.QueryAsync<DeviceEntity>(
			d => d.PartitionKey == email, select: ["PartitionKey", "RowKey"], cancellationToken: cancellationToken), cancellationToken);

		return new NoContentResult();
	}

	internal static string? TrimReason(string? reason)
	{
		if (string.IsNullOrWhiteSpace(reason))
		{
			return null;
		}
		var trimmed = reason.Trim();
		return trimmed.Length > MaxReasonLength ? trimmed[..MaxReasonLength] : trimmed;
	}

	private static async Task DeleteAllAsync<T>(TableClient tableClient, AsyncPageable<T> entities, CancellationToken cancellationToken)
		where T : ITableEntity
	{
		await foreach (var entity in entities)
		{
			try
			{
				await tableClient.DeleteEntityAsync(entity.PartitionKey, entity.RowKey, ETag.All, cancellationToken);
			}
			catch (RequestFailedException ex) when (ex.Status == 404)
			{
				// already deleted
			}
		}
	}
}
