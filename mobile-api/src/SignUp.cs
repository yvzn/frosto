using Azure.Data.Tables;
using mobile_api.Models;
using mobile_api.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Azure;

namespace mobile_api;

/// <summary>Function names start with "Me": they go through <see cref="DeviceAuthentication"/>.</summary>
public class SignUp(
	IAzureClientFactory<TableClient> azureClientFactory,
	LocationFinder locationFinder,
	RateLimiter rateLimiter,
	PlayIntegrity playIntegrity)
{
	private const int MaxNameLength = 100;
	private const int MaxZipCodeLength = 20;
	private const string PostRoute = ApiRoutes.V1 + "me/signup";

	private readonly TableClient locationEntities = azureClientFactory.CreateClient($"{TableNames.Location}TableClient");
	private readonly TableClient userEntities = azureClientFactory.CreateClient($"{TableNames.User}TableClient");
	private readonly TableClient signUpEntities = azureClientFactory.CreateClient($"{TableNames.SignUp}TableClient");
	private readonly TableClient appUserEntities = azureClientFactory.CreateClient($"{TableNames.AppUser}TableClient");

	/// <summary>Signup request with the verified email of the caller, validated in admin like a website signup.</summary>
	[Function("MePostSignUp")]
	public async Task<IActionResult> PostAsync(
		[HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = PostRoute)]
		HttpRequest request,
		FunctionContext context,
		CancellationToken cancellationToken)
	{
		var email = context.GetDevice().PartitionKey;

		var retryAfter = await rateLimiter.HitAsync(RateLimiter.SignUpKey(email), AppSettings.SignUpsPerEmailPerHour, cancellationToken);
		if (retryAfter.HasValue)
		{
			return Problem.TooManyRequests(request.HttpContext.Response, retryAfter.Value);
		}

		if (await playIntegrity.CheckAsync(request, PostRoute, cancellationToken) is { } rejected)
		{
			return rejected;
		}

		var body = await Auth.ReadBodyAsync<SignUpRequest>(request, cancellationToken);
		return await CreateAsync(email, body, cancellationToken);
	}

	internal async Task<IActionResult> CreateAsync(string email, SignUpRequest? body, CancellationToken cancellationToken)
	{
		if (!IsValid(body))
		{
			return Problem.BadRequest();
		}

		var city = body!.city!.Trim();
		var country = body.country!.Trim();
		var zipCode = string.IsNullOrWhiteSpace(body.zipCode) ? null : body.zipCode.Trim();
		var lang = Lang.Normalize(body.lang);
		var temperatureUnit = "F".Equals(body.temperatureUnit?.Trim(), StringComparison.OrdinalIgnoreCase) ? "F" : null;

		// Same rows as the website signup (api SignUp): admin processes both the same way
		var signUpId = Guid.NewGuid().ToString();
		await Task.WhenAll(
			locationEntities.AddEntityAsync(new LocationEntity
			{
				PartitionKey = country,
				RowKey = signUpId,
				city = city,
				zipCode = zipCode,
				country = country,
				users = email,
				lang = lang,
				temperatureUnit = temperatureUnit,
			}, cancellationToken),
			userEntities.AddEntityAsync(new UserEntity
			{
				PartitionKey = signUpId,
				RowKey = Guid.NewGuid().ToString(),
				email = email,
				// Given in the app before the code was sent (POST /auth/code)
				userConsent = "true",
				lang = lang,
			}, cancellationToken),
			signUpEntities.AddEntityAsync(new SignUpEntity
			{
				PartitionKey = country,
				RowKey = signUpId,
				city = city,
				country = country,
				lang = lang,
				temperatureUnit = temperatureUnit,
			}, cancellationToken));

		// New users get push only; existing subscribers keep their emails (spec 3.2, 3.3)
		if ((await locationFinder.GetLocationsAsync(email, cancellationToken)).Count == 0)
		{
			await appUserEntities.UpsertEntityAsync(new AppUserEntity
			{
				PartitionKey = email,
				RowKey = AppUserEntity.RowKeyValue,
				channels = AppUserEntity.ChannelsPush,
			}, TableUpdateMode.Merge, cancellationToken);
		}

		return new ObjectResult(new SignUpResponse(signUpId)) { StatusCode = StatusCodes.Status201Created };
	}

	internal static bool IsValid(SignUpRequest? body)
		=> body is not null
			&& IsText(body.city, MaxNameLength)
			&& IsText(body.country, MaxNameLength)
			&& (string.IsNullOrWhiteSpace(body.zipCode) || body.zipCode.Trim().Length <= MaxZipCodeLength);

	private static bool IsText(string? value, int maxLength)
		=> !string.IsNullOrWhiteSpace(value) && value.Trim().Length <= maxLength;
}
