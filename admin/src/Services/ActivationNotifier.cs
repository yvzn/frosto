using admin.Models;
using Azure;
using Azure.Data.Tables;
using Frosto.Entities;
using Frosto.PushNotifications;
using Microsoft.Extensions.Azure;

namespace admin.Services;

/// <summary>What was sent to the users of a validated location, for the status message.</summary>
public record ActivationResult(int Pushed, int Mailed, int Failed)
{
	public static readonly ActivationResult None = new(0, 0, 0);

	public bool IsEmpty => Pushed + Mailed + Failed == 0;

	public override string ToString()
		=> $"App users notified: {Pushed} by push, {Mailed} by email" + (Failed > 0 ? $", {Failed} failed." : ".");
}

/// <summary>
/// Tells app users that their alerts are active, once their signup is validated (spec 5.2):
/// by push on their active devices, else by email. Website users (no app user row) get nothing, as before,
/// nor app users who requested account deletion.
/// Never throws: the location is saved already. Logs never contain emails or the ids used to reach the phones.
/// </summary>
public class ActivationNotifier
{
	public const string HttpClientName = "fcm";

	private readonly Func<string, CancellationToken, Task<AppUserEntity?>> readAppUser;
	private readonly Func<string, CancellationToken, Task<IReadOnlyList<DeviceEntity>>> readDevices;
	private readonly Func<DeviceEntity, Task> deleteDevice;
	private readonly Func<PushMessage, CancellationToken, Task<PushResult>> sendPush;
	private readonly Func<string, Location, CancellationToken, Task<bool>> sendMail;
	private readonly ILogger<ActivationNotifier> logger;

	public ActivationNotifier(
		IAzureClientFactory<TableClient> azureClientFactory,
		IHttpClientFactory httpClientFactory,
		SmtpMailSender mailSender,
		MailTemplates mailTemplates,
		IConfiguration configuration,
		ILogger<ActivationNotifier> logger)
	{
		var appUserTableClient = azureClientFactory.CreateClient($"{TableNames.AppUser}TableClient");
		var deviceTableClient = azureClientFactory.CreateClient($"{TableNames.Device}TableClient");

		// Created on first use: without a valid key, only the push fails and not the validation
		var fcmClient = new Lazy<FcmClient>(() => new FcmClient(
			() => httpClientFactory.CreateClient(HttpClientName),
			FcmServiceAccountKey.FromEnvironment(),
			configuration["FCM_API_URL"]));

		readAppUser = (email, cancellationToken) => ReadAppUserAsync(appUserTableClient, email, cancellationToken);
		readDevices = (email, cancellationToken) => ReadDevicesAsync(deviceTableClient, email, cancellationToken);
		deleteDevice = device => DeleteDeviceAsync(deviceTableClient, device);
		sendPush = (message, cancellationToken) => fcmClient.Value.SendAsync(message, cancellationToken);
		sendMail = async (email, location, cancellationToken) =>
		{
			var (subject, htmlBody, textBody) = mailTemplates.For(location.lang).SubscriptionConfirmation([location], ContactEmail(location.lang));
			var (success, _) = await mailSender.SendMailAsync(email, subject, textBody, htmlBody, cancellationToken);
			return success;
		};
		this.logger = logger;
	}

	internal ActivationNotifier(
		Func<string, CancellationToken, Task<AppUserEntity?>> readAppUser,
		Func<string, CancellationToken, Task<IReadOnlyList<DeviceEntity>>> readDevices,
		Func<DeviceEntity, Task> deleteDevice,
		Func<PushMessage, CancellationToken, Task<PushResult>> sendPush,
		Func<string, Location, CancellationToken, Task<bool>> sendMail,
		ILogger<ActivationNotifier> logger)
	{
		this.readAppUser = readAppUser;
		this.readDevices = readDevices;
		this.deleteDevice = deleteDevice;
		this.sendPush = sendPush;
		this.sendMail = sendMail;
		this.logger = logger;
	}

	/// <param name="emails">Users to notify: all users of a new location, or only the ones added to an existing location.</param>
	public async Task<ActivationResult> NotifyAsync(IEnumerable<string> emails, Location location, DateTimeOffset utcNow, CancellationToken cancellationToken)
	{
		if (location.disabled)
		{
			return ActivationResult.None;
		}

		var pushed = 0;
		var mailed = 0;
		var failed = 0;
		foreach (var email in emails.Select(EmailAddress.Normalize).Where(email => email.Length > 0).Distinct())
		{
			switch (await NotifyAsync(email, location, utcNow, cancellationToken))
			{
				case Outcome.Pushed: pushed++; break;
				case Outcome.Mailed: mailed++; break;
				case Outcome.Failed: failed++; break;
			}
		}
		return new(pushed, mailed, failed);
	}

	private enum Outcome { Skipped, Pushed, Mailed, Failed }

	private async Task<Outcome> NotifyAsync(string email, Location location, DateTimeOffset utcNow, CancellationToken cancellationToken)
	{
		try
		{
			// Website users, and app users who requested account deletion (spec 3.6), are not told
			if (await readAppUser(email, cancellationToken) is not { deletionRequestedAt: null })
			{
				return Outcome.Skipped;
			}

			var devices = (await readDevices(email, cancellationToken)).Where(device => device.IsActive(utcNow)).ToList();
			var pushes = await Task.WhenAll(devices.Select(device => PushAsync(device, location, cancellationToken)));
			if (pushes.Any(sent => sent))
			{
				return Outcome.Pushed;
			}

			// No phone reached: the user must still learn that the alerts are active
			if (await sendMail(email, location, cancellationToken))
			{
				return Outcome.Mailed;
			}
			logger.LogWarning("Failed to mail an app user about the activation of location {LocationId}", location.RowKey);
			return Outcome.Failed;
		}
		catch (Exception ex)
		{
			logger.LogError(ex, "Failed to notify an app user of the activation of location {LocationId}", location.RowKey);
			return Outcome.Failed;
		}
	}

	private async Task<bool> PushAsync(DeviceEntity device, Location location, CancellationToken cancellationToken)
	{
		try
		{
			var result = await sendPush(BuildMessage(device, location), cancellationToken);
			switch (result.Status)
			{
				case PushStatus.Sent:
					return true;
				case PushStatus.Unregistered:
					await deleteDevice(device);
					logger.LogInformation("Removed unregistered device {InstallId}", device.RowKey);
					return false;
				default:
					logger.LogError("Failed to send activation push for location {LocationId} to device {InstallId}: {Error}", location.RowKey, device.RowKey, result.Error);
					return false;
			}
		}
		catch (Exception ex)
		{
			logger.LogError(ex, "Failed to send activation push for location {LocationId} to device {InstallId}", location.RowKey, device.RowKey);
			return false;
		}
	}

	/// <summary>In the language of the app on this device. Opening it shows the locations list.</summary>
	internal static PushMessage BuildMessage(DeviceEntity device, Location location)
	{
		var english = device.lang == "en";
		var place = string.IsNullOrWhiteSpace(location.city) ? null : location.city.Trim();
		return new PushMessage
		{
			Fid = device.fcmToken!,
			Title = english ? "Frost alerts activated" : "Alertes gel activées",
			Body = (english, place) switch
			{
				(true, null) => "You will be notified before frost.",
				(true, _) => $"You will be notified before frost in {place}.",
				(false, null) => "Vous serez prévenu avant les gelées.",
				(false, _) => $"Vous serez prévenu avant les gelées à {place}.",
			},
			ChannelId = PushChannels.Account,
			Tag = PushData.Activated,
			Data = new Dictionary<string, string> { [PushData.Activated] = "true" },
			TimeToLive = TimeSpan.FromDays(7),
		};
	}

	private static string ContactEmail(string? lang)
		=> System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(
			"en".Equals(lang, StringComparison.OrdinalIgnoreCase) ? ContactDataService.FromEnglish : ContactDataService.FromFrench));

	private static async Task<AppUserEntity?> ReadAppUserAsync(TableClient tableClient, string email, CancellationToken cancellationToken)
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
	}

	private static async Task<IReadOnlyList<DeviceEntity>> ReadDevicesAsync(TableClient tableClient, string email, CancellationToken cancellationToken)
	{
		var devices = new List<DeviceEntity>();
		await foreach (var device in tableClient.QueryAsync<DeviceEntity>(d => d.PartitionKey == email, cancellationToken: cancellationToken))
		{
			devices.Add(device);
		}
		return devices;
	}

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
