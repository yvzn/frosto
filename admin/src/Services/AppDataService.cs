using Azure;
using Azure.Data.Tables;
using Frosto.Entities;
using Microsoft.Extensions.Azure;

namespace admin.Services;

/// <summary>
/// Deletes the mobile app data of an email (tables written by mobile-api and batch): devices, app user row
/// (with its deletion marker, if any) and pending sign-in codes. Used when an unsubscribe request is processed (spec 5.2).
/// </summary>
public class AppDataService
{
	private readonly Func<string, CancellationToken, Task<int>> deleteDevices;
	private readonly Func<string, CancellationToken, Task<bool>> deleteAppUser;
	private readonly Func<string, CancellationToken, Task<int>> deleteCodes;

	public AppDataService(IAzureClientFactory<TableClient> azureClientFactory)
	{
		var deviceTableClient = azureClientFactory.CreateClient($"{TableNames.Device}TableClient");
		var appUserTableClient = azureClientFactory.CreateClient($"{TableNames.AppUser}TableClient");
		var authCodeTableClient = azureClientFactory.CreateClient($"{TableNames.AuthCode}TableClient");

		deleteDevices = (email, cancellationToken) => DeletePartitionAsync(deviceTableClient, email, cancellationToken);
		deleteAppUser = (email, cancellationToken) => DeleteEntityAsync(appUserTableClient, email, AppUserEntity.RowKeyValue, cancellationToken);
		deleteCodes = (email, cancellationToken) => DeletePartitionAsync(authCodeTableClient, AuthCodeEntity.PartitionKeyFor(email), cancellationToken);
	}

	internal AppDataService(
		Func<string, CancellationToken, Task<int>> deleteDevices,
		Func<string, CancellationToken, Task<bool>> deleteAppUser,
		Func<string, CancellationToken, Task<int>> deleteCodes)
	{
		this.deleteDevices = deleteDevices;
		this.deleteAppUser = deleteAppUser;
		this.deleteCodes = deleteCodes;
	}

	/// <summary>What was deleted. The app session of the user is rejected on its next use, since its device row is gone.</summary>
	public async Task<AppDataDeletion> DeleteAsync(string email, CancellationToken cancellationToken)
	{
		var normalizedEmail = EmailAddress.Normalize(email);
		if (normalizedEmail.Length == 0)
		{
			return AppDataDeletion.Nothing;
		}

		var devices = await deleteDevices(normalizedEmail, cancellationToken);
		var appUser = await deleteAppUser(normalizedEmail, cancellationToken);
		var codes = await deleteCodes(normalizedEmail, cancellationToken);
		return new AppDataDeletion(devices, appUser, codes);
	}

	private static async Task<int> DeletePartitionAsync(TableClient tableClient, string partitionKey, CancellationToken cancellationToken)
	{
		var deleted = 0;
		try
		{
			await foreach (var entity in tableClient.QueryAsync<TableEntity>(
				e => e.PartitionKey == partitionKey, select: ["PartitionKey", "RowKey"], cancellationToken: cancellationToken))
			{
				if (await DeleteEntityAsync(tableClient, entity.PartitionKey, entity.RowKey, cancellationToken))
				{
					deleted++;
				}
			}
		}
		catch (RequestFailedException ex) when (ex.Status == 404)
		{
			// The table is created by mobile-api: no table, nothing to delete
		}
		return deleted;
	}

	private static async Task<bool> DeleteEntityAsync(TableClient tableClient, string partitionKey, string rowKey, CancellationToken cancellationToken)
	{
		try
		{
			// No exception when the row does not exist: a 404 response
			var response = await tableClient.DeleteEntityAsync(partitionKey, rowKey, ETag.All, cancellationToken);
			return response.Status != 404;
		}
		catch (RequestFailedException ex) when (ex.Status == 404)
		{
			// Already gone (or no table)
			return false;
		}
	}
}

public record AppDataDeletion(int Devices, bool AppUser, int Codes)
{
	public static readonly AppDataDeletion Nothing = new(0, false, 0);

	public bool Any => Devices > 0 || AppUser || Codes > 0;

	public string Describe()
	{
		var parts = new List<string>();
		if (Devices > 0) parts.Add(Devices == 1 ? "1 device" : $"{Devices} devices");
		if (AppUser) parts.Add("app account");
		if (Codes > 0) parts.Add(Codes == 1 ? "1 sign-in code" : $"{Codes} sign-in codes");
		return string.Join(", ", parts);
	}
}
