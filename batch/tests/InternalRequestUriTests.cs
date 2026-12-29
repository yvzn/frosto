using batch.Services;

namespace batch.Tests;

public class InternalRequestUriTests
{
	[Fact]
	public void SendsTheKeyAsAHeader()
	{
		using var client = new HttpClient();

		InternalRequestUri.Authenticate(client, "synthetic-key");

		Assert.Equal("synthetic-key", Assert.Single(client.DefaultRequestHeaders.GetValues("x-functions-key")));
	}
}
