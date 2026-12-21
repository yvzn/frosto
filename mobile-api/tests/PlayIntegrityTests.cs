using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using mobile_api.Services;
using Azure;
using Azure.Data.Tables;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Azure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Verdict = mobile_api.Services.PlayIntegrity.Verdict;

namespace mobile_api.Tests;

public class PlayIntegrityTests
{
	private const string PackageName = "net.frostalerts.app";
	private const string Route = "v1/auth/code";
	private const string Body = """{"email":"user@example.com","lang":"en","userConsent":true}""";
	private static readonly DateTimeOffset Now = DateTimeOffset.FromUnixTimeMilliseconds(1_800_000_000_000);

	[Fact]
	public void RequestHashIsSha256OfRouteLineFeedAndBody()
	{
		var expected = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(Route + "\n" + Body)));
		Assert.Equal(expected, PlayIntegrity.RequestHash(Route, Encoding.UTF8.GetBytes(Body)));
	}

	/// <summary>Same value in the Android app tests (IntegrityInterceptorTest): both sides must hash alike.</summary>
	[Fact]
	public void RequestHashMatchesTheApp()
		=> Assert.Equal("a39306e7ec0d04399ca129fc49e7a0662de1868c72ec912a12272d04691f16e0", PlayIntegrity.RequestHash(Route, Encoding.UTF8.GetBytes(Body)));

	[Fact]
	public void RequestHashDependsOnRouteAndBody()
	{
		var hash = PlayIntegrity.RequestHash(Route, Encoding.UTF8.GetBytes(Body));
		Assert.NotEqual(hash, PlayIntegrity.RequestHash("v1/auth/verify", Encoding.UTF8.GetBytes(Body)));
		Assert.NotEqual(hash, PlayIntegrity.RequestHash(Route, Encoding.UTF8.GetBytes(Body + " ")));
	}

	[Fact]
	public void AcceptsGenuineAppOnTrustedDevice()
		=> Assert.Equal(Verdict.Accepted, Evaluate(Payload()));

	[Fact]
	public void AcceptsNumericTimestampAndStrongIntegrity()
		=> Assert.Equal(Verdict.Accepted, Evaluate(Payload(
			timestamp: Now.ToUnixTimeMilliseconds(),
			deviceVerdicts: ["MEETS_BASIC_INTEGRITY", "MEETS_DEVICE_INTEGRITY", "MEETS_STRONG_INTEGRITY"])));

	[Fact]
	public void RejectsOtherPackage()
	{
		Assert.Equal(Verdict.WrongPackage, Evaluate(Payload(requestPackageName: "com.example.other")));
		Assert.Equal(Verdict.UnrecognizedApp, Evaluate(Payload(appPackageName: "com.example.other")));
	}

	[Fact]
	public void RejectsTokenForAnotherRequest()
	{
		Assert.Equal(Verdict.WrongRequestHash, Evaluate(Payload(requestHash: PlayIntegrity.RequestHash("v1/auth/verify", Encoding.UTF8.GetBytes(Body)))));
		Assert.Equal(Verdict.WrongRequestHash, Evaluate(Payload(requestHash: null)));
	}

	[Theory]
	[InlineData(-6)]
	[InlineData(2)]
	public void RejectsOldOrFutureToken(int minutesFromNow)
		=> Assert.Equal(Verdict.Expired, Evaluate(Payload(timestamp: Now.AddMinutes(minutesFromNow).ToUnixTimeMilliseconds().ToString())));

	[Fact]
	public void RejectsMissingTimestamp()
		=> Assert.Equal(Verdict.Expired, Evaluate(Payload(noTimestamp: true)));

	[Theory]
	[InlineData("UNRECOGNIZED_VERSION")]
	[InlineData("UNEVALUATED")]
	public void RejectsAppNotFromPlay(string appVerdict)
		=> Assert.Equal(Verdict.UnrecognizedApp, Evaluate(Payload(appVerdict: appVerdict)));

	[Fact]
	public void RejectsDeviceWithoutDeviceIntegrity()
	{
		Assert.Equal(Verdict.UntrustedDevice, Evaluate(Payload(deviceVerdicts: ["MEETS_BASIC_INTEGRITY"])));
		Assert.Equal(Verdict.UntrustedDevice, Evaluate(Payload(deviceVerdicts: [])));
		Assert.Equal(Verdict.UntrustedDevice, Evaluate(Payload(defaultDeviceVerdicts: false)));
	}

	[Fact]
	public void RejectsEmptyPayload()
		=> Assert.Equal(Verdict.WrongPackage, Evaluate(JsonDocument.Parse("{}").RootElement));

	[Fact]
	public async Task RejectsRequestWithoutTokenWithoutCallingGoogle()
	{
		var decoder = new Mock<IPlayIntegrityDecoder>(MockBehavior.Strict);
		var result = await new PlayIntegrity(decoder.Object, NullLogger<PlayIntegrity>.Instance)
			.CheckAsync(Request(token: null), Route, CancellationToken.None);
		AssertStatus(StatusCodes.Status403Forbidden, result);
	}

	[Theory]
	[InlineData("not a token")]
	[InlineData("<script>")]
	[InlineData("abc\u00e9")]
	public async Task RejectsMalformedTokenWithoutCallingGoogle(string token)
	{
		var decoder = new Mock<IPlayIntegrityDecoder>(MockBehavior.Strict);
		var result = await new PlayIntegrity(decoder.Object, NullLogger<PlayIntegrity>.Instance)
			.CheckAsync(Request(token: token), Route, CancellationToken.None);
		AssertStatus(StatusCodes.Status403Forbidden, result);
	}

	[Fact]
	public async Task RejectsOversizedTokenWithoutCallingGoogle()
	{
		var decoder = new Mock<IPlayIntegrityDecoder>(MockBehavior.Strict);
		var result = await new PlayIntegrity(decoder.Object, NullLogger<PlayIntegrity>.Instance)
			.CheckAsync(Request(token: new string('a', PlayIntegrity.MaxTokenLength + 1)), Route, CancellationToken.None);
		AssertStatus(StatusCodes.Status403Forbidden, result);
	}

	[Theory]
	[InlineData("eyJhbGciOiJBMjU2S1ciLCJlbmMiOiJBMjU2R0NNIn0.abc_DEF-123.xyz")]
	[InlineData("AbC+/0123==")]
	public void AcceptsBase64LikeTokens(string token) => Assert.True(PlayIntegrity.IsWellFormed(token));

	[Fact]
	public async Task DecoderStopsCallingGoogleOnceTheHourlyCapIsReached()
	{
		var rateLimitTable = new Mock<TableClient>();
		var full = new Mock<NullableResponse<Frosto.Entities.RateLimitEntity>>();
		full.SetupGet(r => r.HasValue).Returns(true);
		full.SetupGet(r => r.Value).Returns(new Frosto.Entities.RateLimitEntity { count = AppSettings.PlayIntegrityDecodesPerHour });
		rateLimitTable
			.Setup(t => t.GetEntityIfExistsAsync<Frosto.Entities.RateLimitEntity>(
				GooglePlayIntegrityDecoder.DecodeKey, It.IsAny<string>(), It.IsAny<IEnumerable<string>>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(full.Object);
		var tables = new Mock<IAzureClientFactory<TableClient>>();
		tables.Setup(f => f.CreateClient("ratelimitTableClient")).Returns(rateLimitTable.Object);
		var http = new Mock<IHttpClientFactory>(MockBehavior.Strict);

		var decoder = new GooglePlayIntegrityDecoder(http.Object, new RateLimiter(tables.Object));

		await Assert.ThrowsAsync<InvalidOperationException>(() => decoder.DecodeAsync("token", CancellationToken.None));
	}

	[Fact]
	public async Task RejectsTokenGoogleCannotDecode()
	{
		var result = await Check(decoded: null);
		AssertStatus(StatusCodes.Status403Forbidden, result);
	}

	[Fact]
	public async Task RejectsTokenForAnotherBody()
	{
		var payload = Payload(requestHash: PlayIntegrity.RequestHash(Route, Encoding.UTF8.GetBytes("{}")), timestamp: DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString());
		AssertStatus(StatusCodes.Status403Forbidden, await Check(payload));
	}

	[Fact]
	public async Task AcceptsValidTokenAndLeavesTheBodyReadable()
	{
		var request = Request();
		var payload = Payload(timestamp: DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString());
		var decoder = new Mock<IPlayIntegrityDecoder>();
		decoder.Setup(d => d.DecodeAsync("token", It.IsAny<CancellationToken>())).ReturnsAsync(payload);

		var result = await new PlayIntegrity(decoder.Object, NullLogger<PlayIntegrity>.Instance).CheckAsync(request, Route, CancellationToken.None);

		Assert.Null(result);
		Assert.Equal(Body, await new StreamReader(request.Body).ReadToEndAsync());
	}

	[Fact]
	public async Task FailsClosedWhenGoogleCannotBeReached()
	{
		var decoder = new Mock<IPlayIntegrityDecoder>();
		decoder.Setup(d => d.DecodeAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ThrowsAsync(new HttpRequestException("down"));

		var result = await new PlayIntegrity(decoder.Object, NullLogger<PlayIntegrity>.Instance).CheckAsync(Request(), Route, CancellationToken.None);

		AssertStatus(StatusCodes.Status503ServiceUnavailable, result);
	}

	[Fact]
	public async Task RejectsOversizedBody()
	{
		var decoder = new Mock<IPlayIntegrityDecoder>(MockBehavior.Strict);
		var result = await new PlayIntegrity(decoder.Object, NullLogger<PlayIntegrity>.Instance)
			.CheckAsync(Request(body: new string('a', PlayIntegrity.MaxBodyLength + 1)), Route, CancellationToken.None);
		AssertStatus(StatusCodes.Status400BadRequest, result);
	}

	[Fact]
	public async Task SkipsTheCheckWhenTurnedOff()
	{
		var previous = Environment.GetEnvironmentVariable("PLAY_INTEGRITY_ENABLED");
		Environment.SetEnvironmentVariable("PLAY_INTEGRITY_ENABLED", "false");
		try
		{
			var decoder = new Mock<IPlayIntegrityDecoder>(MockBehavior.Strict);
			var result = await new PlayIntegrity(decoder.Object, NullLogger<PlayIntegrity>.Instance)
				.CheckAsync(Request(token: null), Route, CancellationToken.None);
			Assert.Null(result);
		}
		finally
		{
			Environment.SetEnvironmentVariable("PLAY_INTEGRITY_ENABLED", previous);
		}
	}

	[Theory]
	[InlineData(null, true)]
	[InlineData("", true)]
	[InlineData("yes", true)]
	[InlineData("true", true)]
	[InlineData("False", false)]
	public void IsOnUnlessExplicitlyFalse(string? value, bool expected)
	{
		var previous = Environment.GetEnvironmentVariable("PLAY_INTEGRITY_ENABLED");
		Environment.SetEnvironmentVariable("PLAY_INTEGRITY_ENABLED", value);
		try
		{
			Assert.Equal(expected, AppSettings.PlayIntegrityEnabled);
		}
		finally
		{
			Environment.SetEnvironmentVariable("PLAY_INTEGRITY_ENABLED", previous);
		}
	}

	[Fact]
	public void KeyMustBeBase64ServiceAccountJson()
	{
		var json = """{"type":"service_account","project_id":"test"}""";
		Assert.Equal(json, PlayIntegrityKey.Decode(Convert.ToBase64String(Encoding.UTF8.GetBytes(json))));
		Assert.Throws<InvalidOperationException>(() => PlayIntegrityKey.Decode(null));
		Assert.Throws<InvalidOperationException>(() => PlayIntegrityKey.Decode("not base64!"));
		Assert.Throws<InvalidOperationException>(() => PlayIntegrityKey.Decode(Convert.ToBase64String("""{"type":"user"}"""u8.ToArray())));
	}

	private static Verdict Evaluate(JsonElement payload)
		=> PlayIntegrity.Evaluate(payload, PackageName, PlayIntegrity.RequestHash(Route, Encoding.UTF8.GetBytes(Body)), Now);

	private static async Task<IActionResult?> Check(JsonElement? decoded)
	{
		var decoder = new Mock<IPlayIntegrityDecoder>();
		decoder.Setup(d => d.DecodeAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(decoded);
		return await new PlayIntegrity(decoder.Object, NullLogger<PlayIntegrity>.Instance).CheckAsync(Request(), Route, CancellationToken.None);
	}

	private static HttpRequest Request(string? token = "token", string body = Body)
	{
		var context = new DefaultHttpContext();
		context.Request.Method = "POST";
		context.Request.ContentType = "application/json";
		context.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(body));
		if (token is not null)
		{
			context.Request.Headers[PlayIntegrity.HeaderName] = token;
		}
		return context.Request;
	}

	private static void AssertStatus(int expected, IActionResult? result)
		=> Assert.Equal(expected, Assert.IsType<ObjectResult>(result).StatusCode);

	/// <summary>A verdict as Google decodes it (<c>tokenPayloadExternal</c>), genuine by default.</summary>
	private static JsonElement Payload(
		string? requestPackageName = PackageName,
		string? appPackageName = PackageName,
		string? requestHash = "default",
		object? timestamp = null,
		bool noTimestamp = false,
		string appVerdict = "PLAY_RECOGNIZED",
		string[]? deviceVerdicts = null,
		bool defaultDeviceVerdicts = true)
	{
		var requestDetails = new Dictionary<string, object?> { ["requestPackageName"] = requestPackageName };
		var hash = requestHash == "default" ? PlayIntegrity.RequestHash(Route, Encoding.UTF8.GetBytes(Body)) : requestHash;
		if (hash is not null)
		{
			requestDetails["requestHash"] = hash;
		}
		var time = noTimestamp ? null : timestamp ?? Now.ToUnixTimeMilliseconds().ToString();
		if (time is not null)
		{
			requestDetails["timestampMillis"] = time;
		}

		var payload = new Dictionary<string, object?>
		{
			["requestDetails"] = requestDetails,
			["appIntegrity"] = new { appRecognitionVerdict = appVerdict, packageName = appPackageName },
			["accountDetails"] = new { appLicensingVerdict = "LICENSED" },
		};
		var devices = deviceVerdicts ?? (defaultDeviceVerdicts ? ["MEETS_DEVICE_INTEGRITY"] : null);
		payload["deviceIntegrity"] = devices is null ? new { } : new { deviceRecognitionVerdict = devices };
		return JsonSerializer.SerializeToElement(payload);
	}
}
