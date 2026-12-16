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
public class Device(IAzureClientFactory<TableClient> azureClientFactory)
{
	private const int MaxFcmTokenLength = 4096;
	private const int MaxAppVersionLength = 50;

	private readonly TableClient deviceEntities = azureClientFactory.CreateClient($"{TableNames.Device}TableClient");

	/// <summary>Registers the FCM token. Idempotent: called after verification, on token refresh and by the monthly job.</summary>
	[Function("MePutDevice")]
	public async Task<IActionResult> PutAsync(
		[HttpTrigger(AuthorizationLevel.Anonymous, "put", Route = ApiRoutes.V1 + "me/device")]
		HttpRequest request,
		FunctionContext context,
		CancellationToken cancellationToken)
	{
		var body = await Auth.ReadBodyAsync<PutDeviceRequest>(request, cancellationToken);
		if (body is null
			|| string.IsNullOrWhiteSpace(body.fcmToken)
			|| body.fcmToken.Length > MaxFcmTokenLength
			|| body.appVersion?.Length > MaxAppVersionLength)
		{
			return Problem.BadRequest();
		}

		var device = context.GetDevice();
		device.fcmToken = body.fcmToken.Trim();
		device.lang = Lang.Normalize(body.lang);
		device.appVersion = body.appVersion?.Trim();
		device.lastSeen = DateTimeOffset.UtcNow;

		try
		{
			await deviceEntities.UpdateEntityAsync(device, ETag.All, TableUpdateMode.Replace, cancellationToken);
		}
		catch (RequestFailedException ex) when (ex.Status == 404)
		{
			// logged out or deleted meanwhile
			return Problem.Result(StatusCodes.Status401Unauthorized, "Unauthorized");
		}

		return new NoContentResult();
	}

	/// <summary>Logout on this phone.</summary>
	[Function("MeDeleteDevice")]
	public async Task<IActionResult> DeleteAsync(
		[HttpTrigger(AuthorizationLevel.Anonymous, "delete", Route = ApiRoutes.V1 + "me/device")]
		HttpRequest request,
		FunctionContext context,
		CancellationToken cancellationToken)
	{
		var device = context.GetDevice();
		await deviceEntities.DeleteEntityAsync(device.PartitionKey, device.RowKey, ETag.All, cancellationToken);
		return new NoContentResult();
	}
}
