namespace admin.Services;

public class SignUpDiscardService(LocationService locationService, UserService userService, SignUpService signUpService)
{
	/// <summary>
	/// Deletes a sign-up. When <paramref name="cleanUpLocationAndUsers"/> is set, the location's users are cleared
	/// and the matching user records are disabled first, so a failed clean-up leaves the sign-up in place to retry.
	/// </summary>
	public async Task<DiscardResult> DiscardAsync(string id, bool cleanUpLocationAndUsers, CancellationToken cancellationToken)
	{
		var cleanUpActions = cleanUpLocationAndUsers
			? await CleanUpLocationAndUsersAsync(id, cancellationToken)
			: [];

		var deleted = await signUpService.DeleteSignUpAsync(id, cancellationToken);
		return new DiscardResult(deleted, cleanUpActions);
	}

	internal static IReadOnlyList<string> GetCleanUpEmails(string? users)
		=> [.. LocationService.ParseUsers(users)
			.Select(EmailAddress.Normalize)
			.Where(email => email.Length > 0)
			.Distinct(StringComparer.OrdinalIgnoreCase)];

	private async Task<IReadOnlyList<string>> CleanUpLocationAndUsersAsync(string id, CancellationToken cancellationToken)
	{
		var actions = new List<string>();
		var location = await locationService.GetLocationAsync(id, cancellationToken);
		if (location is null)
		{
			return actions;
		}

		foreach (var email in GetCleanUpEmails(location.users))
		{
			if (await locationService.ClearLocationUsersAsync(location, email, cancellationToken))
			{
				actions.Add($"Anonymized user from location {location.city} ({location.RowKey})");
			}

			foreach (var user in await userService.FindUsersByEmailAsync(email, cancellationToken))
			{
				if (await userService.DisableUserAsync(user, cancellationToken))
				{
					actions.Add($"Anonymized user record {user.Id}");
				}
			}
		}

		return actions;
	}

	public readonly record struct DiscardResult(bool Deleted, IReadOnlyList<string> CleanUpActions);
}
