using System.Security.Cryptography;
using System.Text;

namespace mobile_api.Services;

/// <summary>
/// Secret key that hashes the IP addresses of the rate limit counters. A plain hash would not be enough: there are few
/// enough IPv4 addresses to try them all. Kept in the app settings, away from the table.
/// </summary>
internal static class IpHashKey
{
	public const string EnvironmentVariableName = "RATE_LIMIT_IP_HASH_KEY";
	public const int MinLength = 32;

	/// <summary>
	/// Used when the setting is missing or too short: sign-in keeps working and no address is stored in clear, but each
	/// instance counts on its own and the counters restart with it.
	/// </summary>
	private static readonly byte[] fallback = RandomNumberGenerator.GetBytes(32);

	public static bool IsConfigured => IsValid(Environment.GetEnvironmentVariable(EnvironmentVariableName));

	public static byte[] FromEnvironment() => Parse(Environment.GetEnvironmentVariable(EnvironmentVariableName));

	/// <summary>Any text of at least <see cref="MinLength"/> characters, e.g. 32 random bytes in base64.</summary>
	internal static byte[] Parse(string? value) => IsValid(value) ? Encoding.UTF8.GetBytes(value!.Trim()) : fallback;

	private static bool IsValid(string? value) => value?.Trim().Length >= MinLength;
}
