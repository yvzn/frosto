using System.Net;
using System.Security.Cryptography;
using System.Text.Json;

namespace Frosto.PushNotifications.Tests;

public class FcmClientTests
{
	private const string DeviceFid = "synthetic-device-fid";

	private static readonly PushMessage Message = new()
	{
		Fid = DeviceFid,
		Title = "Paris",
		Body = "Freezing temperatures",
		ChannelId = PushChannels.FrostAlerts,
		Tag = "location-1",
		Data = new Dictionary<string, string> { ["locationId"] = "location-1" },
	};

	private readonly FakeHandler handler = new();

	private FcmClient CreateClient(string? apiUrl = null) =>
		new(() => new HttpClient(handler), "demo", _ => Task.FromResult("access-token"), apiUrl);

	[Fact]
	public async Task SendAsync_PostsTheMessage()
	{
		var result = await CreateClient().SendAsync(Message);

		Assert.Equal(PushStatus.Sent, result.Status);
		Assert.Equal("https://fcm.googleapis.com/v1/projects/demo/messages:send", handler.Uri);
		Assert.Equal("Bearer access-token", handler.Authorization);

		using var body = JsonDocument.Parse(handler.Body!);
		var message = body.RootElement.GetProperty("message");
		Assert.Equal(DeviceFid, message.GetProperty("fid").GetString());
		Assert.Equal("Paris", message.GetProperty("notification").GetProperty("title").GetString());
		Assert.Equal("Freezing temperatures", message.GetProperty("notification").GetProperty("body").GetString());
		// Keys of data are read by the app: they must not be renamed by the JSON naming policy
		Assert.Equal("location-1", message.GetProperty("data").GetProperty("locationId").GetString());
		var android = message.GetProperty("android");
		Assert.Equal("HIGH", android.GetProperty("priority").GetString());
		Assert.Equal("86400s", android.GetProperty("ttl").GetString());
		Assert.Equal("frost_alerts", android.GetProperty("notification").GetProperty("channel_id").GetString());
		Assert.Equal("location-1", android.GetProperty("notification").GetProperty("tag").GetString());
	}

	[Fact]
	public async Task SendAsync_UsesTheOtherHost_WhenSet()
	{
		await CreateClient("http://localhost:7090/fcm/").SendAsync(Message);

		Assert.Equal("http://localhost:7090/fcm/v1/projects/demo/messages:send", handler.Uri);
	}

	[Theory]
	[InlineData(404, """{"error":{"status":"NOT_FOUND","details":[{"@type":"type.googleapis.com/google.firebase.fcm.v1.FcmError","errorCode":"UNREGISTERED"}]}}""", PushStatus.Unregistered)]
	[InlineData(404, """{"error":{"status":"NOT_FOUND","message":"Requested entity was not found."}}""", PushStatus.Failed)]
	[InlineData(404, "<html>not found</html>", PushStatus.Failed)]
	[InlineData(403, """{"error":{"status":"PERMISSION_DENIED","details":[{"errorCode":"SENDER_ID_MISMATCH"}]}}""", PushStatus.Failed)]
	[InlineData(500, "", PushStatus.Failed)]
	public async Task SendAsync_OnlyReportsUnregistered_WhenFirebaseSaysSo(int status, string body, PushStatus expected)
	{
		handler.Status = (HttpStatusCode)status;
		handler.Response = body;

		Assert.Equal(expected, (await CreateClient().SendAsync(Message)).Status);
	}

	[Fact]
	public async Task SendAsync_ErrorNeverContainsTheFid()
	{
		handler.Status = HttpStatusCode.BadRequest;
		handler.Response = """{"error":{"status":"INVALID_ARGUMENT","message":"Invalid fid TOKEN"}}""".Replace("TOKEN", DeviceFid);

		var result = await CreateClient().SendAsync(Message);

		Assert.Equal("HTTP 400 INVALID_ARGUMENT", result.Error);
	}

	[Fact]
	public void Constructor_AcceptsAServiceAccountKey()
	{
		using var rsa = RSA.Create(2048);
		var json = JsonSerializer.Serialize(new
		{
			type = "service_account",
			project_id = "demo",
			private_key_id = "synthetic",
			private_key = rsa.ExportPkcs8PrivateKeyPem(),
			client_email = "sender@demo.iam.gserviceaccount.com",
			token_uri = "http://localhost/token",
		});

		Assert.NotNull(new FcmClient(() => new HttpClient(handler), json));
	}

	[Fact]
	public void Constructor_Throws_WithoutProjectId()
	{
		Assert.Throws<InvalidOperationException>(
			() => new FcmClient(() => new HttpClient(handler), """{"type":"service_account"}"""));
	}

	private sealed class FakeHandler : HttpMessageHandler
	{
		public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
		public string Response { get; set; } = "{}";
		public string? Uri { get; private set; }
		public string? Authorization { get; private set; }
		public string? Body { get; private set; }

		protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
		{
			Uri = request.RequestUri!.ToString();
			Authorization = request.Headers.Authorization?.ToString();
			Body = await request.Content!.ReadAsStringAsync(cancellationToken);
			return new HttpResponseMessage(Status) { Content = new StringContent(Response) };
		}
	}
}
