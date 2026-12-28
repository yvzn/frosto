using System.Linq.Expressions;
using Azure;
using Azure.Data.Tables;
using mobile_api.Services;
using Microsoft.Extensions.Azure;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace mobile_api.Tests;

public class AuthTests
{
	[Fact]
	public void CodePartitionKeyIsTheSameHashAsBefore()
		=> Assert.Equal(Secrets.Hash("user@example.com"), Frosto.Entities.AuthCodeEntity.PartitionKeyFor("user@example.com"));

	[Theory]
	[InlineData("  User@Example.COM ", "user@example.com")]
	[InlineData("a.b+c@sub.example.fr", "a.b+c@sub.example.fr")]
	public void TryNormalizeEmailAcceptsValidAddresses(string input, string expected)
	{
		Assert.True(Auth.TryNormalizeEmail(input, out var email));
		Assert.Equal(expected, email);
	}

	[Theory]
	[InlineData(null)]
	[InlineData("")]
	[InlineData("no-at-sign")]
	[InlineData("user@localhost")]
	[InlineData("a b@example.com")]
	[InlineData("Name <user@example.com>")]
	public void TryNormalizeEmailRejectsInvalidAddresses(string? input)
	{
		Assert.False(Auth.TryNormalizeEmail(input, out _));
	}

	[Theory]
	[InlineData("012345", true)]
	[InlineData("12345", false)]
	[InlineData("1234567", false)]
	[InlineData("12a456", false)]
	[InlineData("１２３４５６", false)]
	[InlineData(null, false)]
	public void IsWellFormedCode(string? code, bool expected)
	{
		Assert.Equal(expected, Auth.IsWellFormedCode(code));
	}

	[Fact]
	public void NewCodeHasSixDigits()
	{
		for (var i = 0; i < 100; i++)
		{
			Assert.True(Auth.IsWellFormedCode(Secrets.NewCode()));
		}
	}

	[Fact]
	public void DeviceTokenIs32BytesBase64Url()
	{
		var token = Secrets.NewDeviceToken();
		Assert.Equal(43, token.Length);
		Assert.DoesNotContain('+', token);
		Assert.DoesNotContain('/', token);
		Assert.DoesNotContain('=', token);
		Assert.NotEqual(token, Secrets.NewDeviceToken());
	}

	[Fact]
	public void CodeHashDependsOnCodeId()
	{
		Assert.NotEqual(Secrets.HashCode("id1", "123456"), Secrets.HashCode("id2", "123456"));
		Assert.True(Secrets.HashEquals(Secrets.HashCode("id1", "123456"), Secrets.HashCode("id1", "123456")));
		Assert.False(Secrets.HashEquals(Secrets.HashCode("id1", "123456"), Secrets.HashCode("id1", "123457")));
		Assert.False(Secrets.HashEquals(null, Secrets.HashCode("id1", "123456")));
	}

	[Theory]
	[InlineData("Bearer abc", "abc")]
	[InlineData("bearer  abc ", "abc")]
	[InlineData("Basic abc", null)]
	[InlineData("Bearer ", null)]
	[InlineData(null, null)]
	public void ReadBearerToken(string? header, string? expected)
	{
		Assert.Equal(expected, DeviceAuthentication.ReadBearerToken(header));
	}
}

public class RateLimiterTests
{
	[Fact]
	public void WindowIsUtcHour()
	{
		var now = new DateTimeOffset(2026, 12, 1, 15, 42, 0, TimeSpan.FromHours(1));
		Assert.Equal("2026120114", RateLimiter.Window(now));
		Assert.Equal(TimeSpan.FromMinutes(18), RateLimiter.UntilNextWindow(now));
	}

	[Fact]
	public void EmailKeyDoesNotContainTheEmail()
	{
		var key = RateLimiter.EmailKey("user@example.com");
		Assert.StartsWith("email:", key);
		Assert.DoesNotContain("example", key);
	}

	private const string HashKey = "test-key-of-at-least-32-characters";

	[Theory]
	[InlineData("203.0.113.7")]
	[InlineData("2001:db8::1")]
	public void IpKeyDoesNotContainTheAddress(string ip)
	{
		var key = RateLimiter.IpKey(ip);
		Assert.Matches("^ip:[0-9a-f]{64}$", key);
		Assert.DoesNotContain(ip, key);
	}

	[Fact]
	public void IpKeyIsStableForOneAddressAndOneHashKey()
	{
		var hashKey = IpHashKey.Parse(HashKey);
		Assert.Equal(RateLimiter.IpKey("203.0.113.7", hashKey), RateLimiter.IpKey("203.0.113.7", IpHashKey.Parse(HashKey)));
		Assert.NotEqual(RateLimiter.IpKey("203.0.113.7", hashKey), RateLimiter.IpKey("203.0.113.8", hashKey));
	}

	[Fact]
	public void IpKeyDependsOnTheHashKey()
	{
		var key = RateLimiter.IpKey("203.0.113.7", IpHashKey.Parse(HashKey));
		Assert.NotEqual(key, RateLimiter.IpKey("203.0.113.7", IpHashKey.Parse(HashKey + "2")));
		Assert.NotEqual(key, $"ip:{Secrets.Hash("203.0.113.7")}");
	}

	[Theory]
	[InlineData(null)]
	[InlineData("")]
	[InlineData("too short")]
	public void MissingOrShortHashKeyFallsBackToOneRandomKey(string? value)
	{
		var fallback = IpHashKey.Parse(value);
		Assert.Equal(32, fallback.Length);
		Assert.Equal(fallback, IpHashKey.Parse(null));
		Assert.NotEqual(new byte[32], fallback);
	}
}

public class ClientIpTests
{
	[Theory]
	[InlineData("203.0.113.7", "203.0.113.7")]
	[InlineData("203.0.113.7:51234", "203.0.113.7")]
	[InlineData("10.0.0.1, 203.0.113.7:51234", "203.0.113.7")]
	[InlineData("[2001:db8::1]:443", "2001:db8::1")]
	[InlineData("2001:db8::1", "2001:db8::1")]
	[InlineData("garbage", null)]
	[InlineData("", null)]
	[InlineData(null, null)]
	public void ParseTakesLastForwardedAddress(string? header, string? expected)
	{
		Assert.Equal(expected, ClientIp.Parse(header));
	}
}

public class AuthVerifyTests
{
	private const string Email = "user@example.com";
	private const string Code = "123456";
	private const string CodeId = "code-1";
	private static readonly string InstallId = Guid.NewGuid().ToString();

	private readonly List<(string PartitionKey, string RowKey)> deletedCodes = [];
	private readonly List<Frosto.Entities.DeviceEntity> upsertedDevices = [];
	private readonly List<(string PartitionKey, string RowKey)> deletedDevices = [];
	private readonly List<Frosto.Entities.AppUserEntity> addedAppUsers = [];

	[Fact]
	public async Task SignsInWhenNoDeletionIsPending()
	{
		var sut = CreateSut(appUser: new Frosto.Entities.AppUserEntity { PartitionKey = Email, RowKey = Frosto.Entities.AppUserEntity.RowKeyValue });

		var result = await sut.VerifyCodeAsync(Email, Code, InstallId, CancellationToken.None);

		Assert.IsType<Microsoft.AspNetCore.Mvc.OkObjectResult>(result);
		var device = Assert.Single(upsertedDevices);
		Assert.Equal((Email, InstallId), (device.PartitionKey, device.RowKey));
		Assert.Single(addedAppUsers);
	}

	[Fact]
	public async Task SignsInANewUser()
	{
		var sut = CreateSut(appUser: null);

		var result = await sut.VerifyCodeAsync(Email, Code, InstallId, CancellationToken.None);

		Assert.IsType<Microsoft.AspNetCore.Mvc.OkObjectResult>(result);
		Assert.Single(upsertedDevices);
	}

	[Fact]
	public async Task RefusesSignInWhileTheDeletionIsPending()
	{
		var sut = CreateSut(
			appUser: new Frosto.Entities.AppUserEntity
			{
				PartitionKey = Email,
				RowKey = Frosto.Entities.AppUserEntity.RowKeyValue,
				deletionRequestedAt = DateTimeOffset.UtcNow.AddHours(-1),
			},
			otherInstallEmail: "other@example.com");

		var result = await sut.VerifyCodeAsync(Email, Code, InstallId, CancellationToken.None);

		var problem = Assert.IsType<Microsoft.AspNetCore.Mvc.ObjectResult>(result);
		Assert.Equal(409, problem.StatusCode);
		Assert.Contains(Problem.ContentType, problem.ContentTypes);
		Assert.Equal("Account deletion pending", Assert.IsType<Microsoft.AspNetCore.Mvc.ProblemDetails>(problem.Value).Title);
		// The code is used up, and nothing else changes
		Assert.Equal([(Frosto.Entities.AuthCodeEntity.PartitionKeyFor(Email), CodeId)], deletedCodes);
		Assert.Empty(upsertedDevices);
		Assert.Empty(deletedDevices);
		Assert.Empty(addedAppUsers);
	}

	[Fact]
	public async Task RemovesTheDeviceWhenTheDeletionIsRequestedDuringSignIn()
	{
		var marked = new Frosto.Entities.AppUserEntity
		{
			PartitionKey = Email,
			RowKey = Frosto.Entities.AppUserEntity.RowKeyValue,
			deletionRequestedAt = DateTimeOffset.UtcNow,
		};
		// No marker at the first check, marker at the second one
		var sut = CreateSut(appUser: null, appUserAfterUpsert: marked);

		var result = await sut.VerifyCodeAsync(Email, Code, InstallId, CancellationToken.None);

		Assert.Equal(409, Assert.IsType<Microsoft.AspNetCore.Mvc.ObjectResult>(result).StatusCode);
		Assert.Single(upsertedDevices);
		Assert.Equal([(Email, InstallId)], deletedDevices);
		Assert.Empty(addedAppUsers);
	}

	[Fact]
	public async Task AWrongCodeIsRejectedTheSameWayWhenTheDeletionIsPending()
	{
		var sut = CreateSut(appUser: new Frosto.Entities.AppUserEntity
		{
			PartitionKey = Email,
			RowKey = Frosto.Entities.AppUserEntity.RowKeyValue,
			deletionRequestedAt = DateTimeOffset.UtcNow,
		});

		var result = await sut.VerifyCodeAsync(Email, "654321", InstallId, CancellationToken.None);

		var problem = Assert.IsType<Microsoft.AspNetCore.Mvc.ObjectResult>(result);
		Assert.Equal(400, problem.StatusCode);
		Assert.Empty(upsertedDevices);
	}

	private Auth CreateSut(Frosto.Entities.AppUserEntity? appUser, string? otherInstallEmail = null, Frosto.Entities.AppUserEntity? appUserAfterUpsert = null)
	{
		var codes = new[]
		{
			new Frosto.Entities.AuthCodeEntity
			{
				PartitionKey = Frosto.Entities.AuthCodeEntity.PartitionKeyFor(Email),
				RowKey = CodeId,
				codeHash = Secrets.HashCode(CodeId, Code),
				expiresAt = DateTimeOffset.UtcNow.AddMinutes(5),
				attempts = 0,
				lang = "en",
			},
		};
		var devices = otherInstallEmail is null
			? Array.Empty<Frosto.Entities.DeviceEntity>()
			: [new Frosto.Entities.DeviceEntity { PartitionKey = otherInstallEmail, RowKey = InstallId }];

		var codeTable = InMemoryTable(codes, deletedCodes);
		codeTable
			.Setup(t => t.UpdateEntityAsync(It.IsAny<Frosto.Entities.AuthCodeEntity>(), It.IsAny<ETag>(), It.IsAny<TableUpdateMode>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(Mock.Of<Response>());

		var deviceTable = InMemoryTable(devices, deletedDevices);
		deviceTable
			.Setup(t => t.UpsertEntityAsync(It.IsAny<Frosto.Entities.DeviceEntity>(), TableUpdateMode.Replace, It.IsAny<CancellationToken>()))
			.Callback((Frosto.Entities.DeviceEntity entity, TableUpdateMode _, CancellationToken _) => upsertedDevices.Add(entity))
			.ReturnsAsync(Mock.Of<Response>());

		var appUserTable = new Mock<TableClient>();
		var found = new Mock<NullableResponse<Frosto.Entities.AppUserEntity>>();
		// The row as it is now: appUserAfterUpsert once the device is written, if given
		Frosto.Entities.AppUserEntity? Current() => appUserAfterUpsert is not null && upsertedDevices.Count > 0 ? appUserAfterUpsert : appUser;
		found.SetupGet(r => r.HasValue).Returns(() => Current() is not null);
		found.SetupGet(r => r.Value).Returns(() => Current()!);
		appUserTable
			.Setup(t => t.GetEntityIfExistsAsync<Frosto.Entities.AppUserEntity>(Email, Frosto.Entities.AppUserEntity.RowKeyValue, It.IsAny<IEnumerable<string>>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(found.Object);
		appUserTable
			.Setup(t => t.AddEntityAsync(It.IsAny<Frosto.Entities.AppUserEntity>(), It.IsAny<CancellationToken>()))
			.Callback((Frosto.Entities.AppUserEntity entity, CancellationToken _) => addedAppUsers.Add(entity))
			.ReturnsAsync(Mock.Of<Response>());

		var tables = new Mock<IAzureClientFactory<TableClient>>();
		tables.Setup(f => f.CreateClient("authcodeTableClient")).Returns(codeTable.Object);
		tables.Setup(f => f.CreateClient("deviceTableClient")).Returns(deviceTable.Object);
		tables.Setup(f => f.CreateClient("appuserTableClient")).Returns(appUserTable.Object);

		return new Auth(
			tables.Object,
			new RateLimiter(tables.Object),
			new CodeMailer(Mock.Of<IHttpClientFactory>(), NullLogger<CodeMailer>.Instance),
			new PlayIntegrity(Mock.Of<IPlayIntegrityDecoder>(), NullLogger<PlayIntegrity>.Instance),
			NullLogger<Auth>.Instance);
	}

	/// <summary>Applies the query filter to the rows and records deletions.</summary>
	private static Mock<TableClient> InMemoryTable<T>(T[] rows, List<(string, string)> deleted) where T : class, ITableEntity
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
		return table;
	}
}
