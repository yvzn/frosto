using Xunit;
using Frosto.EmailAddresses;

namespace Frosto.EmailAddresses.Tests;

public class EmailDomainTests
{
    [Theory]
    [InlineData(" Example.COM ", "example.com")]
    [InlineData("bücher.example", "xn--bcher-kva.example")]
    public void TryNormalize_NormalizesValidDomains(string input, string expected)
    {
        Assert.True(EmailDomain.TryNormalize(input, out var actual));
        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData("")]
    [InlineData("localhost")]
    [InlineData("user@example.com")]
    [InlineData("https://example.com")]
    [InlineData("example.com.")]
    public void TryNormalize_RejectsNonDomains(string input)
    {
        Assert.False(EmailDomain.TryNormalize(input, out _));
    }

    [Fact]
    public void ExcludeRestricted_UsesExactNormalizedDomainMatching()
    {
        var recipients = new[]
        {
            "Alice@Example.com",
            " bob@example.com ",
            "allowed@notexample.com",
            "allowed@sub.example.com",
        };

        var result = EmailDomain.ExcludeRestricted(
            recipients,
            new HashSet<string>(StringComparer.Ordinal) { "example.com" });

        Assert.Equal(["allowed@notexample.com", "allowed@sub.example.com"], result);
    }
}
