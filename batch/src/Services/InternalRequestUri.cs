using System;
using System.Collections.Specialized;
using System.Net.Http;
using System.Web;

namespace batch.Services;

internal class InternalRequestUri
{
	/// <summary>HTTP client of the calls between functions. Not to be used for any other host.</summary>
	public const string HttpClientName = "internal";

	private readonly string functionName;
	private readonly NameValueCollection queryString;

	public InternalRequestUri(string functionName, NameValueCollection? queryParameters = default)
	{
		this.functionName = functionName;

		queryString = HttpUtility.ParseQueryString(string.Empty);

		if (queryParameters is not null)
		{
			queryString.Add(queryParameters);
		}
	}

	/// <summary>Authenticates with a header, so that addresses can be logged.</summary>
	public static void Authenticate(HttpClient client, string apiKey)
		=> client.DefaultRequestHeaders.TryAddWithoutValidation("x-functions-key", apiKey);

	public string AbsoluteUri
		=> $"{AppSettings.InternalProtocol}://{HostName}/api/{functionName}?{queryString}";

	public static string HostName
		=> Environment.GetEnvironmentVariable("WEBSITE_HOSTNAME") ?? string.Empty;
}
