using Xunit;
using Frosto.EmailAddresses;

namespace Frosto.EmailAddresses.Tests;

public class EmailAddressRedactTests
{
    [Theory]
    [InlineData("550 5.1.1 <user@example.com>: Recipient address rejected", "550 5.1.1 <(email)>: Recipient address rejected")]
    [InlineData("first.last+tag@example.co.uk, o'neil@example.com", "(email), (email)")]
    [InlineData("{\"email\":\"user@example.com\"}", "{\"email\":\"(email)\"}")]
    [InlineData("GET /unsubscribe?email=user%40example.com&lang=en", "GET (email)&lang=en")]
    [InlineData("2.0.0 Ok: queued", "2.0.0 Ok: queued")]
    [InlineData("", "")]
    [InlineData(null, null)]
    public void RedactHidesTheAddresses(string? text, string? expected)
    {
        Assert.Equal(expected, EmailAddress.Redact(text));
    }
}
