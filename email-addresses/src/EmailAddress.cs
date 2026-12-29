using System.Text.RegularExpressions;

namespace Frosto.EmailAddresses;

public static partial class EmailAddress
{
	/// <summary>Normalization shared by mobile-api, batch and admin: trimmed, lowercased.</summary>
	public static string Normalize(string email) => email.Trim().ToLowerInvariant();

	/// <summary>
	/// Hides the addresses of a text before it is logged: mail servers and HTTP services often quote the recipient.
	/// </summary>
	public static string? Redact(string? text) => text is null ? null : Addresses().Replace(text, "(email)");

	// Also the URL-encoded form (%40). Rather hides too much than too little around the address.
	[GeneratedRegex("""[^\s<>"\[\](),;:]+(?:@|%40)[^\s<>"\[\](),;:'/?&#]+""")]
	private static partial Regex Addresses();
}
