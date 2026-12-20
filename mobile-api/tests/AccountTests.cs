using System.Linq.Expressions;
using Azure;
using Azure.Data.Tables;
using Frosto.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Azure;
using Moq;

namespace mobile_api.Tests;

public class AccountTests
{
	private const string Email = "user@example.com";
	private const string OtherEmail = "other@example.com";

	private readonly List<UnsubscribeEntity> unsubscribes = [];
	private readonly List<AppUserEntity> appUsers = [];
	private readonly List<(string PartitionKey, string RowKey)> deletedDevices = [];
	private readonly List<(string PartitionKey, string RowKey)> deletedCodes = [];

	[Fact]
	public async Task CreatesAnAppUnsubscribeRequest()
	{
		var sut = CreateSut();

		var result = await sut.DeleteAsync(Device("install-1", lang: "en"), "  not useful  ", CancellationToken.None);

		Assert.IsType<NoContentResult>(result);
		var unsubscribe = Assert.Single(unsubscribes);
		Assert.Equal((nameof(UnsubscribeEntity), Email, "not useful", "app", "en"),
			(unsubscribe.PartitionKey, unsubscribe.email, unsubscribe.reason, unsubscribe.origin, unsubscribe.lang));
		Assert.True(Guid.TryParse(unsubscribe.RowKey, out _));
		Assert.Null(unsubscribe.locid);
	}

	[Fact]
	public async Task MarksTheAppUserWithoutChangingTheChannels()
	{
		var sut = CreateSut();
		var before = DateTimeOffset.UtcNow;

		await sut.DeleteAsync(Device("install-1"), null, CancellationToken.None);

		var appUser = Assert.Single(appUsers);
		Assert.Equal((Email, AppUserEntity.RowKeyValue), (appUser.PartitionKey, appUser.RowKey));
		Assert.True(appUser.deletionRequestedAt >= before);
		// Merge: null fields are left as they are
		Assert.Null(appUser.channels);
	}

	[Fact]
	public async Task DeletesEveryDeviceAndCodeOfTheUserOnly()
	{
		var sut = CreateSut(devices:
		[
			Device("install-1"),
			Device("install-2"),
			new DeviceEntity { PartitionKey = OtherEmail, RowKey = "install-3" },
		], codes:
		[
			new AuthCodeEntity { PartitionKey = AuthCodeEntity.PartitionKeyFor(Email), RowKey = "code-1" },
			new AuthCodeEntity { PartitionKey = AuthCodeEntity.PartitionKeyFor(OtherEmail), RowKey = "code-2" },
		]);

		await sut.DeleteAsync(Device("install-1"), null, CancellationToken.None);

		Assert.Equal([(Email, "install-1"), (Email, "install-2")], deletedDevices.Order());
		Assert.Equal([(AuthCodeEntity.PartitionKeyFor(Email), "code-1")], deletedCodes);
	}

	[Theory]
	[InlineData(null, null)]
	[InlineData("   ", null)]
	[InlineData(" ok ", "ok")]
	public void TrimsTheReason(string? reason, string? expected)
		=> Assert.Equal(expected, Account.TrimReason(reason));

	[Fact]
	public void CutsLongReasons()
		=> Assert.Equal(500, Account.TrimReason(new string('a', 600))!.Length);

	private static DeviceEntity Device(string installId, string? lang = "fr") => new()
	{
		PartitionKey = Email,
		RowKey = installId,
		lang = lang,
	};

	private Account CreateSut(DeviceEntity[]? devices = null, AuthCodeEntity[]? codes = null)
	{
		var unsubscribeTable = new Mock<TableClient>();
		unsubscribeTable
			.Setup(t => t.AddEntityAsync(It.IsAny<UnsubscribeEntity>(), It.IsAny<CancellationToken>()))
			.Callback((UnsubscribeEntity entity, CancellationToken _) => unsubscribes.Add(entity))
			.ReturnsAsync(Mock.Of<Response>());

		var appUserTable = new Mock<TableClient>();
		appUserTable
			.Setup(t => t.UpsertEntityAsync(It.IsAny<AppUserEntity>(), TableUpdateMode.Merge, It.IsAny<CancellationToken>()))
			.Callback((AppUserEntity entity, TableUpdateMode _, CancellationToken _) => appUsers.Add(entity))
			.ReturnsAsync(Mock.Of<Response>());

		var tables = new Mock<IAzureClientFactory<TableClient>>();
		tables.Setup(f => f.CreateClient("unsubscribeTableClient")).Returns(unsubscribeTable.Object);
		tables.Setup(f => f.CreateClient("appuserTableClient")).Returns(appUserTable.Object);
		tables.Setup(f => f.CreateClient("deviceTableClient")).Returns(DeletableTable(devices ?? [], deletedDevices));
		tables.Setup(f => f.CreateClient("authcodeTableClient")).Returns(DeletableTable(codes ?? [], deletedCodes));

		return new Account(tables.Object);
	}

	/// <summary>In-memory table: applies the query filter to the rows and records deletions.</summary>
	private static TableClient DeletableTable<T>(T[] rows, List<(string, string)> deleted) where T : class, ITableEntity
	{
		var table = new Mock<TableClient>();
		table
			.Setup(t => t.QueryAsync(It.IsAny<Expression<Func<T, bool>>>(), It.IsAny<int?>(), It.IsAny<IEnumerable<string>>(), It.IsAny<CancellationToken>()))
			.Returns((Expression<Func<T, bool>> filter, int? _, IEnumerable<string> _, CancellationToken _) =>
				AsyncPageable<T>.FromPages([Page<T>.FromValues([.. rows.Where(filter.Compile())], null, Mock.Of<Response>())]));
		table
			.Setup(t => t.DeleteEntityAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<ETag>(), It.IsAny<CancellationToken>()))
			.Callback((string partitionKey, string rowKey, ETag _, CancellationToken _) => deleted.Add((partitionKey, rowKey)))
			.ReturnsAsync(Mock.Of<Response>());
		return table.Object;
	}
}
