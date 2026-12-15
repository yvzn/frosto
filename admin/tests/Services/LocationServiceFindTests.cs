using System.Linq.Expressions;
using admin.Models;
using admin.Services;
using Azure;
using Azure.Data.Tables;
using Frosto.Entities;
using Microsoft.Extensions.Azure;
using Moq;

namespace admin.Tests.Services;

public class LocationServiceFindTests
{
	[Theory]
	[InlineData(true, null)]
	[InlineData(true, false)]
	[InlineData(null, true)]
	[InlineData(false, true)]
	public async Task FindValidLocation_PrefersActiveLocationWhateverTheOrder(bool? firstDisabled, bool? secondDisabled)
	{
		var service = CreateService(
			CreateEntity("first", "Paris", firstDisabled),
			CreateEntity("second", "Paris", secondDisabled));

		var found = await service.FindValidLocationAsync("Paris", "France", CancellationToken.None);

		Assert.NotNull(found);
		Assert.Equal(firstDisabled == true ? "second" : "first", found.RowKey);
		Assert.False(found.disabled);
	}

	[Fact]
	public async Task FindValidLocation_WhenAllMatchesAreDisabled_ReturnsFirstDisabledLocation()
	{
		var service = CreateService(
			CreateEntity("first", "Paris", disabled: true),
			CreateEntity("second", "Paris", disabled: true));

		var found = await service.FindValidLocationAsync("Paris", "France", CancellationToken.None);

		Assert.NotNull(found);
		Assert.Equal("first", found.RowKey);
		Assert.True(found.disabled);
	}

	[Fact]
	public async Task FindValidLocation_DoesNotPreferActiveLocationOfAnotherCity()
	{
		var service = CreateService(
			CreateEntity("paris", "Paris", disabled: true),
			CreateEntity("lyon", "Lyon", disabled: null));

		var found = await service.FindValidLocationAsync(" PARIS ", "france", CancellationToken.None);

		Assert.NotNull(found);
		Assert.Equal("paris", found.RowKey);
		Assert.True(found.disabled);
	}

	[Fact]
	public async Task FindValidLocation_WhenNoCityMatches_ReturnsNull()
	{
		var service = CreateService(CreateEntity("lyon", "Lyon", disabled: true));

		Assert.Null(await service.FindValidLocationAsync("Paris", "France", CancellationToken.None));
	}

	private static LocationEntity CreateEntity(string rowKey, string city, bool? disabled) => new()
	{
		PartitionKey = "France",
		RowKey = rowKey,
		city = city,
		country = "France",
		users = $"{rowKey}@example.com",
		disabled = disabled,
	};

	private static LocationService CreateService(params LocationEntity[] entities)
	{
		var client = new Mock<TableClient>();
		client
			.Setup(x => x.QueryAsync(It.IsAny<Expression<Func<LocationEntity, bool>>>(), null, null, It.IsAny<CancellationToken>()))
			.Returns(AsyncPageable<LocationEntity>.FromPages([Page<LocationEntity>.FromValues(entities, null, Mock.Of<Response>())]));

		var factory = new Mock<IAzureClientFactory<TableClient>>();
		factory.Setup(x => x.CreateClient(It.IsAny<string>())).Returns(client.Object);
		return new LocationService(factory.Object);
	}
}
