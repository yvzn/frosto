using Azure.Data.Tables;
using Microsoft.AspNetCore.Http;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Middleware;
using Microsoft.Extensions.Azure;

namespace mobile_api.Services;

/// <summary>
/// Authenticates <c>Authorization: Bearer &lt;deviceToken&gt;</c> for the <c>/me</c> functions (names starting with "Me"):
/// hashes the token, looks it up in <c>device</c> and stores the device in the function context. Unknown token: 401.
/// </summary>
internal class DeviceAuthentication(IAzureClientFactory<TableClient> azureClientFactory) : IFunctionsWorkerMiddleware
{
	public const string FunctionNamePrefix = "Me";
	private const string DeviceItemKey = "device";
	private const string BearerPrefix = "Bearer ";

	private readonly TableClient deviceEntities = azureClientFactory.CreateClient($"{TableNames.Device}TableClient");

	public static bool AppliesTo(FunctionContext context)
		=> context.FunctionDefinition.Name.StartsWith(FunctionNamePrefix, StringComparison.Ordinal);

	public async Task Invoke(FunctionContext context, FunctionExecutionDelegate next)
	{
		var httpContext = context.GetHttpContext()
			?? throw new InvalidOperationException($"{nameof(DeviceAuthentication)} only applies to HTTP functions");

		var token = ReadBearerToken(httpContext.Request.Headers.Authorization.ToString());
		var device = token is null ? null : await FindDeviceAsync(Secrets.Hash(token), context.CancellationToken);

		if (device is null)
		{
			httpContext.Response.StatusCode = StatusCodes.Status401Unauthorized;
			httpContext.Response.Headers.WWWAuthenticate = "Bearer";
			await httpContext.Response.WriteAsJsonAsync(
				Problem.Details(StatusCodes.Status401Unauthorized, "Unauthorized"),
				options: null,
				contentType: Problem.ContentType,
				cancellationToken: context.CancellationToken);
			return;
		}

		context.Items[DeviceItemKey] = device;
		await next(context);
	}

	/// <summary>The authenticated device: PartitionKey is the normalized email, RowKey the install id.</summary>
	public static DeviceEntity GetDevice(FunctionContext context)
		=> context.Items.TryGetValue(DeviceItemKey, out var device) && device is DeviceEntity entity
			? entity
			: throw new InvalidOperationException("No authenticated device: function name must start with " + FunctionNamePrefix);

	internal static string? ReadBearerToken(string? authorization)
	{
		if (authorization is null || !authorization.StartsWith(BearerPrefix, StringComparison.OrdinalIgnoreCase))
		{
			return null;
		}

		var token = authorization[BearerPrefix.Length..].Trim();
		return token.Length is > 0 and <= 128 ? token : null;
	}

	// device is partitioned by email (batch reads it by email): finding a token is a table scan.
	// Add a devicetoken index table (PK = token hash) if this becomes too slow.
	private async Task<DeviceEntity?> FindDeviceAsync(string tokenHash, CancellationToken cancellationToken)
	{
		await foreach (var device in deviceEntities.QueryAsync<DeviceEntity>(d => d.tokenHash == tokenHash, maxPerPage: 1, cancellationToken: cancellationToken))
		{
			return device;
		}
		return null;
	}
}

internal static class FunctionContextExtensions
{
	public static DeviceEntity GetDevice(this FunctionContext context) => DeviceAuthentication.GetDevice(context);
}
