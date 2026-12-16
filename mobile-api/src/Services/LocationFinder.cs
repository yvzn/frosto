using System.Collections.Concurrent;
using Azure.Data.Tables;
using Microsoft.Extensions.Azure;

namespace mobile_api.Services;

/// <summary>Finds the locations and pending signups of a person by email (normalized).</summary>
public class LocationFinder(IAzureClientFactory<TableClient> azureClientFactory)
{
	private const int MaxParallelUserReads = 8;

	private readonly TableClient validLocationEntities = azureClientFactory.CreateClient($"{TableNames.ValidLocation}TableClient");
	private readonly TableClient signUpEntities = azureClientFactory.CreateClient($"{TableNames.SignUp}TableClient");
	private readonly TableClient userEntities = azureClientFactory.CreateClient($"{TableNames.User}TableClient");

	/// <summary>Valid locations that send alerts to this email. Disabled locations are left out, like in batch.</summary>
	/// <remarks>users is a comma-separated string: this scans the table. Add an index table by email if it becomes too slow.</remarks>
	public async Task<List<LocationEntity>> GetLocationsAsync(string email, CancellationToken cancellationToken)
	{
		var locations = new List<LocationEntity>();
		await foreach (var location in validLocationEntities.QueryAsync<LocationEntity>(_ => true, cancellationToken: cancellationToken))
		{
			if (IsVisibleTo(location, email))
			{
				locations.Add(location);
			}
		}
		return locations;
	}

	/// <summary>The location with this RowKey, or null when it does not exist or does not belong to this email.</summary>
	public async Task<LocationEntity?> FindLocationAsync(string email, string id, CancellationToken cancellationToken)
	{
		await foreach (var location in validLocationEntities.QueryAsync<LocationEntity>(l => l.RowKey == id, cancellationToken: cancellationToken))
		{
			if (IsVisibleTo(location, email))
			{
				return location;
			}
		}
		return null;
	}

	/// <summary>Signups waiting for validation: admin deletes the signup row once processed.</summary>
	public async Task<List<SignUpEntity>> GetPendingSignUpsAsync(string email, CancellationToken cancellationToken)
	{
		var signUps = new List<SignUpEntity>();
		await foreach (var signUp in signUpEntities.QueryAsync<SignUpEntity>(_ => true, cancellationToken: cancellationToken))
		{
			signUps.Add(signUp);
		}

		var pending = new ConcurrentBag<SignUpEntity>();
		await Parallel.ForEachAsync(
			signUps,
			new ParallelOptions { MaxDegreeOfParallelism = MaxParallelUserReads, CancellationToken = cancellationToken },
			async (signUp, token) =>
			{
				if (await IsSignUpOfAsync(signUp, email, token))
				{
					pending.Add(signUp);
				}
			});

		return [.. pending.OrderBy(signUp => signUp.Timestamp)];
	}

	/// <summary>The email of a signup is in the user row: PartitionKey = RowKey of the signup.</summary>
	private async Task<bool> IsSignUpOfAsync(SignUpEntity signUp, string email, CancellationToken cancellationToken)
	{
		await foreach (var user in userEntities.QueryAsync<UserEntity>(u => u.PartitionKey == signUp.RowKey, cancellationToken: cancellationToken))
		{
			if (user.email is not null && EmailAddress.Normalize(user.email) == email)
			{
				return true;
			}
		}
		return false;
	}

	private static bool IsVisibleTo(LocationEntity location, string email)
		=> location.disabled is not true && HasUser(location.users, email);

	internal static bool HasUser(string? users, string email)
		=> users is not null && users.Split(',').Any(user => EmailAddress.Normalize(user) == email);
}
