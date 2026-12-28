using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace mobile_api.Services;

internal static class Secrets
{
	public static string NewCode() => RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");

	/// <summary>Random 32 bytes, base64url-encoded. Stored only as a hash.</summary>
	public static string NewDeviceToken() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));

	/// <summary>Lowercase hex SHA-256 of the UTF-8 value.</summary>
	public static string Hash(string value) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

	/// <summary>Lowercase hex HMAC-SHA256 of the UTF-8 value: for values that are easy to guess, such as IP addresses.</summary>
	public static string Hash(string value, byte[] key) => Convert.ToHexStringLower(HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(value)));

	/// <summary>The code id salts the hash, so the same code never gives the same hash twice.</summary>
	public static string HashCode(string codeId, string code) => Hash($"{codeId}:{code}");

	public static bool HashEquals(string? expectedHash, string actualHash)
		=> expectedHash is not null
			&& CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(expectedHash), Encoding.ASCII.GetBytes(actualHash));
}
