using admin.Models;
using Azure;
using Azure.Data.Tables;
using Frosto.Entities;
using Microsoft.Extensions.Azure;

namespace admin.Services;

/// <summary>Read-only view of the mobile app devices and accounts (tables written by mobile-api and batch).</summary>
public class DeviceService(IAzureClientFactory<TableClient> azureClientFactory)
{
	internal const int ShortInstallIdLength = 8;
	internal const string Unknown = "(unknown)";

	// fcmToken is read only to compute the status: it never leaves this service
	private static readonly string[] Columns = ["PartitionKey", "RowKey", "fcmToken", "lang", "appVersion", "createdAt", "lastSeen"];

	private static readonly string[] AppUserColumns = ["PartitionKey", "RowKey", "channels", "createdAt", "deviceLostMailAt", "deletionRequestedAt"];

	private readonly TableClient _tableClient = azureClientFactory.CreateClient($"{TableNames.Device}TableClient");
	private readonly TableClient _appUserTableClient = azureClientFactory.CreateClient($"{TableNames.AppUser}TableClient");

	/// <summary>Null for website users, who never signed in to the app.</summary>
	public async Task<AppUser?> GetAppUserAsync(string email, CancellationToken cancellationToken)
	{
		var normalizedEmail = EmailAddress.Normalize(email);
		if (normalizedEmail.Length == 0)
		{
			return null;
		}

		try
		{
			var response = await _appUserTableClient.GetEntityIfExistsAsync<AppUserEntity>(
				normalizedEmail, AppUserEntity.RowKeyValue, AppUserColumns, cancellationToken);
			return response.HasValue && response.Value is { } entity
				? new AppUser(entity.channels, entity.createdAt, entity.deviceLostMailAt, entity.deletionRequestedAt)
				: null;
		}
		catch (RequestFailedException ex) when (ex.Status == 404)
		{
			// The table is created by mobile-api: no table, no app user
			return null;
		}
	}

	public async Task<IList<Device>> GetByEmailAsync(string email, DateTimeOffset utcNow, CancellationToken cancellationToken)
	{
		var normalizedEmail = EmailAddress.Normalize(email);
		if (normalizedEmail.Length == 0)
		{
			return [];
		}

		var devices = await QueryAsync(d => d.PartitionKey == normalizedEmail, utcNow, cancellationToken);
		return [.. devices.OrderByDescending(device => device.LastSeen)];
	}

	/// <summary>All devices, most recently seen first.</summary>
	public async Task<IList<Device>> GetAllAsync(DateTimeOffset utcNow, CancellationToken cancellationToken)
	{
		var devices = await QueryAsync(_ => true, utcNow, cancellationToken);
		return [.. devices.OrderByDescending(device => device.LastSeen).ThenBy(device => device.Email, StringComparer.Ordinal)];
	}

	public static DeviceSummary Summarize(IEnumerable<Device> devices)
	{
		var list = devices.ToList();
		return new DeviceSummary(
			list.Count,
			[.. Enum.GetValues<DeviceStatus>().Select(status => KeyValuePair.Create(status, list.Count(device => device.Status == status)))],
			CountBy(list, device => device.AppVersion),
			CountBy(list, device => device.Lang));
	}

	internal static string Shorten(string installId)
		=> installId.Length <= ShortInstallIdLength ? installId : installId[..ShortInstallIdLength] + "…";

	private static List<KeyValuePair<string, int>> CountBy(IEnumerable<Device> devices, Func<Device, string?> key)
		=> [.. devices
			.GroupBy(device => string.IsNullOrWhiteSpace(key(device)) ? Unknown : key(device)!.Trim())
			.Select(group => KeyValuePair.Create(group.Key, group.Count()))
			.OrderByDescending(pair => pair.Value)
			.ThenBy(pair => pair.Key, StringComparer.Ordinal)];

	private async Task<List<Device>> QueryAsync(
		System.Linq.Expressions.Expression<Func<DeviceEntity, bool>> filter,
		DateTimeOffset utcNow,
		CancellationToken cancellationToken)
	{
		var devices = new List<Device>();
		try
		{
			await foreach (var entity in _tableClient.QueryAsync(filter, select: Columns, cancellationToken: cancellationToken))
			{
				devices.Add(new Device(
					entity.PartitionKey,
					Shorten(entity.RowKey),
					entity.lang,
					entity.appVersion,
					entity.createdAt,
					entity.lastSeen,
					entity.GetStatus(utcNow)));
			}
		}
		catch (RequestFailedException ex) when (ex.Status == 404)
		{
			// The table is created by mobile-api: no table, no device
		}
		return devices;
	}
}
