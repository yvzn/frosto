using System.Net.Mail;
using System.Text.Json;
using Azure;
using Azure.Data.Tables;
using mobile_api.Models;
using mobile_api.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Azure;
using Microsoft.Extensions.Logging;

namespace mobile_api;

public class Auth
{
	private const int MaxEmailLength = 254;
	private const string CodeRoute = ApiRoutes.V1 + "auth/code";
	private const string VerifyRoute = ApiRoutes.V1 + "auth/verify";

	private readonly TableClient authCodeEntities;
	private readonly TableClient deviceEntities;
	private readonly TableClient appUserEntities;
	private readonly RateLimiter rateLimiter;
	private readonly CodeMailer codeMailer;
	private readonly PlayIntegrity playIntegrity;
	private readonly ILogger<Auth> logger;

	public Auth(
		IAzureClientFactory<TableClient> azureClientFactory,
		RateLimiter rateLimiter,
		CodeMailer codeMailer,
		PlayIntegrity playIntegrity,
		ILogger<Auth> logger)
	{
		authCodeEntities = azureClientFactory.CreateClient($"{TableNames.AuthCode}TableClient");
		deviceEntities = azureClientFactory.CreateClient($"{TableNames.Device}TableClient");
		appUserEntities = azureClientFactory.CreateClient($"{TableNames.AppUser}TableClient");
		this.rateLimiter = rateLimiter;
		this.codeMailer = codeMailer;
		this.playIntegrity = playIntegrity;
		this.logger = logger;
	}

	/// <summary>Sends a 6-digit code by email. Always 202, so it cannot tell whether an email is subscribed.</summary>
	[Function("AuthCode")]
	public async Task<IActionResult> CodeAsync(
		[HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = CodeRoute)]
		HttpRequest request,
		CancellationToken cancellationToken)
	{
		if (await HitIpLimitAsync(request, cancellationToken) is { } ipLimited)
		{
			return ipLimited;
		}

		if (await playIntegrity.CheckAsync(request, CodeRoute, cancellationToken) is { } rejected)
		{
			return rejected;
		}

		var body = await ReadBodyAsync<AuthCodeRequest>(request, cancellationToken);
		if (body is null || body.userConsent is not true || !TryNormalizeEmail(body.email, out var email))
		{
			return Problem.BadRequest();
		}

		var retryAfter = await rateLimiter.HitAsync(RateLimiter.EmailKey(email), AppSettings.CodesPerEmailPerHour, cancellationToken);
		if (retryAfter.HasValue)
		{
			return Problem.TooManyRequests(request.HttpContext.Response, retryAfter.Value);
		}

		var lang = Lang.Normalize(body.lang);
		var partitionKey = AuthCodeEntity.PartitionKeyFor(email);

		// A new code replaces the previous ones: only the last code received is valid
		await foreach (var previous in authCodeEntities.QueryAsync<AuthCodeEntity>(
			filter: e => e.PartitionKey == partitionKey, select: ["PartitionKey", "RowKey"], cancellationToken: cancellationToken))
		{
			await authCodeEntities.DeleteEntityAsync(previous.PartitionKey, previous.RowKey, ETag.All, cancellationToken);
		}

		var code = Secrets.NewCode();
		var codeId = Guid.NewGuid().ToString();
		await authCodeEntities.AddEntityAsync(new AuthCodeEntity
		{
			PartitionKey = partitionKey,
			RowKey = codeId,
			codeHash = Secrets.HashCode(codeId, code),
			expiresAt = DateTimeOffset.UtcNow.Add(AppSettings.CodeLifetime),
			attempts = 0,
			lang = lang,
		}, cancellationToken);

		if (!await codeMailer.SendCodeAsync(email, code, lang, cancellationToken))
		{
			logger.LogWarning("Code email not sent for {EmailHash}", partitionKey);
		}

		return new AcceptedResult();
	}

	/// <summary>Checks the code and returns a new device token for (email, installId).</summary>
	[Function("AuthVerify")]
	public async Task<IActionResult> VerifyAsync(
		[HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = VerifyRoute)]
		HttpRequest request,
		CancellationToken cancellationToken)
	{
		if (await HitIpLimitAsync(request, cancellationToken) is { } ipLimited)
		{
			return ipLimited;
		}

		if (await playIntegrity.CheckAsync(request, VerifyRoute, cancellationToken) is { } rejected)
		{
			return rejected;
		}

		var body = await ReadBodyAsync<AuthVerifyRequest>(request, cancellationToken);
		if (body is null
			|| !TryNormalizeEmail(body.email, out var email)
			|| !IsWellFormedCode(body.code)
			|| !Guid.TryParse(body.installId, out var installGuid))
		{
			return Problem.BadRequest();
		}

		return await VerifyCodeAsync(email, body.code!, installGuid.ToString(), cancellationToken);
	}

	/// <summary><see cref="VerifyAsync"/> once the request is read: email normalized, code well formed, installId a GUID.</summary>
	internal async Task<IActionResult> VerifyCodeAsync(string email, string code, string installId, CancellationToken cancellationToken)
	{
		var partitionKey = AuthCodeEntity.PartitionKeyFor(email);
		var invalidCode = Problem.BadRequest("Invalid or expired code");

		var codes = new List<AuthCodeEntity>();
		await foreach (var entity in authCodeEntities.QueryAsync<AuthCodeEntity>(e => e.PartitionKey == partitionKey, cancellationToken: cancellationToken))
		{
			codes.Add(entity);
		}

		var authCode = codes.MaxBy(c => c.expiresAt);
		if (authCode is null)
		{
			return invalidCode;
		}

		if (authCode.expiresAt is null || authCode.expiresAt < DateTimeOffset.UtcNow || authCode.attempts >= AppSettings.MaxCodeAttempts)
		{
			await DeleteCodeAsync(authCode, ETag.All, cancellationToken);
			return invalidCode;
		}

		if (!Secrets.HashEquals(authCode.codeHash, Secrets.HashCode(authCode.RowKey, code)))
		{
			authCode.attempts++;
			try
			{
				if (authCode.attempts >= AppSettings.MaxCodeAttempts)
				{
					await DeleteCodeAsync(authCode, authCode.ETag, cancellationToken);
				}
				else
				{
					await authCodeEntities.UpdateEntityAsync(authCode, authCode.ETag, TableUpdateMode.Replace, cancellationToken);
				}
			}
			catch (RequestFailedException ex) when (ex.Status is 404 or 412)
			{
				// Concurrent attempt: the code changed meanwhile, the caller has to try again
			}
			return invalidCode;
		}

		// Single use: whoever deletes the code first wins
		try
		{
			await authCodeEntities.DeleteEntityAsync(authCode.PartitionKey, authCode.RowKey, authCode.ETag, cancellationToken);
		}
		catch (RequestFailedException ex) when (ex.Status is 404 or 412)
		{
			return invalidCode;
		}

		// Checked only once the code is verified: before that, every email gets the same answers
		if (await IsDeletionPendingAsync(email, cancellationToken))
		{
			return Problem.DeletionPending();
		}

		var deviceToken = Secrets.NewDeviceToken();
		var now = DateTimeOffset.UtcNow;

		await deviceEntities.UpsertEntityAsync(new DeviceEntity
		{
			PartitionKey = email,
			RowKey = installId,
			tokenHash = Secrets.Hash(deviceToken),
			lang = authCode.lang,
			createdAt = now,
			lastSeen = now,
		}, TableUpdateMode.Replace, cancellationToken);

		// DELETE /me from another phone may have set the marker since the check: it writes the marker before
		// deleting the devices, so either it deletes this device, or this second check sees the marker
		if (await IsDeletionPendingAsync(email, cancellationToken))
		{
			await deviceEntities.DeleteEntityAsync(email, installId, ETag.All, cancellationToken);
			return Problem.DeletionPending();
		}

		await RemoveInstallFromOtherEmailsAsync(email, installId, cancellationToken);
		await EnsureAppUserAsync(email, now, cancellationToken);

		return new OkObjectResult(new AuthVerifyResponse(deviceToken));
	}

	/// <summary>The user deleted their account in the app and the admin has not processed the request yet (spec 3.6).</summary>
	private async Task<bool> IsDeletionPendingAsync(string email, CancellationToken cancellationToken)
	{
		var appUser = await appUserEntities.GetEntityIfExistsAsync<AppUserEntity>(
			email, AppUserEntity.RowKeyValue, select: [nameof(AppUserEntity.deletionRequestedAt)], cancellationToken: cancellationToken);
		return appUser.HasValue && appUser.Value!.deletionRequestedAt is not null;
	}

	/// <summary>The same phone verified with another email before: it must stop receiving that email's push.</summary>
	private async Task RemoveInstallFromOtherEmailsAsync(string email, string installId, CancellationToken cancellationToken)
	{
		await foreach (var other in deviceEntities.QueryAsync<DeviceEntity>(
			filter: d => d.RowKey == installId && d.PartitionKey != email, select: ["PartitionKey", "RowKey"], cancellationToken: cancellationToken))
		{
			await deviceEntities.DeleteEntityAsync(other.PartitionKey, other.RowKey, ETag.All, cancellationToken);
		}
	}

	/// <summary>New app users default to email + push; <c>POST /me/signup</c> switches users without a valid location to push only.</summary>
	private async Task EnsureAppUserAsync(string email, DateTimeOffset now, CancellationToken cancellationToken)
	{
		try
		{
			await appUserEntities.AddEntityAsync(new AppUserEntity
			{
				PartitionKey = email,
				RowKey = AppUserEntity.RowKeyValue,
				channels = AppUserEntity.ChannelsBoth,
				createdAt = now,
			}, cancellationToken);
		}
		catch (RequestFailedException ex) when (ex.Status == 409)
		{
			// already exists
		}
	}

	private async Task DeleteCodeAsync(AuthCodeEntity authCode, ETag eTag, CancellationToken cancellationToken)
	{
		try
		{
			await authCodeEntities.DeleteEntityAsync(authCode.PartitionKey, authCode.RowKey, eTag, cancellationToken);
		}
		catch (RequestFailedException ex) when (ex.Status is 404 or 412)
		{
			// already deleted or changed by a concurrent request
		}
	}

	private async Task<IActionResult?> HitIpLimitAsync(HttpRequest request, CancellationToken cancellationToken)
	{
		var ip = ClientIp.From(request);
		if (ip is null)
		{
			return null;
		}

		var retryAfter = await rateLimiter.HitAsync(RateLimiter.IpKey(ip), AppSettings.AuthRequestsPerIpPerHour, cancellationToken);
		return retryAfter.HasValue ? Problem.TooManyRequests(request.HttpContext.Response, retryAfter.Value) : null;
	}

	internal static async Task<T?> ReadBodyAsync<T>(HttpRequest request, CancellationToken cancellationToken) where T : class
	{
		try
		{
			return await request.ReadFromJsonAsync<T>(cancellationToken);
		}
		catch (Exception ex) when (ex is JsonException or InvalidOperationException)
		{
			// malformed JSON or wrong content type
			return null;
		}
	}

	internal static bool TryNormalizeEmail(string? value, out string email)
	{
		email = string.Empty;
		if (string.IsNullOrWhiteSpace(value))
		{
			return false;
		}

		var normalized = EmailAddress.Normalize(value);
		if (normalized.Length > MaxEmailLength
			|| normalized.Any(char.IsWhiteSpace)
			|| !MailAddress.TryCreate(normalized, out var parsed)
			|| parsed.Address != normalized
			|| !parsed.Host.Contains('.'))
		{
			return false;
		}

		email = normalized;
		return true;
	}

	internal static bool IsWellFormedCode(string? code) => code is { Length: 6 } && code.All(char.IsAsciiDigit);
}
