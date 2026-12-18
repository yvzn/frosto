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

/// <summary>
/// Sends frost alerts to the phones of the users (mobile app), in addition to the mails.
/// Never throws: a push failure must not prevent the mails.
/// Logs never contain emails or the ids used to reach the phones.
/// </summary>
public sealed class PushSender
{
	public const string HttpClientName = "fcm";

	/// <summary>The app registers its device again every month: no news for longer means it is not used anymore.</summary>
	internal static readonly TimeSpan ActivePeriod = TimeSpan.FromDays(60);

	private readonly Func<string, Task<IReadOnlyList<DeviceEntity>>> readDevices;
	private readonly Func<DeviceEntity, Task> deleteDevice;
	private readonly Func<PushMessage, Task<PushResult>> send;
	private readonly ILogger<PushSender> logger;

	public PushSender(
		IAzureClientFactory<TableClient> azureClientFactory,
		IHttpClientFactory httpClientFactory,
		ILogger<PushSender> logger)
	{
		var deviceTableClient = azureClientFactory.CreateClient($"{TableNames.Device}TableClient");

		// Created on first use: without a valid key, only the push fails and not the whole app
		var fcmClient = new Lazy<FcmClient>(() => new FcmClient(
			() => httpClientFactory.CreateClient(HttpClientName),
			FcmServiceAccountKey.FromEnvironment(),
			AppSettings.FcmApiUrl));

		readDevices = email => ReadDevicesAsync(deviceTableClient, email);
		deleteDevice = device => DeleteDeviceAsync(deviceTableClient, device);
		send = message => fcmClient.Value.SendAsync(message);
		this.logger = logger;
	}

	internal PushSender(
		Func<string, Task<IReadOnlyList<DeviceEntity>>> readDevices,
		Func<DeviceEntity, Task> deleteDevice,
		Func<PushMessage, Task<PushResult>> send,
		ILogger<PushSender> logger)
	{
		this.readDevices = readDevices;
		this.deleteDevice = deleteDevice;
		this.send = send;
		this.logger = logger;
	}

	/// <summary>Devices of the users that can receive a push. Empty when they cannot be read.</summary>
	public async Task<IReadOnlyList<DeviceEntity>> GetActiveDevicesAsync(IEnumerable<string> users, DateTimeOffset utcNow)
	{
		try
		{
			var devices = await Task.WhenAll(users.Select(EmailAddress.Normalize).Distinct().Select(readDevices));
			return [.. devices.SelectMany(d => d).Where(device => IsActive(device, utcNow))];
		}
		catch (Exception ex)
		{
			logger.LogError(ex, "Failed to read the devices to notify");
			return [];
		}
	}

	internal static bool IsActive(DeviceEntity device, DateTimeOffset utcNow)
		=> !string.IsNullOrWhiteSpace(device.fcmToken) && device.lastSeen >= utcNow - ActivePeriod;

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
