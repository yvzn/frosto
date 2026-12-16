using System.Linq.Expressions;
using System.Text.Json;
using Azure;
using Azure.Data.Tables;
using Frosto.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Azure;
using Microsoft.Extensions.Logging.Abstractions;
using mobile_api.Services;
using Moq;

namespace mobile_api.Tests;

public class LocationsTests
{
	private const string Email = "user@example.com";
	private static readonly weather.Forecast Frost = new(new DateOnly(2026, 12, 15), -2.5m, 4m);

	[Theory]
	[InlineData("user@example.com", true)]
	[InlineData("other@example.com, User@Example.com ", true)]
	[InlineData("other-user@example.com", false)]
	[InlineData("user@example.com.fr", false)]
	[InlineData("", false)]
	[InlineData(null, false)]
	public void HasUserComparesWholeNormalizedEmails(string? users, bool expected)
	{
		Assert.Equal(expected, LocationFinder.HasUser(users, Email));
	}

	[Fact]
	public async Task ReturnsOnlyActiveLocationsOfTheCaller()
	{
		var sut = CreateSut(locations:
		[
			Location("1", "Paris", "other@example.com,USER@example.com"),
			Location("2", "Lyon", "other@example.com"),
			Location("3", "Annecy", Email, disabled: true),
			Location("4", "Brest", Email, minThreshold: 3, temperatureUnit: "F"),
		]);

		var result = await sut.GetLocationsAsync(Email, CancellationToken.None);

		Assert.Equal(["4", "1"], result.locations.Select(l => l.id));
		Assert.Equal((3m, "F"), (result.locations[0].temperatureThreshold, result.locations[0].temperatureUnit));
		Assert.Equal(1m, result.locations[1].temperatureThreshold);
		Assert.Empty(result.pending);
	}

	[Fact]
	public async Task ReturnsPendingSignUpsOfTheCaller()
	{
		var sut = CreateSut(
			signUps:
			[
				new() { PartitionKey = "France", RowKey = "s1", city = "Nantes", country = "France" },
				new() { PartitionKey = "France", RowKey = "s2", city = "Lille", country = "France" },
			],
			users:
			[
				new() { PartitionKey = "s1", RowKey = "u1", email = " User@example.com" },
				new() { PartitionKey = "s2", RowKey = "u2", email = "other@example.com" },
				// processed signup: the user row stays, the signup row is gone
				new() { PartitionKey = "s3", RowKey = "u3", email = Email },
			]);

		var result = await sut.GetLocationsAsync(Email, CancellationToken.None);

		Assert.Equal("Nantes", Assert.Single(result.pending).city);
		Assert.Empty(result.locations);
	}

	[Theory]
	[InlineData("missing")]
	[InlineData("not-mine")]
	[InlineData("disabled")]
	public async Task ForecastIsNotFoundWhenLocationIsNotVisible(string id)
	{
		var sut = CreateSut(locations:
		[
			Location("not-mine", "Lyon", "other@example.com"),
			Location("disabled", "Annecy", Email, disabled: true),
		]);

		var result = await sut.GetForecastAsync(Email, id, CancellationToken.None);

		Assert.Equal(404, Assert.IsType<ObjectResult>(result).StatusCode);
	}

	[Fact]
	public async Task ForecastPayload()
	{
		var sut = CreateSut(locations: [Location("1", "Paris", Email)]);

		var result = await sut.GetForecastAsync(Email, "1", CancellationToken.None);

		var payload = Assert.IsType<OkObjectResult>(result).Value;
		Assert.Equal(
			"""{"location":{"id":"1","city":"Paris","country":"France","temperatureThreshold":1.0,"temperatureUnit":null},"forecasts":[{"date":"2026-12-15","minimum":-2.5,"maximum":4,"isApparentTemperature":false}]}""",
			JsonSerializer.Serialize(payload, JsonSerializerOptions.Web));
	}

	[Fact]
	public async Task ForecastIsBadGatewayWhenUnavailable()
	{
		var provider = new Mock<weather.IWeatherForecastProvider>();
		provider
			.Setup(p => p.GetDailyForecastsAsync(It.IsAny<ILocation>(), It.IsAny<CancellationToken>()))
			.ThrowsAsync(new weather.WeatherForecastException("down"));
		var sut = CreateSut(locations: [Location("1", "Paris", Email)], provider: provider.Object);

		var result = await sut.GetForecastAsync(Email, "1", CancellationToken.None);

		Assert.Equal(502, Assert.IsType<ObjectResult>(result).StatusCode);
	}

	private static LocationEntity Location(
		string id, string city, string users, bool? disabled = null, double? minThreshold = null, string? temperatureUnit = null)
		=> new()
		{
			PartitionKey = "France",
			RowKey = id,
			city = city,
			country = "France",
			coordinates = "48.85,2.35",
			users = users,
			disabled = disabled,
			minThreshold = minThreshold,
			temperatureUnit = temperatureUnit,
		};

	private static Locations CreateSut(
		LocationEntity[]? locations = null,
		SignUpEntity[]? signUps = null,
		UserEntity[]? users = null,
		weather.IWeatherForecastProvider? provider = null)
	{
		var tables = new Mock<IAzureClientFactory<TableClient>>();
		tables.Setup(f => f.CreateClient("validlocationTableClient")).Returns(Table(locations ?? []));
		tables.Setup(f => f.CreateClient("signupTableClient")).Returns(Table(signUps ?? []));
		tables.Setup(f => f.CreateClient("userTableClient")).Returns(Table(users ?? []));

		return new Locations(
			new LocationFinder(tables.Object),
			new weather.WeatherForecastService(provider ?? ProviderOf(Frost)),
			NullLogger<Locations>.Instance);
	}

	private static weather.IWeatherForecastProvider ProviderOf(params List<weather.Forecast> forecasts)
	{
		var provider = new Mock<weather.IWeatherForecastProvider>();
		provider.Setup(p => p.GetDailyForecastsAsync(It.IsAny<ILocation>(), It.IsAny<CancellationToken>())).ReturnsAsync(forecasts);
		return provider.Object;
	}

	/// <summary>In-memory table: applies the query filter to the rows.</summary>
	private static TableClient Table<T>(T[] rows) where T : class, ITableEntity
	{
		var table = new Mock<TableClient>();
		table
			.Setup(t => t.QueryAsync(It.IsAny<Expression<Func<T, bool>>>(), It.IsAny<int?>(), It.IsAny<IEnumerable<string>>(), It.IsAny<CancellationToken>()))
			.Returns((Expression<Func<T, bool>> filter, int? _, IEnumerable<string> _, CancellationToken _) =>
				AsyncPageable<T>.FromPages([Page<T>.FromValues([.. rows.Where(filter.Compile())], null, Mock.Of<Response>())]));
		return table.Object;
	}
}
