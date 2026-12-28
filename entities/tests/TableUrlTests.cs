using Xunit;
using Frosto.Entities;

namespace entities_tests;

public class TableUrlTests
{
    [Theory]
    [InlineData("https://a.example/device(PartitionKey='user%40example.com',RowKey='id')", "https://a.example/device(REDACTED)")]
    [InlineData("https://a.example/device(PartitionKey='user@example.com',RowKey='id')?x=1", "https://a.example/device(REDACTED)?x=1")]
    [InlineData("https://a.example/ratelimit(PartitionKey='ip%3A203.0.113.7',RowKey='2026122810')", "https://a.example/ratelimit(REDACTED)")]
    [InlineData("https://a.example/device(PartitionKey='o''neil(1)@example.com',RowKey='id')?x=(1)", "https://a.example/device(REDACTED)?x=(1)")]
    [InlineData("https://a.example/device()?$filter=REDACTED", "https://a.example/device()?$filter=REDACTED")]
    [InlineData("GET a/device", "GET a/device")]
    [InlineData("", "")]
    [InlineData(null, null)]
    public void MaskKeysHidesOnlyTheKeys(string? text, string? expected)
    {
        Assert.Equal(expected, TableUrl.MaskKeys(text));
    }
}
