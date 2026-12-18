using mobile_api.Services;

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
