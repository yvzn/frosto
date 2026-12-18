using admin.Models;
using admin.Services;
using Frosto.Entities;
using Frosto.PushNotifications;
using Microsoft.Extensions.Logging.Abstractions;

namespace admin.Tests.Services;

public class ActivationNotifierTests
{
	private static readonly DateTimeOffset Now = new(2026, 12, 18, 8, 0, 0, TimeSpan.Zero);

	private readonly Dictionary<string, AppUserEntity> appUsers = new();
	private readonly Dictionary<string, List<DeviceEntity>> devices = new();
	private readonly List<PushMessage> pushes = [];
	private readonly List<string> mails = [];
	private readonly List<DeviceEntity> deleted = [];
	private readonly Dictionary<string, PushStatus> pushStatusByFid = new();
	private bool mailSucceeds = true;

	[Fact]
	public async Task PushesToActiveDevicesOfAppUsers()
	{
		AppUser("app@example.com",
			Device("phone", "fid-phone", lastSeen: Now.AddDays(-1)),
			Device("old", "fid-old", lastSeen: Now.AddDays(-61)),
			Device("logged-out", fid: null, lastSeen: Now));

		var result = await CreateSut().NotifyAsync([" App@Example.com"], Location(), Now, CancellationToken.None);

		Assert.Equal(new ActivationResult(1, 0, 0), result);
		Assert.Equal("fid-phone", Assert.Single(pushes).Fid);
		Assert.Empty(mails);
	}

	[Fact]
	public async Task MailsAppUsersWithoutActiveDevice()
	{
		AppUser("app@example.com", Device("old", "fid-old", lastSeen: Now.AddDays(-61)));

		var result = await CreateSut().NotifyAsync(["app@example.com"], Location(), Now, CancellationToken.None);

		Assert.Equal(new ActivationResult(0, 1, 0), result);
		Assert.Equal("app@example.com", Assert.Single(mails));
		Assert.Empty(pushes);
	}

	[Fact]
	public async Task MailsWhenNoPushReachedThePhoneAndRemovesUninstalledApps()
	{
		AppUser("app@example.com", Device("phone", "fid-phone", lastSeen: Now));
		pushStatusByFid["fid-phone"] = PushStatus.Unregistered;

		var result = await CreateSut().NotifyAsync(["app@example.com"], Location(), Now, CancellationToken.None);

		Assert.Equal(new ActivationResult(0, 1, 0), result);
		Assert.Equal("phone", Assert.Single(deleted).RowKey);
	}

	[Fact]
	public async Task IgnoresWebsiteUsers()
	{
		var result = await CreateSut().NotifyAsync(["website@example.com"], Location(), Now, CancellationToken.None);

		Assert.True(result.IsEmpty);
		Assert.Empty(pushes);
		Assert.Empty(mails);
	}

	[Fact]
	public async Task IgnoresAppUsersWhoRequestedDeletion()
	{
		AppUser("app@example.com", Device("phone", "fid-phone", lastSeen: Now));
		appUsers["app@example.com"].deletionRequestedAt = Now.AddDays(-1);

		var result = await CreateSut().NotifyAsync(["app@example.com"], Location(), Now, CancellationToken.None);

		Assert.True(result.IsEmpty);
		Assert.Empty(pushes);
		Assert.Empty(mails);
	}

	[Fact]
	public async Task NotifiesEachUserOnce()
	{
		AppUser("app@example.com", Device("phone", "fid-phone", lastSeen: Now));

		var result = await CreateSut().NotifyAsync(["app@example.com", "APP@example.com "], Location(), Now, CancellationToken.None);

		Assert.Equal(new ActivationResult(1, 0, 0), result);
		Assert.Single(pushes);
	}

	[Fact]
	public async Task NothingForDisabledLocations()
	{
		AppUser("app@example.com", Device("phone", "fid-phone", lastSeen: Now));

		var result = await CreateSut().NotifyAsync(["app@example.com"], Location(disabled: true), Now, CancellationToken.None);

		Assert.True(result.IsEmpty);
		Assert.Empty(pushes);
	}

	[Fact]
	public async Task CountsFailedMails()
	{
		AppUser("app@example.com");
		mailSucceeds = false;

		var result = await CreateSut().NotifyAsync(["app@example.com"], Location(), Now, CancellationToken.None);

		Assert.Equal(new ActivationResult(0, 0, 1), result);
	}

	[Theory]
	[InlineData("en", "Frost alerts activated", "You will be notified before frost in Nantes.")]
	[InlineData("fr", "Alertes gel activées", "Vous serez prévenu avant les gelées à Nantes.")]
	[InlineData(null, "Alertes gel activées", "Vous serez prévenu avant les gelées à Nantes.")]
	public void MessageFollowsTheLanguageOfTheApp(string? lang, string title, string body)
	{
		var device = Device("phone", "fid-phone", lastSeen: Now);
		device.lang = lang;

		var message = ActivationNotifier.BuildMessage(device, Location());

		Assert.Equal((title, body), (message.Title, message.Body));
		Assert.Equal(PushChannels.Account, message.ChannelId);
		Assert.Equal("true", message.Data![PushData.Activated]);
	}

	[Fact]
	public void AddedUsersComparesNormalizedEmails()
	{
		Assert.Equal(
			["new@example.com"],
			LocationService.AddedUsers(["a@example.com", "B@example.com"], [" A@example.com", "b@example.com", "new@example.com"]));
	}

	private void AppUser(string email, params DeviceEntity[] userDevices)
	{
		appUsers[email] = new AppUserEntity { PartitionKey = email, RowKey = AppUserEntity.RowKeyValue, channels = AppUserEntity.ChannelsPush };
		devices[email] = [.. userDevices];
	}

	private static DeviceEntity Device(string installId, string? fid, DateTimeOffset lastSeen) => new()
	{
		PartitionKey = "app@example.com",
		RowKey = installId,
		fcmToken = fid,
		lang = "fr",
		lastSeen = lastSeen,
	};

	private static Location Location(bool disabled = false) => new()
	{
		PartitionKey = "France",
		RowKey = "location-1",
		city = "Nantes",
		country = "France",
		lang = "fr",
		disabled = disabled,
	};

	private ActivationNotifier CreateSut() => new(
		readAppUser: (email, _) => Task.FromResult(appUsers.GetValueOrDefault(email)),
		readDevices: (email, _) => Task.FromResult<IReadOnlyList<DeviceEntity>>(devices.GetValueOrDefault(email) ?? []),
		deleteDevice: device => { deleted.Add(device); return Task.CompletedTask; },
		sendPush: (message, _) =>
		{
			pushes.Add(message);
			return Task.FromResult(new PushResult(pushStatusByFid.GetValueOrDefault(message.Fid, PushStatus.Sent)));
		},
		sendMail: (email, _, _) => { mails.Add(email); return Task.FromResult(mailSucceeds); },
		logger: NullLogger<ActivationNotifier>.Instance);
}
