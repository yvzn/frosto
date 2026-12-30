using System.Collections.Specialized;
using System.Net.Mail;
using System.Web;
using Azure;
using Azure.Data.Tables;
using Frosto.EmailAddresses;
using Frosto.Entities;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Azure;
using support.Model;

namespace support;

/// <summary>Records the volunteers for the closed test of the Android app (page android-test.html of the websites).</summary>
public class AndroidTester
{
	private readonly TableClient androidTesterEntities;

	public AndroidTester(IAzureClientFactory<TableClient> azureClientFactory)
	{
		androidTesterEntities = azureClientFactory.CreateClient("androidtesterTableClient");
#if DEBUG
		_ = androidTesterEntities.CreateIfNotExistsAsync();
#endif
	}

	[Function("AndroidTester")]
	public async Task<IActionResult> PostAsync(
		[HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "android-tester")]
		HttpRequest request)
	{
		var body = await new StreamReader(request.Body).ReadToEndAsync();
		var parameters = HttpUtility.ParseQueryString(body);

		if (!IsValid(parameters))
		{
			return new BadRequestResult();
		}

		var email = EmailAddress.Normalize(parameters["email"]!);
		var entity = new AndroidTesterEntity
		{
			PartitionKey = nameof(AndroidTesterEntity),
			RowKey = AndroidTesterEntity.RowKeyFor(email),
			email = email,
			consent = true,
			lang = parameters["lang"],
			duration = ParseDuration(parameters["duration"]),
			submittedAt = DateTimeOffset.UtcNow,
		};

		try
		{
			await androidTesterEntities.AddEntityAsync(entity);
		}
		catch (RequestFailedException ex) when (ex.Status == StatusCodes.Status409Conflict)
		{
			// Already on the list: same answer, and the first submission is kept.
		}

		var siteUrl = entity.lang == "en" ? AppSettings.SiteEnUrl : AppSettings.SiteFrUrl;
		request.HttpContext.Response.Headers.Append("Location", siteUrl + "android-test-complete.html");
		return new StatusCodeResult(StatusCodes.Status303SeeOther);
	}

	private static bool IsValid(NameValueCollection parameters)
	{
		if (parameters["lang"] is not ("fr" or "en")
			|| !string.Equals(parameters["consent"], "true", StringComparison.OrdinalIgnoreCase)
			|| !IsValidEmail(parameters["email"])
			|| !string.IsNullOrWhiteSpace(parameters["comment"]))
		{
			return false;
		}

		var duration = ParseDuration(parameters["duration"]);
		return !duration.HasValue || duration.Value >= 500;
	}

	// Any domain: a Google account does not need a Gmail address.
	private static bool IsValidEmail(string? value)
	{
		var email = value?.Trim();
		return email is { Length: > 0 and <= 254 }
			&& MailAddress.TryCreate(email, out var address)
			&& address.Address == email;
	}

	private static int? ParseDuration(string? value)
		=> int.TryParse(value, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var duration)
			? duration
			: null;
}
