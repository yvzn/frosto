using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using batch.Models;
using System.Text.Json;
using System.Linq;
using System.Collections.Generic;
using Microsoft.Azure.Functions.Worker;
using batch.Services.SendMail;
using Microsoft.Extensions.DependencyInjection;
using Azure;
using Azure.Data.Tables;
using Frosto.Entities;
using Microsoft.Extensions.Azure;

namespace batch;

public class SendNotification2(
	[FromKeyedServices("smtp")] IMailSender smtpMailSender,
	[FromKeyedServices("scaleway")] IMailSender scalewayMailSender,
	[FromKeyedServices("default")] IMailSender defaultMailSender,
	IAzureClientFactory<TableClient> azureClientFactory,
	ILogger<SendNotification2> logger)
{
	internal static ISet<string> channels = new HashSet<string>() { "default", "smtp", "scaleway" };

	private readonly Dictionary<string, IMailSender> mailSenders = new()
	{
		{ "smtp", smtpMailSender },
		{ "scaleway", scalewayMailSender },
		{ "default", defaultMailSender }
	};
	private readonly TableClient restrictedDomainTableClient =
		azureClientFactory.CreateClient("restricteddomainTableClient");

	[Function("SendNotification2")]
	public async Task<IActionResult> RunAsync(
		[HttpTrigger(AuthorizationLevel.Function, "post", Route = null)]
		HttpRequest req)
	{
		var notification = default(Notification);
		try
		{
			notification = await DecodeAsync(req);
			if (notification is null || !IsValid(notification))
			{
				logger.LogWarning("Skip sending notification {NotificationSubject} for location {LocationId} : invalid", notification?.subject, notification?.rowKey);
				return new BadRequestResult();
			}
		}
		catch (Exception ex)
		{
			logger.LogWarning(ex, "Skip sending notification {NotificationSubject} for location {LocationId} : invalid", notification?.subject, notification?.rowKey);
			return new BadRequestResult();
		}

		var channel = Decode(req);
		if (channel is null)
		{
			logger.LogWarning("Skip sending notification {NotificationSubject} for location {LocationId} on {ChannelName} channel : invalid channel", notification?.subject, notification?.rowKey, channel);
			return new BadRequestResult();
		}

		try
		{
			await SendNotificationAsync(notification, channel);
			return new OkResult();
		}
		catch (Exception)
		{
			return new StatusCodeResult(StatusCodes.Status502BadGateway);
		}
	}

	private static string? Decode(HttpRequest req)
	{
		var queryParam = req.Query["c"].ToString();
		if (channels.Contains(queryParam)) return queryParam;
		return default;
	}

	private static async Task<Notification?> DecodeAsync(HttpRequest req)
		=> await JsonSerializer.DeserializeAsync<Notification>(req.Body);

	private static bool IsValid(Notification notification)
		=> !string.IsNullOrWhiteSpace(notification.body)
			&& !string.IsNullOrWhiteSpace(notification.raw)
			&& !string.IsNullOrWhiteSpace(notification.subject)
			&& notification.from is not null
			&& !string.IsNullOrWhiteSpace(notification.from.address)
			&& !string.IsNullOrWhiteSpace(notification.from.displayName)
			&& notification.to.Any(user => !string.IsNullOrWhiteSpace(user));

	private async Task<bool> SendNotificationAsync(Notification notification, string channel)
	{
		var locationId = notification.rowKey;
		var restrictedDomains = await GetRestrictedDomainsAsync();
		var originalRecipients = notification.to.ToArray();
		notification.to = RestrictedEmailDomains.ExcludeRestricted(originalRecipients, restrictedDomains);
		var suppressedCount = originalRecipients.Length - notification.to.Count;

		if (suppressedCount > 0)
		{
			logger.LogWarning(
				"Suppressed {SuppressedRecipientCount} notification recipient(s) for location {LocationId} because their email domain is restricted",
				suppressedCount,
				locationId);
		}

		if (notification.to.Count == 0)
		{
			logger.LogInformation(
				"Skip sending notification for location {LocationId}: all recipients are at restricted email domains",
				locationId);
			return true;
		}

		logger.LogInformation("Sending notification for location {LocationId} ({RecipientCount} recipients) on {ChannelName} channel", locationId, notification.to.Count, channel);

		var success = true;
		var error = default(string);

		try
		{
			var mailSender = BuildMailSender(channel);
			(success, error) = await mailSender.SendMailAsync(notification);
		}
		catch (Exception ex)
		{
			logger.LogError(ex, "Failed to send notification for location {LocationId}: {StatusMessage}", locationId, error);
			throw;
		}

		if (!success)
		{
			throw new Exception(string.Format("Failed to send notification for location {0}: {1}", locationId, error));
		}

		return success;
	}

	private async Task<HashSet<string>> GetRestrictedDomainsAsync()
	{
		var result = new HashSet<string>(StringComparer.Ordinal);
		try
		{
			await foreach (var entity in restrictedDomainTableClient.QueryAsync<RestrictedEmailDomainEntity>(
				filter: entity => entity.PartitionKey == "restricted"))
			{
				if (RestrictedEmailDomains.TryNormalizeDomain(entity.domain ?? entity.RowKey, out var domain))
				{
					result.Add(domain);
				}
			}
		}
		catch (RequestFailedException ex) when (ex.Status == StatusCodes.Status404NotFound)
		{
			logger.LogInformation("Restricted email domain table does not exist yet");
		}

		return result;
	}

	private IMailSender BuildMailSender(string channel)
		=> mailSenders.TryGetValue(channel, out var mailSender) ? mailSender : mailSenders["default"];
}
