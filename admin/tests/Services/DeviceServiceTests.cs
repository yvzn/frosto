using System.Linq.Expressions;
using admin.Models;
using admin.Services;
using Azure;
using Azure.Data.Tables;
using Frosto.Entities;
using Microsoft.Extensions.Azure;
using Moq;

namespace admin.Tests.Services;

public class DeviceServiceTests
{
	private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-06-01T12:00:00Z");

	[Fact]
	public async Task GetAllAsync_MapsDevicesWithStatusAndShortInstallId_MostRecentFirst()
	{
		var service = CreateService(out _,
			Entity("alice@example.com", "install-aaaaaaaaaaaa", "fid-1", Now.AddDays(-90), "fr", "1.0.0"),
			Entity("bob@example.com", "install-bbbbbbbbbbbb", "fid-2", Now.AddDays(-1), "en", "1.1.0"),
			Entity("carol@example.com", "short", null, Now.AddDays(-2), "fr", "1.1.0"));

		var devices = await service.GetAllAsync(Now, CancellationToken.None);

		Assert.Equal(["bob@example.com", "carol@example.com", "alice@example.com"], devices.Select(d => d.Email));
		Assert.Equal([DeviceStatus.Active, DeviceStatus.NoPush, DeviceStatus.Stale], devices.Select(d => d.Status));
		Assert.Equal("install-…", devices[0].ShortInstallId);
		Assert.Equal("short", devices[1].ShortInstallId);
		Assert.Equal("en", devices[0].Lang);
		Assert.Equal("1.1.0", devices[0].AppVersion);
	}

	[Fact]
	public async Task Queries_DoNotSelectTheDeviceTokenHash()
	{
		var service = CreateService(out var selected);

		await service.GetAllAsync(Now, CancellationToken.None);

		Assert.NotNull(selected);
		Assert.DoesNotContain("tokenHash", selected);
	}

	[Fact]
	public void Device_DoesNotExposePushIdOrTokenHash()
	{
		var properties = typeof(Device).GetProperties().Select(p => p.Name).ToList();

		Assert.DoesNotContain(properties, name => name.Contains("token", StringComparison.OrdinalIgnoreCase)
			|| name.Contains("fcm", StringComparison.OrdinalIgnoreCase));
	}

	[Fact]
	public async Task GetByEmailAsync_WithBlankEmail_ReturnsNothingWithoutQuerying()
	{
		var client = new Mock<TableClient>(MockBehavior.Strict);
		var service = CreateService(client);

		var devices = await service.GetByEmailAsync("  ", Now, CancellationToken.None);

		Assert.Empty(devices);
	}

	[Fact]
	public async Task GetByEmailAsync_ReturnsDevicesOfTheEmail()
	{
		var service = CreateService(out _,
			Entity("alice@example.com", "install-1", "fid-1", Now.AddDays(-3), "fr", "1.0.0"),
			Entity("alice@example.com", "install-2", "fid-2", Now.AddDays(-1), "fr", "1.1.0"));

		var devices = await service.GetByEmailAsync(" Alice@Example.com ", Now, CancellationToken.None);

		Assert.Equal(["install-…", "install-…"], devices.Select(d => d.ShortInstallId));
		Assert.Equal(["1.1.0", "1.0.0"], devices.Select(d => d.AppVersion));
	}

	[Fact]
	public async Task GetAllAsync_WhenTableIsMissing_ReturnsNothing()
	{
		var client = new Mock<TableClient>();
		client.Setup(x => x.QueryAsync(It.IsAny<Expression<Func<DeviceEntity, bool>>>(), It.IsAny<int?>(), It.IsAny<IEnumerable<string>>(), It.IsAny<CancellationToken>()))
			.Returns(AsyncPageable<DeviceEntity>.FromPages(Missing()));
		var service = CreateService(client);

		Assert.Empty(await service.GetAllAsync(Now, CancellationToken.None));
	}

	[Fact]
	public void Summarize_CountsByStatusAppVersionAndLanguage()
	{
		Device[] devices =
		[
			new("a@example.com", "a", "fr", "1.1.0", Now, Now, DeviceStatus.Active),
			new("b@example.com", "b", "fr", "1.1.0", Now, Now, DeviceStatus.Active),
			new("c@example.com", "c", "en", "1.0.0", Now, Now, DeviceStatus.Stale),
			new("d@example.com", "d", null, " ", Now, Now, DeviceStatus.NoPush),
		];

		var summary = DeviceService.Summarize(devices);

		Assert.Equal(4, summary.Total);
		Assert.Equal(
			[KeyValuePair.Create(DeviceStatus.Active, 2), KeyValuePair.Create(DeviceStatus.Stale, 1), KeyValuePair.Create(DeviceStatus.NoPush, 1)],
			summary.ByStatus);
		Assert.Equal(
			[KeyValuePair.Create("1.1.0", 2), KeyValuePair.Create("(unknown)", 1), KeyValuePair.Create("1.0.0", 1)],
			summary.ByAppVersion);
		Assert.Equal(
			[KeyValuePair.Create("fr", 2), KeyValuePair.Create("(unknown)", 1), KeyValuePair.Create("en", 1)],
			summary.ByLang);
	}

	[Fact]
	public void Summarize_WithNoDevices_ListsEveryStatusAtZero()
	{
		var summary = DeviceService.Summarize([]);

		Assert.Equal(0, summary.Total);
		Assert.All(summary.ByStatus, pair => Assert.Equal(0, pair.Value));
		Assert.Equal(Enum.GetValues<DeviceStatus>().Length, summary.ByStatus.Count);
		Assert.Empty(summary.ByAppVersion);
	}

	private static DeviceEntity Entity(string email, string installId, string? fid, DateTimeOffset lastSeen, string lang, string appVersion) => new()
	{
		PartitionKey = email,
		RowKey = installId,
		fcmToken = fid,
		tokenHash = "hash-synthetic",
		lang = lang,
		appVersion = appVersion,
		createdAt = lastSeen.AddDays(-10),
		lastSeen = lastSeen,
	};

	private static IEnumerable<Page<DeviceEntity>> Missing()
	{
		throw new RequestFailedException(404, "Not found");
#pragma warning disable CS0162
		yield break;
#pragma warning restore CS0162
	}

	// Applies the query filter in memory, like the table would
	private static DeviceService CreateService(out List<string>? selected, params DeviceEntity[] entities)
	{
		var captured = new List<string>();
		selected = captured;
		var client = new Mock<TableClient>();
		client.Setup(x => x.QueryAsync(It.IsAny<Expression<Func<DeviceEntity, bool>>>(), It.IsAny<int?>(), It.IsAny<IEnumerable<string>>(), It.IsAny<CancellationToken>()))
			.Returns<Expression<Func<DeviceEntity, bool>>, int?, IEnumerable<string>?, CancellationToken>((filter, _, select, _) =>
			{
				captured.AddRange(select ?? []);
				var matches = entities.Where(filter.Compile()).ToList();
				return AsyncPageable<DeviceEntity>.FromPages([Page<DeviceEntity>.FromValues(matches, null, Mock.Of<Response>())]);
			});
		return CreateService(client);
	}

	private static DeviceService CreateService(Mock<TableClient> client)
	{
		var factory = new Mock<IAzureClientFactory<TableClient>>();
		factory.Setup(x => x.CreateClient("deviceTableClient")).Returns(client.Object);
		return new DeviceService(factory.Object);
	}
}
