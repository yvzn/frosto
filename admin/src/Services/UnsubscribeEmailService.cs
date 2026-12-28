using admin.Models;

namespace admin.Services;

public class UnsubscribeEmailService(LocationService locationService, UserService userService, AppDataService appDataService)
{
	private readonly LocationService _locationService = locationService;
	private readonly UserService _userService = userService;
	private readonly AppDataService _appDataService = appDataService;

	public Task<UnsubscribeResult> UnsubscribeAsync(string email, Location? validLocation, Location? location, User? user, CancellationToken cancellationToken)
		=> UnsubscribeAsync(email,
			validLocation is null ? [] : [validLocation],
			location is null ? [] : [location],
			user is null ? [] : [user],
			cancellationToken);

	public async Task<UnsubscribeResult> UnsubscribeAsync(string email, IReadOnlyList<Location> validLocations, IReadOnlyList<Location> locations, IReadOnlyList<User> users, CancellationToken cancellationToken)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(email);

		var normalizedEmail = email.Trim();
		var changes = new List<UnsubscribeChange>();

		foreach (var validLocation in validLocations)
		{
			var removed = await _locationService.RemoveUserFromValidLocationAsync(validLocation, normalizedEmail, cancellationToken);
			if (removed)
			{
				changes.Add(new UnsubscribeChange(
					EntityType: "Valid location",
					Action: "Removed from valid location",
					Id: validLocation.Id,
					City: validLocation.city,
					Country: validLocation.country,
					Email: normalizedEmail));
			}
		}

		foreach (var location in locations)
		{
			var cleared = await _locationService.ClearLocationUsersAsync(location, normalizedEmail, cancellationToken);
			if (cleared)
			{
				changes.Add(new UnsubscribeChange(
					EntityType: "Location",
					Action: "Anonymized user from location",
					Id: location.Id,
					City: location.city,
					Country: location.country,
					Email: normalizedEmail));
			}
		}

		foreach (var user in users)
		{
			var disabled = await _userService.DisableUserAsync(user, cancellationToken);
			if (disabled)
			{
				changes.Add(new UnsubscribeChange(
					EntityType: "User",
					Action: "Anonymized user record",
					Id: user.Id,
					City: null,
					Country: null,
					Email: user.email));
			}
		}

		var (appDataChange, appDataDeleted) = await DeleteAppDataAsync(normalizedEmail, cancellationToken);
		if (changes.Count == 0 && !appDataDeleted)
		{
			return UnsubscribeResult.Failed($"No matching records were updated for {email}.");
		}

		if (appDataChange is not null)
		{
			changes.Add(appDataChange);
		}

		return UnsubscribeResult.Succeeded(changes, $"{email} unsubscribed successfully.");
	}

	/// <summary>
	/// Mobile app data goes once the email has no subscription left (spec 5.2), whatever the origin of the request.
	/// An unsubscribe link targets one location: a user with other locations keeps the app.
	/// </summary>
	private async Task<(UnsubscribeChange? Change, bool Deleted)> DeleteAppDataAsync(string email, CancellationToken cancellationToken)
	{
		var remainingValidLocations = (await _locationService.FindValidLocationsByUserAsync(email, cancellationToken)).Count;
		var remainingLocations = (await _locationService.FindLocationsByUserAsync(email, cancellationToken)).Count;
		if (!KeepsAppData(remainingValidLocations, remainingLocations))
		{
			var deletion = await _appDataService.DeleteAsync(email, cancellationToken);
			return deletion.Any ? (AppDataChange("Deleted mobile app data: " + deletion.Describe(), email), true) : (null, false);
		}

		return (AppDataChange($"Kept mobile app data, if any: still in {remainingValidLocations} valid location(s) and {remainingLocations} location(s)", email), false);
	}

	internal static bool KeepsAppData(int remainingValidLocations, int remainingLocations)
		=> remainingValidLocations > 0 || remainingLocations > 0;

	private static UnsubscribeChange AppDataChange(string action, string email)
		=> new(EntityType: "Mobile app", Action: action, Id: null, City: null, Country: null, Email: email);
}

public readonly record struct UnsubscribeResult(bool Success, string Message, IReadOnlyList<UnsubscribeChange> Changes)
{
	public static UnsubscribeResult Succeeded(IReadOnlyList<UnsubscribeChange> changes, string message) => new(true, message, changes);

	public static UnsubscribeResult Failed(string message) => new(false, message, Array.Empty<UnsubscribeChange>());
}

public record UnsubscribeChange(
	string EntityType,
	string Action,
	string? Id,
	string? City,
	string? Country,
	string? Email);
