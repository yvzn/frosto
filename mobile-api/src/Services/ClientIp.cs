using System.Net;
using Microsoft.AspNetCore.Http;

namespace mobile_api.Services;

internal static class ClientIp
{
	public static string? From(HttpRequest request)
		=> Parse(request.Headers["X-Forwarded-For"].ToString()) ?? Format(request.HttpContext.Connection.RemoteIpAddress);

	/// <summary>
	/// The last entry of X-Forwarded-For is the one added by the Azure front end; earlier entries come from the client
	/// and can be forged. Azure may append the client port ("1.2.3.4:5678").
	/// </summary>
	public static string? Parse(string? forwardedFor)
	{
		if (string.IsNullOrWhiteSpace(forwardedFor))
		{
			return null;
		}

		var last = forwardedFor.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).LastOrDefault();
		if (last is null)
		{
			return null;
		}

		if (IPAddress.TryParse(last, out var address))
		{
			return Format(address);
		}

		if (IPEndPoint.TryParse(last, out var endPoint))
		{
			return Format(endPoint.Address);
		}

		return null;
	}

	private static string? Format(IPAddress? address)
		=> address is null ? null
			: address.IsIPv4MappedToIPv6 ? address.MapToIPv4().ToString()
			: address.ToString();
}
