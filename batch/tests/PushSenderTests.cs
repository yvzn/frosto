using batch.Services.SendPush;
using Frosto.Entities;
using Frosto.PushNotifications;
using Microsoft.Extensions.Logging;

namespace batch.Tests;

public class PushSenderTests
{
	private static readonly DateTimeOffset Now = new(2026, 12, 17, 12, 0, 0, TimeSpan.Zero);

	private static readonly LocationEntity Location = new()
	{
		PartitionKey = "FR",
		RowKey = "location-1",
		city = "Paris",
		country = "France",
		lang = "fr",
	};

	private static readonly List<weather.Forecast> Forecasts =
		[new(new DateOnly(2026, 12, 18), Minimum: -2.5m, Maximum: 4m)];

	private readonly List<string> emailsRead = [];
	private readonly List<DeviceEntity> deleted = [];
	private readonly List<PushMessage> sent = [];
	private readonly RecordingLogger logger = new();

	private static DeviceEntity Device(string installId, string? lang = "fr", string? token = "synthetic-token", int lastSeenDaysAgo = 1) => new()
	{
		PartitionKey = "user@example.com",
		RowKey = installId,
		fcmToken = token,
		lang = lang,
		lastSeen = Now.AddDays(-lastSeenDaysAgo),
	};

	private static AppUserEntity AppUser(string channels, DateTimeOffset? deviceLostMailAt = null, DateTimeOffset? deletionRequestedAt = null) => new()
	{
		PartitionKey = "user@example.com",
		RowKey = AppUserEntity.RowKeyValue,
		channels = channels,
		deviceLostMailAt = deviceLostMailAt,
		deletionRequestedAt = deletionRequestedAt,
	};

	private PushSender CreateSender(
		Func<PushMessage, Task<PushResult>>? send = null,
		Func<string, IReadOnlyList<DeviceEntity>>? read = null,
		Func<string, AppUserEntity?>? readAppUser = null,
		Func<AppUserEntity, Task<bool>>? claim = null)
		=> new(
			email => Task.FromResult(readAppUser?.Invoke(email)),
			email =>
			{
				emailsRead.Add(email);
				return Task.FromResult(read?.Invoke(email) ?? []);
			},
			(appUser, _) => claim?.Invoke(appUser) ?? Task.FromResult(true),
			device =>
			{
				deleted.Add(device);
				return Task.CompletedTask;
			},
			message =>
			{
				sent.Add(message);
				return send?.Invoke(message) ?? Task.FromResult(new PushResult(PushStatus.Sent));
			},
			logger);

	[Fact]
	public async Task GetRecipients_NormalizesEmails_AndReadsEachOnce()
	{
		await CreateSender().GetRecipientsAsync(["User@Example.com", " user@example.com", "other@example.com"], Now);

		Assert.Equal(["user@example.com", "other@example.com"], emailsRead);
	}

	[Fact]
	public async Task GetRecipients_KeepsOnlyActiveDevices()
	{
		var sender = CreateSender(read: _ =>
		[
			Device("active"),
			Device("limit", lastSeenDaysAgo: 60),
			Device("old", lastSeenDaysAgo: 61),
			Device("no-token", token: null),
			new DeviceEntity { RowKey = "never-seen", fcmToken = "synthetic-token" },
		]);

		var devices = Assert.Single(await sender.GetRecipientsAsync(["user@example.com"], Now)).ActiveDevices;

		Assert.Equal(["active", "limit"], devices.Select(d => d.RowKey));
	}

	[Fact]
	public async Task GetRecipients_IsAWebsiteUser_WhenTheTablesCannotBeRead()
	{
		var sender = CreateSender(
			read: _ => throw new InvalidOperationException("storage down"),
			readAppUser: _ => AppUser(AppUserEntity.ChannelsPush));

		var recipient = Assert.Single(await sender.GetRecipientsAsync(["user@example.com"], Now));

		Assert.Null(recipient.AppUser);
		Assert.Empty(recipient.ActiveDevices);
		Assert.False(recipient.SkipsMail);
		Assert.False(recipient.NeedsDeviceLostMail);
	}

	[Fact]
	public async Task PushOnlyUser_WithAnActiveDevice_SkipsTheMail()
	{
		var sender = CreateSender(read: _ => [Device("active")], readAppUser: _ => AppUser(AppUserEntity.ChannelsPush));

		var recipient = Assert.Single(await sender.GetRecipientsAsync(["user@example.com"], Now));

		Assert.True(recipient.SkipsMail);
		Assert.False(recipient.NeedsDeviceLostMail);
	}

	[Fact]
	public async Task PushOnlyUser_WithoutActiveDevice_KeepsTheMail_AndNeedsTheDeviceLostMail()
	{
		var sender = CreateSender(read: _ => [Device("old", lastSeenDaysAgo: 61)], readAppUser: _ => AppUser(AppUserEntity.ChannelsPush));

		var recipient = Assert.Single(await sender.GetRecipientsAsync(["user@example.com"], Now));

		Assert.False(recipient.SkipsMail);
		Assert.True(recipient.NeedsDeviceLostMail);
	}

	[Fact]
	public async Task PushOnlyUser_DoesNotNeedTheDeviceLostMailTwice()
	{
		var sender = CreateSender(readAppUser: _ => AppUser(AppUserEntity.ChannelsPush, deviceLostMailAt: Now.AddDays(-10)));

		var recipient = Assert.Single(await sender.GetRecipientsAsync(["user@example.com"], Now));

		Assert.False(recipient.SkipsMail);
		Assert.False(recipient.NeedsDeviceLostMail);
	}

	[Theory]
	[InlineData(AppUserEntity.ChannelsBoth)]
	[InlineData(null)]
	public async Task ExistingSubscribers_KeepTheMail_WithOrWithoutDevice(string? channels)
	{
		var sender = CreateSender(
			read: _ => [Device("active")],
			readAppUser: _ => channels is null ? null : AppUser(channels));

		var recipient = Assert.Single(await sender.GetRecipientsAsync(["user@example.com"], Now));

		Assert.Single(recipient.ActiveDevices);
		Assert.False(recipient.SkipsMail);
		Assert.False(recipient.NeedsDeviceLostMail);
	}

	[Fact]
	public async Task PushOnlyAndBothUsers_WithAnActiveDevice_GetThePush()
	{
		foreach (var channels in new[] { AppUserEntity.ChannelsPush, AppUserEntity.ChannelsBoth })
		{
			var sender = CreateSender(read: _ => [Device("active")], readAppUser: _ => AppUser(channels));

			var recipient = Assert.Single(await sender.GetRecipientsAsync(["user@example.com"], Now));

			Assert.Single(recipient.PushedDevices);
		}
	}

	[Theory]
	[InlineData(0)]
	[InlineData(1)]
	public async Task PushOnlyUser_WithDeletionRequested_GetsNeitherPushNorMail(int activeDevices)
	{
		var sender = CreateSender(
			read: _ => [.. Enumerable.Range(0, activeDevices).Select(i => Device($"active-{i}"))],
			readAppUser: _ => AppUser(AppUserEntity.ChannelsPush, deletionRequestedAt: Now.AddDays(-1)));

		var recipient = Assert.Single(await sender.GetRecipientsAsync(["user@example.com"], Now));

		Assert.Equal(AlertDelivery.None, recipient.Delivery);
		Assert.Empty(recipient.PushedDevices);
		Assert.True(recipient.SkipsMail);
		Assert.False(recipient.NeedsDeviceLostMail);
	}

	[Fact]
	public async Task BothUser_WithDeletionRequested_KeepsTheMail_WithoutPush()
	{
		var sender = CreateSender(
			read: _ => [Device("active")],
			readAppUser: _ => AppUser(AppUserEntity.ChannelsBoth, deletionRequestedAt: Now.AddDays(-1)));

		var recipient = Assert.Single(await sender.GetRecipientsAsync(["user@example.com"], Now));

		Assert.Equal(AlertDelivery.Email, recipient.Delivery);
		Assert.Empty(recipient.PushedDevices);
		Assert.False(recipient.SkipsMail);
		Assert.False(recipient.NeedsDeviceLostMail);
	}

	[Fact]
	public async Task ClaimDeviceLostMail_IsFalse_WhenItCannotBeRecorded()
	{
		var sender = CreateSender(claim: _ => throw new InvalidOperationException("storage down"));

		Assert.False(await sender.ClaimDeviceLostMailAsync(AppUser(AppUserEntity.ChannelsPush), Now));
	}

	[Fact]
	public async Task Send_UsesTheLanguageOfEachDevice()
	{
		await CreateSender().SendAsync([Device("a", "fr"), Device("b", "en")], Forecasts, Location);

		Assert.All(sent, message =>
		{
			Assert.Equal("Paris", message.Title);
			Assert.Equal("location-1", message.Data!["locationId"]);
			Assert.Equal("frost_alerts", message.ChannelId);
		});
		Assert.StartsWith("Températures négatives", sent[0].Body);
		Assert.StartsWith("Freezing temperatures", sent[1].Body);
	}

	[Fact]
	public async Task Send_DeletesOnlyUnregisteredDevices()
	{
		var results = new Dictionary<string, PushResult>
		{
			["gone"] = new(PushStatus.Unregistered, "HTTP 404 UNREGISTERED"),
			["failed"] = new(PushStatus.Failed, "HTTP 503 UNAVAILABLE"),
			["ok"] = new(PushStatus.Sent),
		};
		var sender = CreateSender(message => Task.FromResult(results[message.Fid]));

		await sender.SendAsync([Device("1", token: "gone"), Device("2", token: "failed"), Device("3", token: "ok")], Forecasts, Location);

		Assert.Equal("1", Assert.Single(deleted).RowKey);
	}

	[Fact]
	public async Task Send_NeverThrows_AndStillSendsToTheOtherDevices()
	{
		var sender = CreateSender(message => message.Fid == "bad"
			? throw new InvalidOperationException("no key")
			: Task.FromResult(new PushResult(PushStatus.Sent)));

		await sender.SendAsync([Device("1", token: "bad"), Device("2", token: "good")], Forecasts, Location);

		Assert.Equal(2, sent.Count);
	}

	[Fact]
	public async Task Logs_NeverContainTokensOrEmails()
	{
		const string token = "synthetic-secret-token";
		var sender = CreateSender(message => Task.FromResult(new PushResult(PushStatus.Unregistered, "HTTP 404 UNREGISTERED")));
		await sender.SendAsync([Device("1", token: token)], Forecasts, Location);
		sender = CreateSender(message => Task.FromResult(new PushResult(PushStatus.Failed, "HTTP 400 INVALID_ARGUMENT")));
		await sender.SendAsync([Device("2", token: token)], Forecasts, Location);

		Assert.Equal(2, logger.Messages.Count);
		Assert.All(logger.Messages, message =>
		{
			Assert.DoesNotContain(token, message);
			Assert.DoesNotContain("@", message);
		});
	}

	private sealed class RecordingLogger : ILogger<PushSender>
	{
		public List<string> Messages { get; } = [];
		public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
		public bool IsEnabled(LogLevel logLevel) => true;
		public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
			=> Messages.Add(formatter(state, exception));
	}
}
