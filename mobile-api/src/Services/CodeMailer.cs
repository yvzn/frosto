using System.Net.Http.Json;
using System.Text;
using mobile_api.Models;
using Microsoft.Extensions.Logging;

namespace mobile_api.Services;

/// <summary>Sends the 6-digit verification code through Scaleway, with the same sender identity as batch.</summary>
public class CodeMailer(IHttpClientFactory httpClientFactory, ILogger<CodeMailer> logger)
{
	private static readonly (string displayName, string address) FromFrench = ("Yvan de AlerteGelee.fr", "eXZhbkBhbGVydGVnZWxlZXMuZnI=");
	private static readonly (string displayName, string address) FromEnglish = ("Yvan from FrostAlert.net", "eXZhbkBmcm9zdGFsZXJ0Lm5ldA==");

	private readonly HttpClient httpClient = httpClientFactory.CreateClient("default");

	public async Task<bool> SendCodeAsync(string email, string code, string lang, CancellationToken cancellationToken)
	{
		var (displayName, address) = lang == "en" ? FromEnglish : FromFrench;
		var (subject, text, html) = lang == "en" ? English(code) : French(code);

		var message = new ScalewayApiEmailRequest
		{
			from = new() { name = displayName, email = Encoding.UTF8.GetString(Convert.FromBase64String(address)) },
			to = [new() { email = email }],
			subject = subject,
			project_id = AppSettings.ScalewayProjectId,
			text = text,
			html = html,
		};

		using var request = new HttpRequestMessage(HttpMethod.Post, AppSettings.ScalewayApiUrl)
		{
			Content = JsonContent.Create(message),
		};
		request.Headers.Add("X-Auth-Token", AppSettings.ScalewayApiKey);

		try
		{
			using var response = await httpClient.SendAsync(request, cancellationToken);
			if (!response.IsSuccessStatusCode)
			{
				// The response body does not contain the code
				var responseContent = EmailAddress.Redact(await response.Content.ReadAsStringAsync(cancellationToken));
				logger.LogError("Failed to send code email: HTTP {StatusCode} [{ResponseContent}]", response.StatusCode, responseContent);
				return false;
			}
			return true;
		}
		catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
		{
			logger.LogError(ex, "Failed to send code email");
			return false;
		}
	}

	internal static (string subject, string text, string html) French(string code)
	{
		var minutes = (int)AppSettings.CodeLifetime.TotalMinutes;
		var subject = $"{code} est votre code AlerteGelee.fr";
		var text = $"""
			Bonjour,

			Votre code de vérification pour l'application AlerteGelee.fr : {code}

			Ce code expire dans {minutes} minutes.

			Si vous n'êtes pas à l'origine de cette demande, ignorez ce message.

			Yvan de AlerteGelee.fr
			""";
		var html = $"""
			<p>Bonjour,</p>
			<p>Votre code de vérification pour l'application AlerteGelee.fr&nbsp;:</p>
			<p style="font-size:2em;font-weight:bold;letter-spacing:.2em">{code}</p>
			<p>Ce code expire dans {minutes} minutes.</p>
			<p>Si vous n'êtes pas à l'origine de cette demande, ignorez ce message.</p>
			<p>Yvan de AlerteGelee.fr</p>
			""";
		return (subject, text, html);
	}

	internal static (string subject, string text, string html) English(string code)
	{
		var minutes = (int)AppSettings.CodeLifetime.TotalMinutes;
		var subject = $"{code} is your FrostAlert.net code";
		var text = $"""
			Hello,

			Your verification code for the FrostAlert.net app: {code}

			This code expires in {minutes} minutes.

			If you did not request it, you can ignore this message.

			Yvan from FrostAlert.net
			""";
		var html = $"""
			<p>Hello,</p>
			<p>Your verification code for the FrostAlert.net app:</p>
			<p style="font-size:2em;font-weight:bold;letter-spacing:.2em">{code}</p>
			<p>This code expires in {minutes} minutes.</p>
			<p>If you did not request it, you can ignore this message.</p>
			<p>Yvan from FrostAlert.net</p>
			""";
		return (subject, text, html);
	}
}
