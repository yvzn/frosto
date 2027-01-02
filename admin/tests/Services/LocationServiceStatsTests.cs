using admin.Services;
using Azure;
using Azure.Data.Tables;
using Microsoft.Extensions.Azure;
using Moq;

namespace admin.Tests.Services;

public class LocationServiceStatsTests
{
	private static readonly DateTimeOffset Now = new(2026, 12, 21, 10, 0, 0, TimeSpan.Zero);

	[Fact]
	public async Task NewLocationsPerMonth_UsesUserCreatedRatherThanLocationTimestamp()
	{
		var service = CreateService(
			validLocations: [Entity("France", "loc1", timestamp: Now)],
			users: [User("loc1", timestamp: Now, created: "2026-10-05T08:00:00.0000000+00:00")]);

		var result = await service.GetNewLocationsPerMonthAsync(3, Now, CancellationToken.None);

		Assert.Equal([("2026-10", 1), ("2026-11", 0), ("2026-12", 0)], Pairs(result));
	}

	[Fact]
	public async Task NewLocationsPerMonth_WhenUserHasNoCreated_UsesUserTimestamp()
	{
		var service = CreateService(
			validLocations: [Entity("France", "loc1", timestamp: Now)],
			users: [User("loc1", timestamp: new DateTimeOffset(2026, 11, 2, 0, 0, 0, TimeSpan.Zero), created: null)]);

		var result = await service.GetNewLocationsPerMonthAsync(3, Now, CancellationToken.None);

		Assert.Equal([("2026-10", 0), ("2026-11", 1), ("2026-12", 0)], Pairs(result));
	}

	[Fact]
	public async Task NewLocationsPerMonth_WhenNoUserMatches_FallsBackToLocationTimestamp()
	{
		var service = CreateService(
			validLocations: [Entity("France", "loc1", timestamp: new DateTimeOffset(2026, 9, 30, 23, 0, 0, TimeSpan.Zero))],
			users: [User("other", timestamp: Now, created: null)]);

		var result = await service.GetNewLocationsPerMonthAsync(4, Now, CancellationToken.None);

		Assert.Equal([("2026-09", 1), ("2026-10", 0), ("2026-11", 0), ("2026-12", 0)], Pairs(result));
	}

	[Fact]
	public async Task NewLocationsPerMonth_WithSeveralUsers_UsesTheEarliest()
	{
		var service = CreateService(
			validLocations: [Entity("France", "loc1", timestamp: Now)],
			users:
			[
				User("loc1", timestamp: Now, created: "2026-12-01T00:00:00Z"),
				User("loc1", timestamp: Now, created: "2026-11-15T00:00:00Z"),
			]);

		var result = await service.GetNewLocationsPerMonthAsync(2, Now, CancellationToken.None);

		Assert.Equal([("2026-11", 1), ("2026-12", 0)], Pairs(result));
	}

	[Fact]
	public async Task NewLocationsPerMonth_IgnoresMonthsOutsideTheWindow()
	{
		var service = CreateService(
			validLocations:
			[
				Entity("France", "old", timestamp: Now),
				Entity("France", "recent", timestamp: Now),
			],
			users:
			[
				User("old", timestamp: Now, created: "2020-01-01T00:00:00Z"),
				User("recent", timestamp: Now, created: "2026-12-20T00:00:00Z"),
			]);

		var result = await service.GetNewLocationsPerMonthAsync(2, Now, CancellationToken.None);

		Assert.Equal([("2026-11", 0), ("2026-12", 1)], Pairs(result));
	}

	[Fact]
	public async Task NewLocationsPerMonth_IgnoresDisabledUsers()
	{
		var service = CreateService(
			validLocations: [Entity("France", "loc1", timestamp: new DateTimeOffset(2026, 9, 30, 23, 0, 0, TimeSpan.Zero))],
			users: [User("loc1", timestamp: Now, created: "2026-11-05T08:00:00Z", disabled: true)]);

		var result = await service.GetNewLocationsPerMonthAsync(3, Now, CancellationToken.None);

		Assert.Equal([("2026-10", 0), ("2026-11", 0), ("2026-12", 0)], Pairs(result));
	}

	[Theory]
	[InlineData(false)]
	[InlineData(null)]
	public async Task NewLocationsPerMonth_KeepsUsersNotDisabled(bool? disabled)
	{
		var service = CreateService(
			validLocations: [Entity("France", "loc1", timestamp: Now)],
			users: [User("loc1", timestamp: Now, created: "2026-11-05T08:00:00Z", disabled: disabled)]);

		var result = await service.GetNewLocationsPerMonthAsync(3, Now, CancellationToken.None);

		Assert.Equal([("2026-10", 0), ("2026-11", 1), ("2026-12", 0)], Pairs(result));
	}

	[Fact]
	public async Task NewLocationsPerMonth_SpansYearBoundary()
	{
		var service = CreateService(validLocations: [], users: []);

		var result = await service.GetNewLocationsPerMonthAsync(14, Now, CancellationToken.None);

		Assert.Equal(14, result.Count);
		Assert.Equal("2025-11", result[0].Month);
		Assert.Equal("2026-12", result[^1].Month);
		Assert.All(result, m => Assert.Equal(0, m.Count));
	}

	private static (string Month, int Count)[] Pairs(IReadOnlyList<MonthlyCount> counts)
		=> counts.Select(c => (c.Month, c.Count)).ToArray();

	private static TableEntity Entity(string partitionKey, string rowKey, DateTimeOffset timestamp)
		=> new(partitionKey, rowKey) { Timestamp = timestamp };

	private static TableEntity User(string locationRowKey, DateTimeOffset timestamp, string? created, bool? disabled = null)
	{
		var entity = new TableEntity(locationRowKey, Guid.NewGuid().ToString()) { Timestamp = timestamp };
		if (created is not null)
		{
			entity["created"] = created;
		}
		if (disabled is not null)
		{
			entity["disabled"] = disabled.Value;
		}
		return entity;
	}

	private static TableClient Client(IReadOnlyList<TableEntity> entities)
	{
		var client = new Mock<TableClient>();
		client
			.Setup(x => x.QueryAsync<TableEntity>(It.IsAny<string>(), It.IsAny<int?>(), It.IsAny<IEnumerable<string>>(), It.IsAny<CancellationToken>()))
			.Returns(() => AsyncPageable<TableEntity>.FromPages([Page<TableEntity>.FromValues(entities.ToList(), null, Mock.Of<Response>())]));
		return client.Object;
	}

	private static LocationService CreateService(IReadOnlyList<TableEntity> validLocations, IReadOnlyList<TableEntity> users)
	{
		var factory = new Mock<IAzureClientFactory<TableClient>>();
		factory.Setup(x => x.CreateClient(It.IsAny<string>())).Returns(Client([]));
		factory.Setup(x => x.CreateClient("validlocationTableClient")).Returns(Client(validLocations));
		factory.Setup(x => x.CreateClient("userTableClient")).Returns(Client(users));
		return new LocationService(factory.Object);
	}
}
