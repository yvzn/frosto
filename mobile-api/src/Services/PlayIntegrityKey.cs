using System.Text;
using System.Text.Json;

namespace mobile_api.Services;

/// <summary>
/// Reads the key of the service account that decodes Play Integrity tokens. Same format as the FCM key
/// (<c>FCM_SERVICE_ACCOUNT_KEY</c>): the service account JSON, base64-encoded in a single app setting so that its
/// line breaks survive. A separate account, without IAM roles: it can only decode verdicts.
/// </summary>
internal static class PlayIntegrityKey
{
	public const string EnvironmentVariableName = "PLAY_INTEGRITY_SERVICE_ACCOUNT_KEY";

	/// <summary>Returns the decoded service account JSON from the environment variable.</summary>
	public static string FromEnvironment() => Decode(Environment.GetEnvironmentVariable(EnvironmentVariableName));

	/// <summary>Decodes a base64-encoded service account JSON and checks it looks like one. Error messages never contain the value.</summary>
	public static string Decode(string? base64)
	{
		if (string.IsNullOrWhiteSpace(base64))
		{
			throw new InvalidOperationException(
				$"Play Integrity service account key is missing. Set {EnvironmentVariableName} " +
				"to the base64-encoded service account JSON.");
		}

		string json;
		try
		{
			json = new UTF8Encoding(false, true).GetString(Convert.FromBase64String(base64.Trim()));
		}
		catch (Exception ex) when (ex is FormatException or ArgumentException)
		{
			throw new InvalidOperationException($"{EnvironmentVariableName} is not valid base64-encoded UTF-8 text.");
		}

		try
		{
			using var document = JsonDocument.Parse(json);
			if (document.RootElement.ValueKind == JsonValueKind.Object
				&& document.RootElement.TryGetProperty("type", out var type)
				&& type.ValueKind == JsonValueKind.String
				&& type.GetString() == "service_account")
			{
				return json;
			}
		}
		catch (JsonException)
		{
			// Same error as a JSON of the wrong kind
		}

		throw new InvalidOperationException(
			$"{EnvironmentVariableName} does not decode to a service account JSON key " +
			"(a JSON object with \"type\": \"service_account\").");
	}
}
