using System.Globalization;

namespace Frosto.EmailAddresses;

/// <summary>Rules on the domain part of an address.</summary>
public static class EmailDomain
{
	private static readonly IdnMapping Idn = new();

	public static bool TryNormalize(string? value, out string domain)
	{
		domain = string.Empty;
		if (string.IsNullOrWhiteSpace(value))
		{
			return false;
		}

		var candidate = value.Trim();
		if (candidate.Contains('@') || candidate.Contains('/') || candidate.EndsWith('.'))
		{
			return false;
		}

		try
		{
			candidate = Idn.GetAscii(candidate).ToLowerInvariant();
		}
		catch (ArgumentException)
		{
			return false;
		}

		if (!candidate.Contains('.') ||
			Uri.CheckHostName(candidate) != UriHostNameType.Dns ||
			candidate.Length > 253 ||
			candidate.Split('.').Any(label => label.Length is 0 or > 63))
		{
			return false;
		}

		domain = candidate;
		return true;
	}

	public static bool IsRestricted(string email, IReadOnlySet<string> restrictedDomains)
	{
		ArgumentNullException.ThrowIfNull(email);
		ArgumentNullException.ThrowIfNull(restrictedDomains);

		var separator = email.LastIndexOf('@');
		return separator > 0 &&
			TryNormalize(email[(separator + 1)..], out var domain) &&
			restrictedDomains.Contains(domain);
	}

	public static string[] ExcludeRestricted(
		IEnumerable<string> recipients,
		IReadOnlySet<string> restrictedDomains) =>
		recipients.Where(email => !IsRestricted(email, restrictedDomains)).ToArray();
}
