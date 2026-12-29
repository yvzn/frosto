using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using Azure.Data.Tables;
using batch.Models;
using batch.Services;
using batch.Services.SendPush;
using System.Net;
using System.Threading;
using Microsoft.Azure.Functions.Worker;
using System.Net.Http.Json;
using Microsoft.Extensions.Azure;
using System.Globalization;

namespace batch;

public class NotifyAtLocation2(
	IHttpClientFactory httpClientFactory,
	IAzureClientFactory<TableClient> azureClientFactory,
	RestrictedEmailDomainReader restrictedEmailDomainReader,
	weather.WeatherForecastService weatherForecastService,
	PushSender pushSender,
	ILogger<NotifyAtLocation2> logger)
{
	private static readonly (string, string) FromFrench = ("Yvan de AlerteGelee.fr", "eXZhbkBhbGVydGVnZWxlZXMuZnI=");
	private static readonly (string, string) FromEnglish = ("Yvan from FrostAlert.net", "eXZhbkBmcm9zdGFsZXJ0Lm5ldA==");

	private readonly HttpClient httpClient = httpClientFactory.CreateClient(InternalRequestUri.HttpClientName);
	private readonly TableClient validLocationTableClient = azureClientFactory.CreateClient("validlocationTableClient");

	[Function("NotifyAtLocation2")]
	public async Task<IActionResult> RunAsync(
		[HttpTrigger(AuthorizationLevel.Function, "get", Route = null)]
		HttpRequest req)
	{
		var entityKey = Decode(req);
		if (entityKey is null || !IsValid(entityKey))
		{
			logger.LogError("Failed to decode location p={PartitionKey} r={RowKey}", req.Query["p"], req.Query["r"]);
			return new BadRequestResult();
		}

		async ValueTask<Azure.Response<LocationEntity>> query(CancellationToken cancellationToken) => await validLocationTableClient.GetEntityAsync<LocationEntity>(entityKey.PartitionKey, entityKey.RowKey, cancellationToken: cancellationToken);
		var location = await RetryStrategy.For.DataAccess.ExecuteAsync(query);

		var response = location.GetRawResponse();
		if (response.IsError)
		{
			logger.LogError("Failed to get location {PartitionKey} {RowKey} {StatusCode} [{ResponseContent}]", entityKey.PartitionKey, entityKey.RowKey, response.Status, EmailAddress.Redact(Encoding.UTF8.GetString(response.Content)));
			return new BadRequestResult();
		}

		try
		{
			await NotifyAtLocationAsync(location.Value, req.HttpContext.RequestAborted);
			return new OkResult();
		}
		catch (Exception)
		{
			return new StatusCodeResult(StatusCodes.Status502BadGateway);
		}
	}

	private static EntityKey? Decode(HttpRequest req)
		=> new()
		{
			PartitionKey = req.Query["p"],
			RowKey = req.Query["r"],
		};

	private static bool IsValid(EntityKey entityKey)
		=> !string.IsNullOrWhiteSpace(entityKey.PartitionKey)
			&& !string.IsNullOrWhiteSpace(entityKey.RowKey);

	private async Task NotifyAtLocationAsync(LocationEntity location, CancellationToken cancellationToken)
	{
		var users = location.users?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
		if (users is null || users.Length == 0)
		{
			logger.LogWarning("Skipping location {City} {Country} because no user configured", location.city, location.country);
			return;
		}

		var restrictedDomains = await restrictedEmailDomainReader.GetAsync(cancellationToken);
		var eligibleUsers = FilterRestrictedUsers(users, restrictedDomains);
		// All users: the restrictions are about mail providers, they do not apply to push
		var utcNow = DateTimeOffset.UtcNow;
		var recipients = await pushSender.GetRecipientsAsync(users, utcNow);
		var devices = recipients.SelectMany(recipient => recipient.PushedDevices).ToList();
		var mailUsers = ExcludePushOnlyUsers(eligibleUsers, recipients);
		if (mailUsers.Length == 0 && devices.Count == 0)
		{
			logger.LogWarning(
				"Skipping location {City} {Country} because all users are at restricted email domains",
				location.city,
				location.country);
			return;
		}

		if (eligibleUsers.Length != users.Length)
		{
			logger.LogWarning(
				"Suppressing {SuppressedRecipientCount} user(s) at restricted email domains for location {City} {Country}",
				users.Length - eligibleUsers.Length,
				location.city,
				location.country);
		}

		var forecastsBelowThreshold = await GetFrostForecastsAsync(location);
		if (forecastsBelowThreshold.Count is 0)
		{
			return;
		}

		// In addition to the mails, and not awaited: neither waits for the other nor fails with it
		_ = pushSender.SendAsync(devices, forecastsBelowThreshold, location);

		if (mailUsers.Length != 0)
		{
			await ScheduleMailAsync(forecastsBelowThreshold, location, mailUsers);
			await ScheduleDeviceLostMailsAsync(location, recipients, mailUsers, utcNow);
		}

		_ = ScheduleMonitoringAsync(forecastsBelowThreshold, location);
	}

	private async Task ScheduleMailAsync(List<weather.Forecast> forecasts, LocationEntity location, string[] eligibleUsers)
	{
		var notification = BuildNotification(forecasts, location);
		notification.to = eligibleUsers;

		await ScheduleNotificationAsync(notification, MailChannel(location));
	}

	private static string MailChannel(LocationEntity location)
		=> !string.IsNullOrEmpty(location.channel) && SendNotification2.channels.Contains(location.channel)
			? location.channel
			: "default";

	/// <summary>
	/// Push-only users who get the push have no mail (spec 5.1), nor push-only users who requested account deletion (spec 3.6).
	/// The others keep theirs, as before.
	/// </summary>
	internal static string[] ExcludePushOnlyUsers(IEnumerable<string> users, IEnumerable<AppRecipient> recipients)
	{
		var pushedOnly = recipients.Where(recipient => recipient.SkipsMail).Select(recipient => recipient.Email).ToHashSet();
		return [.. users.Where(user => !pushedOnly.Contains(EmailAddress.Normalize(user)))];
	}

	/// <summary>
	/// Push-only users without an active device get this alert by mail, and once a mail telling them so.
	/// Never fails the alert: it is scheduled already.
	/// </summary>
	private async Task ScheduleDeviceLostMailsAsync(LocationEntity location, IReadOnlyList<AppRecipient> recipients, string[] mailUsers, DateTimeOffset utcNow)
	{
		var mailed = mailUsers.ToDictionary(EmailAddress.Normalize, user => user);
		foreach (var recipient in recipients.Where(recipient => recipient.NeedsDeviceLostMail && mailed.ContainsKey(recipient.Email)))
		{
			try
			{
				if (!await pushSender.ClaimDeviceLostMailAsync(recipient.AppUser!, utcNow))
				{
					continue;
				}

				var notification = BuildDeviceLostNotification(location);
				notification.to = [mailed[recipient.Email]];
				await ScheduleNotificationAsync(notification, MailChannel(location));
			}
			catch (Exception ex)
			{
				logger.LogError(ex, "Failed to schedule the device lost mail for location {LocationId}", location.RowKey);
			}
		}
	}

	private static Notification BuildDeviceLostNotification(LocationEntity location)
	{
		var language = location.lang ?? "fr";
		var (subject, body, text) = DeviceLostFormatter.Format(language, location);
		var (displayName, address) = language == "en" ? FromEnglish : FromFrench;

		return new Notification
		{
			subject = subject,
			body = body,
			raw = text,
			lang = language,
			partitionKey = location.PartitionKey,
			rowKey = location.RowKey,
			from = new()
			{
				address = Encoding.UTF8.GetString(Convert.FromBase64String(address)),
				displayName = displayName
			},
		};
	}

	internal static string[] FilterRestrictedUsers(
		IEnumerable<string> users,
		IReadOnlySet<string> restrictedDomains) =>
		EmailDomain.ExcludeRestricted(users, restrictedDomains);

	private async Task<List<weather.Forecast>> GetFrostForecastsAsync(LocationEntity location)
	{
		logger.LogInformation("Get weather for {Coordinates}", location.coordinates);

		try
		{
			// Not cancelled when the caller gives up: the alert is still sent
			return await weatherForecastService.GetFrostForecastsAsync(location, CancellationToken.None);
		}
		catch (weather.WeatherForecastException ex)
		{
			logger.LogError(ex, "Failed to get weather for {Coordinates}", location.coordinates);
			throw;
		}
	}

	private static Notification BuildNotification(List<weather.Forecast> forecasts, LocationEntity location)
	{
		// Determine language, default to French
		var language = location.lang ?? "fr";

		var subject = language switch
		{
			"en" => EnglishFormatter.FormatSubject(forecasts, location),
			_ => FrenchFormatter.FormatSubject(forecasts, location)
		};

		var body = language switch
		{
			"en" => EnglishHtmlFormatter.FormatBody(forecasts, location),
			_ => FrenchHtmlFormatter.FormatBody(forecasts, location)
		};

		var text = language switch
		{
			"en" => EnglishTextFormatter.FormatBody(forecasts, location),
			_ => TextFormatter.FormatBody(forecasts, location)
		};

		var (displayName, address) = language switch
		{
			"en" => FromEnglish,
			_ => FromFrench
		};

		var notification = new Notification
		{
			subject = subject,
			body = body,
			raw = text,
			lang = language,
			partitionKey = location.PartitionKey,
			rowKey = location.RowKey,
			from = new()
			{
				address = Encoding.UTF8.GetString(Convert.FromBase64String(address)),
				displayName = displayName
			},
		};

		return notification;
	}

	private async Task ScheduleMonitoringAsync(List<weather.Forecast> forecasts, LocationEntity location)
	{
		try
		{
			var today = DateOnly.FromDateTime(DateTime.UtcNow);
			var firstFrost = forecasts.OrderBy(f => f.Date).First();
			var daysUntilNextFrost = firstFrost.Date.DayNumber - today.DayNumber;

			var data = new MonitoringData
			{
				coordinates = location.coordinates,
				daysUntilNextFrost = daysUntilNextFrost,
			};

			var requestUri = new InternalRequestUri("RecordMonitoring");

			async ValueTask<HttpResponseMessage> request(CancellationToken cancellationToken) => await httpClient.PostAsJsonAsync(requestUri.AbsoluteUri, data, cancellationToken);
			var response = await RetryStrategy.For.InternalHttp.ExecuteAsync(request);

			if (!response.IsSuccessStatusCode)
			{
				logger.LogWarning("Failed to record monitoring for {Coordinates}: HTTP {StatusCode}", location.coordinates, response.StatusCode);
			}
		}
		catch (Exception ex)
		{
			logger.LogWarning(ex, "Failed to record monitoring for {Coordinates}", location.coordinates);
		}
	}

	private async Task ScheduleNotificationAsync(Notification notification, string channel)
	{
		var locationId = notification.rowKey;
		var recipientCount = notification.to.Count;

		logger.LogInformation("Scheduling notification for location {LocationId} ({RecipientCount} recipients) on {ChannelName} channel", locationId, recipientCount, channel);

		var requestUri = new InternalRequestUri("SendNotification2", new() { { "c", channel } });

		var response = default(HttpResponseMessage);

		try
		{
			async ValueTask<HttpResponseMessage> request(CancellationToken cancellationToken) => await httpClient.PostAsJsonAsync(requestUri.AbsoluteUri, notification, cancellationToken);
			response = await RetryStrategy.For.InternalHttp.ExecuteAsync(request);

			if (!response.IsSuccessStatusCode && response.StatusCode != HttpStatusCode.BadGateway)
			{
				var responseContent = response is null ? "<empty response>" : EmailAddress.Redact(await response.Content.ReadAsStringAsync());
				logger.LogError("Failed to schedule notification for location {LocationId}: HTTP {StatusCode} {RequestUri} [{ResponseContent}]", locationId, response?.StatusCode, requestUri.AbsoluteUri, responseContent);
				throw new Exception(string.Format("Failed to schedule notification for location {0}: HTTP {1} {2} [{3}]", locationId, response?.StatusCode, requestUri.AbsoluteUri, responseContent));
			}
		}
		catch (Exception ex)
		{
			logger.LogError(ex, "Failed to schedule notification for location {LocationId}: HTTP {StatusCode} {RequestUri}", locationId, response?.StatusCode, requestUri.AbsoluteUri);
			throw;
		}
	}
}
