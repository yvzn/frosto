using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Google.Apis.Auth.OAuth2;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace mobile_api.Services;

/// <summary>
/// Accepts requests to <c>/auth/code</c>, <c>/auth/verify</c> and <c>/me/signup</c> only from the genuine app (spec 4.5),
/// with a Play Integrity <em>standard</em> request: the app sends the token in <see cref="HeaderName"/>, bound to the
/// request by <see cref="RequestHash"/>. Called after rate limiting, so that rejected callers do not use up the daily
/// quota of the Play Integrity API. Turned off by <c>PLAY_INTEGRITY_ENABLED=false</c> (local runs, debug builds, rollback).
/// </summary>
public class PlayIntegrity(IPlayIntegrityDecoder decoder, ILogger<PlayIntegrity> logger)
{
	public const string HeaderName = "X-Play-Integrity-Token";

	internal const int MaxTokenLength = 16 * 1024;
	internal const int MaxBodyLength = 16 * 1024;
	internal static readonly TimeSpan MaxTokenAge = TimeSpan.FromMinutes(5);
	internal static readonly TimeSpan MaxClockSkew = TimeSpan.FromMinutes(1);

	/// <summary>
	/// Returns null when the request may go on, otherwise the response to send. Reads the body and rewinds it,
	/// so the function can still read it.
	/// </summary>
	/// <param name="route">The route of the function, e.g. <c>v1/auth/code</c>: part of the request hash.</param>
	public async Task<IActionResult?> CheckAsync(HttpRequest request, string route, CancellationToken cancellationToken)
	{
		if (!AppSettings.PlayIntegrityEnabled)
		{
			return null;
		}

		var token = request.Headers[HeaderName].ToString().Trim();
		if (token.Length == 0)
		{
			return Reject(Verdict.MissingToken);
		}
		// Not worth a call to Google, which counts against the daily quota
		if (!IsWellFormed(token))
		{
			return Reject(Verdict.MalformedToken);
		}

		var body = await ReadBodyAsync(request, cancellationToken);
		if (body is null)
		{
			return Problem.BadRequest();
		}

		JsonElement? payload;
		try
		{
			payload = await decoder.DecodeAsync(token, cancellationToken);
		}
		catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
		{
			// Missing key, hourly cap reached, Google unreachable or refusing our credentials: fail closed, the app can
			// try again later
			logger.LogError(ex, "Play Integrity token not decoded");
			return Problem.Result(StatusCodes.Status503ServiceUnavailable, "Service unavailable");
		}

		var verdict = payload is null
			? Verdict.InvalidToken
			: Evaluate(payload.Value, AppSettings.PlayIntegrityPackageName, RequestHash(route, body), DateTimeOffset.UtcNow);
		return verdict == Verdict.Accepted ? null : Reject(verdict);
	}

	private IActionResult Reject(Verdict verdict)
	{
		logger.LogWarning("Play Integrity check failed: {Verdict}", verdict);
		// Same answer whatever failed: callers learn nothing about the checks
		return Problem.Result(StatusCodes.Status403Forbidden, "Forbidden");
	}

	/// <summary>
	/// The <c>requestHash</c> the app gives to the standard request: lowercase hex SHA-256 of the UTF-8 route,
	/// a line feed, then the exact body bytes. A token is good for one route and one body only.
	/// </summary>
	public static string RequestHash(string route, ReadOnlySpan<byte> body)
	{
		using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
		sha.AppendData(Encoding.UTF8.GetBytes(route + "\n"));
		sha.AppendData(body);
		return Convert.ToHexStringLower(sha.GetHashAndReset());
	}

	/// <summary>Tokens are base64 or base64url text, possibly in dot-separated parts.</summary>
	internal static bool IsWellFormed(string token)
		=> token.Length <= MaxTokenLength
			&& token.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.' or '=' or '+' or '/');

	/// <summary>Checks the decoded verdict (<c>tokenPayloadExternal</c>).</summary>
	internal static Verdict Evaluate(JsonElement payload, string packageName, string requestHash, DateTimeOffset now)
	{
		var requestDetails = Property(payload, "requestDetails");
		if (ReadString(requestDetails, "requestPackageName") != packageName)
		{
			return Verdict.WrongPackage;
		}

		if (ReadString(requestDetails, "requestHash") is not { } hash
			|| !CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(hash), Encoding.ASCII.GetBytes(requestHash)))
		{
			return Verdict.WrongRequestHash;
		}

		if (ReadInt64(requestDetails, "timestampMillis") is not { } timestampMillis
			|| DateTimeOffset.FromUnixTimeMilliseconds(timestampMillis) is var issuedAt && (issuedAt < now - MaxTokenAge || issuedAt > now + MaxClockSkew))
		{
			return Verdict.Expired;
		}

		var appIntegrity = Property(payload, "appIntegrity");
		if (ReadString(appIntegrity, "appRecognitionVerdict") != "PLAY_RECOGNIZED"
			|| ReadString(appIntegrity, "packageName") != packageName)
		{
			return Verdict.UnrecognizedApp;
		}

		// MEETS_STRONG_INTEGRITY always comes with MEETS_DEVICE_INTEGRITY
		var deviceVerdicts = Property(Property(payload, "deviceIntegrity"), "deviceRecognitionVerdict");
		if (deviceVerdicts is not { ValueKind: JsonValueKind.Array } labels
			|| !labels.EnumerateArray().Any(label => label.ValueKind == JsonValueKind.String && label.GetString() == "MEETS_DEVICE_INTEGRITY"))
		{
			return Verdict.UntrustedDevice;
		}

		return Verdict.Accepted;
	}

	/// <summary>The body, or null when it is too large for any of the checked endpoints.</summary>
	private static async Task<byte[]?> ReadBodyAsync(HttpRequest request, CancellationToken cancellationToken)
	{
		if (request.ContentLength > MaxBodyLength)
		{
			return null;
		}

		request.EnableBuffering(MaxBodyLength);
		using var buffer = new MemoryStream();
		var chunk = new byte[4096];
		int read;
		while ((read = await request.Body.ReadAsync(chunk, cancellationToken)) > 0)
		{
			if (buffer.Length + read > MaxBodyLength)
			{
				return null;
			}
			buffer.Write(chunk, 0, read);
		}
		request.Body.Position = 0;
		return buffer.ToArray();
	}

	private static JsonElement? Property(JsonElement? element, string name)
		=> element is { ValueKind: JsonValueKind.Object } obj && obj.TryGetProperty(name, out var value) ? value : null;

	private static string? ReadString(JsonElement? element, string name)
		=> Property(element, name) is { ValueKind: JsonValueKind.String } value ? value.GetString() : null;

	/// <summary>int64 fields are JSON strings in Google APIs; numbers are accepted too.</summary>
	private static long? ReadInt64(JsonElement? element, string name)
		=> Property(element, name) switch
		{
			{ ValueKind: JsonValueKind.String } value when long.TryParse(value.GetString(), out var parsed) => parsed,
			{ ValueKind: JsonValueKind.Number } value when value.TryGetInt64(out var parsed) => parsed,
			_ => null,
		};

	internal enum Verdict
	{
		Accepted,
		MissingToken,
		MalformedToken,
		InvalidToken,
		WrongPackage,
		WrongRequestHash,
		Expired,
		UnrecognizedApp,
		UntrustedDevice,
	}
}

public interface IPlayIntegrityDecoder
{
	/// <summary>The verdict (<c>tokenPayloadExternal</c>), or null when Google says the token is invalid.</summary>
	Task<JsonElement?> DecodeAsync(string token, CancellationToken cancellationToken);
}

/// <summary>
/// Decodes tokens with Google (<c>decodeIntegrityToken</c>), with the service account of <see cref="PlayIntegrityKey"/>.
/// The key is read on first use: a missing key only breaks the checked endpoints, and only when the check is on.
/// Calls are capped per hour (<c>PLAY_INTEGRITY_DECODES_PER_HOUR</c>), below the daily quota of the Play Integrity API:
/// a flood of junk tokens from many IPs then blocks the checked endpoints for an hour, not for the rest of the day.
/// </summary>
internal sealed class GooglePlayIntegrityDecoder(IHttpClientFactory httpClientFactory, RateLimiter rateLimiter) : IPlayIntegrityDecoder
{
	public const string DefaultApiUrl = "https://playintegrity.googleapis.com";
	private const string Scope = "https://www.googleapis.com/auth/playintegrity";
	internal const string DecodeKey = "playintegrity:decode";

	// PublicationOnly: a failure (key missing, or not resolved yet at cold start) is not cached, the next call tries again
	private readonly Lazy<ITokenAccess> credential = new(() =>
		CredentialFactory.FromJson<ServiceAccountCredential>(PlayIntegrityKey.FromEnvironment())
			.ToGoogleCredential()
			.CreateScoped(Scope), LazyThreadSafetyMode.PublicationOnly);

	public async Task<JsonElement?> DecodeAsync(string token, CancellationToken cancellationToken)
	{
		if (await rateLimiter.HitAsync(DecodeKey, AppSettings.PlayIntegrityDecodesPerHour, cancellationToken) is not null)
		{
			throw new InvalidOperationException("Hourly cap of Play Integrity decode calls reached");
		}

		var baseUrl = string.IsNullOrWhiteSpace(AppSettings.PlayIntegrityApiUrl) ? DefaultApiUrl : AppSettings.PlayIntegrityApiUrl.TrimEnd('/');
		var packageName = Uri.EscapeDataString(AppSettings.PlayIntegrityPackageName);
		using var request = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl}/v1/{packageName}:decodeIntegrityToken")
		{
			Content = JsonContent.Create(new { integrityToken = token }),
		};
		// Cached by the credential, renewed before it expires
		var accessToken = await credential.Value.GetAccessTokenForRequestAsync(cancellationToken: cancellationToken);
		request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

		using var response = await httpClientFactory.CreateClient("default").SendAsync(request, cancellationToken);
		if (response.StatusCode == HttpStatusCode.BadRequest)
		{
			// Malformed, tampered or foreign token
			return null;
		}
		if (!response.IsSuccessStatusCode)
		{
			// The body may hold details about the project: only the status goes into the logs
			throw new HttpRequestException($"decodeIntegrityToken answered HTTP {(int)response.StatusCode}", null, response.StatusCode);
		}

		using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
		return document.RootElement.TryGetProperty("tokenPayloadExternal", out var payload) && payload.ValueKind == JsonValueKind.Object
			? payload.Clone()
			: throw new InvalidOperationException("decodeIntegrityToken answered without tokenPayloadExternal");
	}
}
