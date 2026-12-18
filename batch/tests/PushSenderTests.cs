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

	private PushSender CreateSender(
		Func<PushMessage, Task<PushResult>>? send = null,
		Func<string, IReadOnlyList<DeviceEntity>>? read = null)
		=> new(
			email =>
			{
				emailsRead.Add(email);
				return Task.FromResult(read?.Invoke(email) ?? []);
			},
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
	public async Task GetActiveDevices_NormalizesEmails_AndReadsEachOnce()
	{
		await CreateSender().GetActiveDevicesAsync(["User@Example.com", " user@example.com", "other@example.com"], Now);

		Assert.Equal(["user@example.com", "other@example.com"], emailsRead);
	}

	[Fact]
	public async Task GetActiveDevices_ExcludesOldDevicesAndDevicesWithoutToken()
	{
		var sender = CreateSender(read: _ =>
		[
			Device("active"),
			Device("limit", lastSeenDaysAgo: 60),
			Device("old", lastSeenDaysAgo: 61),
			Device("no-token", token: null),
			new DeviceEntity { RowKey = "never-seen", fcmToken = "synthetic-token" },
		]);

		var devices = await sender.GetActiveDevicesAsync(["user@example.com"], Now);

		Assert.Equal(["active", "limit"], devices.Select(d => d.RowKey));
	}

	[Fact]
	public async Task GetActiveDevices_IsEmpty_WhenTheTableCannotBeRead()
	{
		var sender = CreateSender(read: _ => throw new InvalidOperationException("storage down"));

		Assert.Empty(await sender.GetActiveDevicesAsync(["user@example.com"], Now));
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
