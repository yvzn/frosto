using System.Linq.Expressions;
using Azure;
using Azure.Data.Tables;
using Frosto.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Azure;
using mobile_api.Models;
using mobile_api.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace mobile_api.Tests;

public class SignUpTests
{
	private const string Email = "user@example.com";

	private readonly List<ITableEntity> added = [];
	private readonly List<AppUserEntity> appUsers = [];

	[Fact]
	public async Task WritesTheSameRowsAsTheWebsiteSignUp()
	{
		var sut = CreateSut();

		var result = await sut.CreateAsync(Email, new(" Nantes ", " 44000 ", " France ", "f", "en"), CancellationToken.None);

		var created = Assert.IsType<ObjectResult>(result);
		Assert.Equal(201, created.StatusCode);
		var signupId = Assert.IsType<SignUpResponse>(created.Value).signupId;

		var location = Assert.Single(added.OfType<LocationEntity>());
		Assert.Equal(("France", signupId), (location.PartitionKey, location.RowKey));
		Assert.Equal(("Nantes", "44000", "France", Email, "en", "F"),
			(location.city, location.zipCode, location.country, location.users, location.lang, location.temperatureUnit));

		var user = Assert.Single(added.OfType<UserEntity>());
		Assert.Equal((signupId, Email, "true", "en"), (user.PartitionKey, user.email, user.userConsent, user.lang));

		var signUp = Assert.Single(added.OfType<SignUpEntity>());
		Assert.Equal(("France", signupId, "Nantes", "France", "F"),
			(signUp.PartitionKey, signUp.RowKey, signUp.city, signUp.country, signUp.temperatureUnit));
	}

	[Fact]
	public async Task NewUserGetsPushOnly()
	{
		var sut = CreateSut(locations: [Location("1", "other@example.com"), Location("2", Email, disabled: true)]);

		await sut.CreateAsync(Email, new("Nantes", null, "France", null, "fr"), CancellationToken.None);

		var appUser = Assert.Single(appUsers);
		Assert.Equal((Email, AppUserEntity.RowKeyValue, AppUserEntity.ChannelsPush), (appUser.PartitionKey, appUser.RowKey, appUser.channels));
	}

	[Fact]
	public async Task ExistingSubscriberKeepsEmails()
	{
		var sut = CreateSut(locations: [Location("1", $"other@example.com,{Email}")]);

		await sut.CreateAsync(Email, new("Nantes", null, "France", null, "fr"), CancellationToken.None);

		Assert.Empty(appUsers);
		Assert.Single(added.OfType<SignUpEntity>());
	}

	[Fact]
	public async Task DefaultsToCelsiusAndFrench()
	{
		var sut = CreateSut();

		await sut.CreateAsync(Email, new("Nantes", "", "France", "C", null), CancellationToken.None);

		var location = Assert.Single(added.OfType<LocationEntity>());
		Assert.Equal((null, null, "fr"), (location.temperatureUnit, location.zipCode, location.lang));
	}

	[Theory]
	[InlineData(null, "France", null)]
	[InlineData(" ", "France", null)]
	[InlineData("Nantes", "", null)]
	[InlineData("Nantes", "France", "123456789012345678901")]
	public async Task RejectsInvalidRequests(string? city, string? country, string? zipCode)
	{
		var sut = CreateSut();

		var result = await sut.CreateAsync(Email, new(city, zipCode, country, null, "fr"), CancellationToken.None);

		Assert.Equal(400, Assert.IsType<ObjectResult>(result).StatusCode);
		Assert.Empty(added);
		Assert.Empty(appUsers);
	}

	[Fact]
	public async Task RejectsMissingBodyAndLongNames()
	{
		var sut = CreateSut();

		Assert.Equal(400, Assert.IsType<ObjectResult>(await sut.CreateAsync(Email, null, CancellationToken.None)).StatusCode);
		Assert.Equal(400, Assert.IsType<ObjectResult>(
			await sut.CreateAsync(Email, new(new string('a', 101), null, "France", null, "fr"), CancellationToken.None)).StatusCode);
	}

	private static LocationEntity Location(string id, string users, bool? disabled = null) => new()
	{
		PartitionKey = "France",
		RowKey = id,
		city = "Paris",
		country = "France",
		users = users,
		disabled = disabled,
	};

	private SignUp CreateSut(LocationEntity[]? locations = null)
	{
		var tables = new Mock<IAzureClientFactory<TableClient>>();
		tables.Setup(f => f.CreateClient("validlocationTableClient")).Returns(QueryTable(locations ?? []));
		tables.Setup(f => f.CreateClient("signupTableClient")).Returns(WriteTable<SignUpEntity>());
		tables.Setup(f => f.CreateClient("userTableClient")).Returns(WriteTable<UserEntity>());
		tables.Setup(f => f.CreateClient("locationTableClient")).Returns(WriteTable<LocationEntity>());
		tables.Setup(f => f.CreateClient("appuserTableClient")).Returns(AppUserTable());
		tables.Setup(f => f.CreateClient("ratelimitTableClient")).Returns(Mock.Of<TableClient>());

		return new SignUp(
			tables.Object,
			new LocationFinder(tables.Object),
			new RateLimiter(tables.Object),
			new PlayIntegrity(Mock.Of<IPlayIntegrityDecoder>(), NullLogger<PlayIntegrity>.Instance));
	}

	private TableClient WriteTable<T>() where T : class, ITableEntity
	{
		var table = new Mock<TableClient>();
		table
			.Setup(t => t.AddEntityAsync(It.IsAny<T>(), It.IsAny<CancellationToken>()))
			.Callback((T entity, CancellationToken _) => added.Add(entity))
			.ReturnsAsync(Mock.Of<Response>());
		return table.Object;
	}

	private TableClient AppUserTable()
	{
		var table = new Mock<TableClient>();
		table
			.Setup(t => t.UpsertEntityAsync(It.IsAny<AppUserEntity>(), TableUpdateMode.Merge, It.IsAny<CancellationToken>()))
			.Callback((AppUserEntity entity, TableUpdateMode _, CancellationToken _) => appUsers.Add(entity))
			.ReturnsAsync(Mock.Of<Response>());
		return table.Object;
	}

	/// <summary>In-memory table: applies the query filter to the rows.</summary>
	private static TableClient QueryTable<T>(T[] rows) where T : class, ITableEntity
	{
		var table = new Mock<TableClient>();
		table
			.Setup(t => t.QueryAsync(It.IsAny<Expression<Func<T, bool>>>(), It.IsAny<int?>(), It.IsAny<IEnumerable<string>>(), It.IsAny<CancellationToken>()))
			.Returns((Expression<Func<T, bool>> filter, int? _, IEnumerable<string> _, CancellationToken _) =>
				AsyncPageable<T>.FromPages([Page<T>.FromValues([.. rows.Where(filter.Compile())], null, Mock.Of<Response>())]));
		return table.Object;
	}
}
