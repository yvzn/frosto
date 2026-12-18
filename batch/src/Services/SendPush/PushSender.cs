using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Azure;
using Azure.Data.Tables;
using Frosto.PushNotifications;
using Microsoft.Extensions.Azure;
using Microsoft.Extensions.Logging;

namespace batch.Services.SendPush;

/// <summary>Mobile app state of one user of a location. Without app user row, a website user: mails only.</summary>
public sealed record AppRecipient(string Email, AppUserEntity? AppUser, IReadOnlyList<DeviceEntity> ActiveDevices)
{
	public AlertDelivery Delivery => AppUserEntity.GetDelivery(AppUser?.channels, ActiveDevices.Count > 0, AppUser?.deletionRequestedAt is not null);

	/// <summary>Devices that get the push: none once the account deletion is requested (spec 3.6).</summary>
	public IReadOnlyList<DeviceEntity> PushedDevices => Delivery is AlertDelivery.Push or AlertDelivery.EmailAndPush ? ActiveDevices : [];

	/// <summary>Push only and reachable by push (spec 5.1), or push only with account deletion requested (spec 3.6): no mail.</summary>
	public bool SkipsMail => Delivery is AlertDelivery.Push or AlertDelivery.None;

	/// <summary>Push only but no active device left: alerts by mail, and one mail to say so (spec 5.1).</summary>
	public bool NeedsDeviceLostMail => AppUser?.channels == AppUserEntity.ChannelsPush
		&& Delivery == AlertDelivery.Email
		&& AppUser.deviceLostMailAt is null;
}

/// <summary>
/// Sends frost alerts to the phones of the users (mobile app), in addition to the mails or instead of them (push only).
/// Never throws: a push failure must not prevent the mails.
/// Logs never contain emails or the ids used to reach the phones.
/// </summary>
public sealed class PushSender
{
	public const string HttpClientName = "fcm";

	private readonly Func<string, Task<AppUserEntity?>> readAppUser;
	private readonly Func<string, Task<IReadOnlyList<DeviceEntity>>> readDevices;
	private readonly Func<AppUserEntity, DateTimeOffset, Task<bool>> claimDeviceLostMail;
	private readonly Func<DeviceEntity, Task> deleteDevice;
	private readonly Func<PushMessage, Task<PushResult>> send;
	private readonly ILogger<PushSender> logger;

	public PushSender(
		IAzureClientFactory<TableClient> azureClientFactory,
		IHttpClientFactory httpClientFactory,
		ILogger<PushSender> logger)
	{
		var appUserTableClient = azureClientFactory.CreateClient($"{TableNames.AppUser}TableClient");
		var deviceTableClient = azureClientFactory.CreateClient($"{TableNames.Device}TableClient");

		// Created on first use: without a valid key, only the push fails and not the whole app
		var fcmClient = new Lazy<FcmClient>(() => new FcmClient(
			() => httpClientFactory.CreateClient(HttpClientName),
			FcmServiceAccountKey.FromEnvironment(),
			AppSettings.FcmApiUrl));

		readAppUser = email => ReadAppUserAsync(appUserTableClient, email);
		readDevices = email => ReadDevicesAsync(deviceTableClient, email);
		claimDeviceLostMail = (appUser, utcNow) => ClaimDeviceLostMailAsync(appUserTableClient, appUser, utcNow);
		deleteDevice = device => DeleteDeviceAsync(deviceTableClient, device);
		send = message => fcmClient.Value.SendAsync(message);
		this.logger = logger;
	}

	internal PushSender(
		Func<string, Task<AppUserEntity?>> readAppUser,
		Func<string, Task<IReadOnlyList<DeviceEntity>>> readDevices,
		Func<AppUserEntity, DateTimeOffset, Task<bool>> claimDeviceLostMail,
		Func<DeviceEntity, Task> deleteDevice,
		Func<PushMessage, Task<PushResult>> send,
		ILogger<PushSender> logger)
	{
		this.readAppUser = readAppUser;
		this.readDevices = readDevices;
		this.claimDeviceLostMail = claimDeviceLostMail;
		this.deleteDevice = deleteDevice;
		this.send = send;
		this.logger = logger;
	}

	/// <summary>
	/// App user row and active devices of each user, by normalized email.
	/// A user whose rows cannot be read counts as a website user: mails, no push.
	/// </summary>
	public async Task<IReadOnlyList<AppRecipient>> GetRecipientsAsync(IEnumerable<string> users, DateTimeOffset utcNow)
		=> await Task.WhenAll(users.Select(EmailAddress.Normalize).Distinct().Select(email => GetRecipientAsync(email, utcNow)));

	private async Task<AppRecipient> GetRecipientAsync(string email, DateTimeOffset utcNow)
	{
		try
		{
			var appUser = readAppUser(email);
			var devices = readDevices(email);
			return new(email, await appUser, [.. (await devices).Where(device => device.IsActive(utcNow))]);
		}
		catch (Exception ex)
		{
			logger.LogError(ex, "Failed to read the app user and devices to notify");
			return new(email, null, []);
		}
	}

	/// <summary>
	/// Records that the "device lost" mail is sent to this user, before sending it: at most one, even when
	/// several locations of the user are processed at once. False when it is sent already, or cannot be recorded.
	/// </summary>
	public async Task<bool> ClaimDeviceLostMailAsync(AppUserEntity appUser, DateTimeOffset utcNow)
	{
		try
		{
			return await claimDeviceLostMail(appUser, utcNow);
		}
		catch (Exception ex)
		{
			logger.LogError(ex, "Failed to record the device lost mail");
			return false;
		}
	}

	public async Task SendAsync(IReadOnlyCollection<DeviceEntity> devices, List<weather.Forecast> forecasts, LocationEntity location)
		=> await Task.WhenAll(devices.Select(device => SendAsync(device, forecasts, location)));

	private async Task SendAsync(DeviceEntity device, List<weather.Forecast> forecasts, LocationEntity location)
	{
		try
		{
			var result = await send(BuildMessage(device, forecasts, location));
			switch (result.Status)
			{
				case PushStatus.Unregistered:
					await deleteDevice(device);
					logger.LogInformation("Removed unregistered device {InstallId}", device.RowKey);
					break;
				case PushStatus.Failed:
					logger.LogError("Failed to send push for location {LocationId} to device {InstallId}: {Error}", location.RowKey, device.RowKey, result.Error);
					break;
			}
		}
		catch (Exception ex)
		{
			logger.LogError(ex, "Failed to send push for location {LocationId} to device {InstallId}", location.RowKey, device.RowKey);
		}
	}

	/// <summary>In the language of the app on this device, which can differ from the language of the mails.</summary>
	internal static PushMessage BuildMessage(DeviceEntity device, List<weather.Forecast> forecasts, LocationEntity location)
	{
		var english = device.lang == "en";
		return new PushMessage
		{
			Fid = device.fcmToken!,
			Title = new[] { location.city, location.country }.FirstOrDefault(name => !string.IsNullOrWhiteSpace(name))
				?? (english ? "FrostAlert" : "AlerteGelee"),
			Body = english
				? EnglishFormatter.FormatSubject(forecasts, location)
				: FrenchFormatter.FormatSubject(forecasts, location),
			ChannelId = PushChannels.FrostAlerts,
			Tag = location.RowKey,
			Data = new Dictionary<string, string> { ["locationId"] = location.RowKey },
		};
	}

	private static async Task<AppUserEntity?> ReadAppUserAsync(TableClient tableClient, string email)
		=> await RetryStrategy.For.DataAccess.ExecuteAsync(async cancellationToken =>
		{
			try
			{
				var response = await tableClient.GetEntityIfExistsAsync<AppUserEntity>(email, AppUserEntity.RowKeyValue, cancellationToken: cancellationToken);
				return response.HasValue ? response.Value : null;
			}
			catch (RequestFailedException ex) when (ex.Status == 404)
			{
				// The table is created by mobile-api: no table, no app user
				return null;
			}
		});

	private static async Task<bool> ClaimDeviceLostMailAsync(TableClient tableClient, AppUserEntity appUser, DateTimeOffset utcNow)
	{
		try
		{
			// Only this property: the app may change the others meanwhile
			var update = new TableEntity(appUser.PartitionKey, appUser.RowKey) { [nameof(AppUserEntity.deviceLostMailAt)] = utcNow };
			await tableClient.UpdateEntityAsync(update, appUser.ETag, TableUpdateMode.Merge);
			return true;
		}
		catch (RequestFailedException ex) when (ex.Status is 404 or 412)
		{
			// Changed since it was read (another location claimed the mail, or the app changed the user), or deleted
			return false;
		}
	}

	private static async Task<IReadOnlyList<DeviceEntity>> ReadDevicesAsync(TableClient tableClient, string email)
		=> await RetryStrategy.For.DataAccess.ExecuteAsync(async cancellationToken =>
		{
			var devices = new List<DeviceEntity>();
			try
			{
				await foreach (var device in tableClient.QueryAsync<DeviceEntity>(d => d.PartitionKey == email, cancellationToken: cancellationToken))
				{
					devices.Add(device);
				}
			}
			catch (RequestFailedException ex) when (ex.Status == 404)
			{
				// The table is created by mobile-api: no table, no device
			}
			return devices;
		});

	private static async Task DeleteDeviceAsync(TableClient tableClient, DeviceEntity device)
	{
		try
		{
			await tableClient.DeleteEntityAsync(device.PartitionKey, device.RowKey, device.ETag);
		}
		catch (RequestFailedException ex) when (ex.Status is 404 or 412)
		{
			// Already removed, or the app registered again since the device was read: keep it
		}
	}
}
