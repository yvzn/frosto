using System.Text;
using System.Text.Json;

namespace Frosto.PushNotifications;

/// <summary>
/// Reads the Firebase Cloud Messaging service account key, shared by <c>batch</c> and <c>admin</c>.
/// The key is the service account JSON, stored base64-encoded in a single app setting
/// so that its line breaks survive (App Service, Functions, Key Vault reference).
/// </summary>
public static class FcmServiceAccountKey
{
	/// <summary>Agreed app setting / environment variable that holds the base64-encoded JSON key.</summary>
	public const string EnvironmentVariableName = "FCM_SERVICE_ACCOUNT_KEY";

	/// <summary>Returns the decoded service account JSON from the agreed environment variable.</summary>
	public static string FromEnvironment() =>
		Decode(Environment.GetEnvironmentVariable(EnvironmentVariableName));

	/// <summary>
	/// Decodes a base64-encoded service account JSON and checks it looks like one.
	/// Error messages never contain the value.
	/// </summary>
	public static string Decode(string? base64)
	{
		if (string.IsNullOrWhiteSpace(base64))
		{
			throw new InvalidOperationException(
				$"FCM service account key is missing. Set {EnvironmentVariableName} " +
				"to the base64-encoded service account JSON.");
		}

		string json;
		try
		{
			json = new UTF8Encoding(false, true).GetString(Convert.FromBase64String(base64.Trim()));
		}
		catch (Exception ex) when (ex is FormatException or ArgumentException)
		{
			throw new InvalidOperationException(
				$"{EnvironmentVariableName} is not valid base64-encoded UTF-8 text.");
		}

		EnsureServiceAccountJson(json);
		return json;
	}

	private static void EnsureServiceAccountJson(string json)
	{
		try
		{
			using var document = JsonDocument.Parse(json);
			if (document.RootElement.ValueKind == JsonValueKind.Object
				&& document.RootElement.TryGetProperty("type", out var type)
				&& type.ValueKind == JsonValueKind.String
				&& type.GetString() == "service_account")
			{
				return;
			}
		}
		catch (JsonException)
		{
			// Same error as a JSON of the wrong kind.
		}

		throw new InvalidOperationException(
			$"{EnvironmentVariableName} does not decode to a service account JSON key " +
			"(a JSON object with \"type\": \"service_account\").");
	}
}
