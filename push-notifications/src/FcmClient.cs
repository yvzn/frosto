using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Google.Apis.Auth.OAuth2;

namespace Frosto.PushNotifications;

/// <summary>
/// Sends messages with the Firebase Cloud Messaging HTTP v1 API.
/// Results and exceptions never contain the installation id of the phone.
/// </summary>
public sealed class FcmClient
{
	public const string DefaultApiUrl = "https://fcm.googleapis.com";

	private const string Scope = "https://www.googleapis.com/auth/firebase.messaging";

	private static readonly JsonSerializerOptions jsonOptions = new()
	{
		PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
		DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
	};

	private readonly Func<HttpClient> createHttpClient;
	private readonly Func<CancellationToken, Task<string>> getAccessToken;
	private readonly Uri sendUri;

	/// <param name="createHttpClient">Called for each message. Retries and timeouts are up to the caller's client.</param>
	/// <param name="serviceAccountJson">See <see cref="FcmServiceAccountKey"/>.</param>
	/// <param name="apiUrl">Other host than Firebase, for local runs.</param>
	public FcmClient(Func<HttpClient> createHttpClient, string serviceAccountJson, string? apiUrl = null)
		: this(createHttpClient, ReadProjectId(serviceAccountJson), BuildAccessTokenProvider(serviceAccountJson), apiUrl)
	{
	}

	internal FcmClient(
		Func<HttpClient> createHttpClient,
		string projectId,
		Func<CancellationToken, Task<string>> getAccessToken,
		string? apiUrl = null)
	{
		this.createHttpClient = createHttpClient;
		this.getAccessToken = getAccessToken;
		var baseUrl = string.IsNullOrWhiteSpace(apiUrl) ? DefaultApiUrl : apiUrl.TrimEnd('/');
		sendUri = new Uri($"{baseUrl}/v1/projects/{Uri.EscapeDataString(projectId)}/messages:send");
	}

	public async Task<PushResult> SendAsync(PushMessage message, CancellationToken cancellationToken = default)
	{
		using var request = new HttpRequestMessage(HttpMethod.Post, sendUri)
		{
			Content = JsonContent.Create(BuildBody(message), options: jsonOptions),
		};
		request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await getAccessToken(cancellationToken));

		using var response = await createHttpClient().SendAsync(request, cancellationToken);
		if (response.IsSuccessStatusCode)
		{
			return new PushResult(PushStatus.Sent);
		}

		var errorCode = ReadErrorCode(await response.Content.ReadAsStringAsync(cancellationToken));

		// Not any 404: a wrong project or URL must not be mistaken for an uninstalled app
		var status = response.StatusCode == HttpStatusCode.NotFound && errorCode == "UNREGISTERED"
			? PushStatus.Unregistered
			: PushStatus.Failed;
		return new PushResult(status, $"HTTP {(int)response.StatusCode} {errorCode}".TrimEnd());
	}

	private static object BuildBody(PushMessage message) => new
	{
		Message = new
		{
			message.Fid,
			Notification = new { message.Title, message.Body },
			message.Data,
			Android = new
			{
				Priority = "HIGH",
				Ttl = $"{(long)message.TimeToLive.TotalSeconds}s",
				Notification = new { message.ChannelId, message.Tag },
			},
		},
	};

	/// <summary>FCM error code in <c>error.details[].errorCode</c>, else the generic <c>error.status</c>.</summary>
	private static string? ReadErrorCode(string content)
	{
		try
		{
			using var document = JsonDocument.Parse(content);
			if (document.RootElement.ValueKind != JsonValueKind.Object
				|| !document.RootElement.TryGetProperty("error", out var error)
				|| error.ValueKind != JsonValueKind.Object)
			{
				return null;
			}

			if (error.TryGetProperty("details", out var details) && details.ValueKind == JsonValueKind.Array)
			{
				foreach (var detail in details.EnumerateArray())
				{
					if (ReadString(detail, "errorCode") is { } errorCode)
					{
						return errorCode;
					}
				}
			}
			return ReadString(error, "status");
		}
		catch (JsonException)
		{
			return null;
		}
	}

	private static string? ReadString(JsonElement element, string name)
		=> element.ValueKind == JsonValueKind.Object
			&& element.TryGetProperty(name, out var value)
			&& value.ValueKind == JsonValueKind.String
				? value.GetString()
				: null;

	private static string ReadProjectId(string serviceAccountJson)
	{
		using var document = JsonDocument.Parse(serviceAccountJson);
		return ReadString(document.RootElement, "project_id") is { Length: > 0 } projectId
			? projectId
			: throw new InvalidOperationException("The FCM service account key has no project_id.");
	}

	private static Func<CancellationToken, Task<string>> BuildAccessTokenProvider(string serviceAccountJson)
	{
		// Caches the access token and renews it before it expires
		ITokenAccess credential = CredentialFactory.FromJson<ServiceAccountCredential>(serviceAccountJson)
			.ToGoogleCredential()
			.CreateScoped(Scope);
		return cancellationToken => credential.GetAccessTokenForRequestAsync(cancellationToken: cancellationToken);
	}
}
