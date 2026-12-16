using System.Text;

namespace Frosto.PushNotifications.Tests;

public class FcmServiceAccountKeyTests
{
    // Synthetic key: not a real credential.
    private const string SyntheticJson =
        "{\"type\":\"service_account\",\"project_id\":\"demo\",\"private_key\":\"-----BEGIN PRIVATE KEY-----\\nfake\\n-----END PRIVATE KEY-----\\n\",\"client_email\":\"sender@demo.iam.gserviceaccount.com\"}";

    private static string Encode(string text) => Convert.ToBase64String(Encoding.UTF8.GetBytes(text));

    [Fact]
    public void Decode_ReturnsJson_WhenBase64IsValid()
    {
        Assert.Equal(SyntheticJson, FcmServiceAccountKey.Decode(Encode(SyntheticJson)));
    }

    [Fact]
    public void Decode_IgnoresSurroundingWhitespace()
    {
        Assert.Equal(SyntheticJson, FcmServiceAccountKey.Decode($"  {Encode(SyntheticJson)}\n"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Decode_Throws_WhenMissing(string? value)
    {
        var exception = Assert.Throws<InvalidOperationException>(() => FcmServiceAccountKey.Decode(value));

        Assert.Contains(FcmServiceAccountKey.EnvironmentVariableName, exception.Message);
    }

    [Fact]
    public void Decode_Throws_WhenNotBase64_WithoutLeakingValue()
    {
        const string notBase64 = "not-base64-secret!";

        var exception = Assert.Throws<InvalidOperationException>(() => FcmServiceAccountKey.Decode(notBase64));

        Assert.DoesNotContain(notBase64, exception.Message);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("{\"type\":\"authorized_user\"}")]
    [InlineData("{\"project_info\":{}}")]
    public void Decode_Throws_WhenNotAServiceAccountJson(string content)
    {
        var exception = Assert.Throws<InvalidOperationException>(() => FcmServiceAccountKey.Decode(Encode(content)));

        Assert.Contains("service account", exception.Message);
    }

    [Fact]
    public void FromEnvironment_ReadsAgreedVariable()
    {
        var previous = Environment.GetEnvironmentVariable(FcmServiceAccountKey.EnvironmentVariableName);
        try
        {
            Environment.SetEnvironmentVariable(FcmServiceAccountKey.EnvironmentVariableName, Encode(SyntheticJson));

            Assert.Equal(SyntheticJson, FcmServiceAccountKey.FromEnvironment());
        }
        finally
        {
            Environment.SetEnvironmentVariable(FcmServiceAccountKey.EnvironmentVariableName, previous);
        }
    }
}
