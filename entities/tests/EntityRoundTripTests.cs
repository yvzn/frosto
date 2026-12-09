using Xunit;
using Frosto.Entities;

namespace entities_tests;

public class EntityRoundTripTests
{
    [Fact]
    public void FeedbackEntity_RoundTripsTriageAndSubmissionDate()
    {
        var date = DateTimeOffset.Parse("2026-01-02T03:04:05Z");
        var entity = new FeedbackEntity
        {
            PartitionKey = "feedback",
            RowKey = "one",
            submittedAt = date,
            triageStatus = "triaged",
            replyStatus = "NeedsReply",
            ideaStatus = "Saved",
            archived = false,
        };
        var tableEntity = entity.ToTableEntity();
        Assert.Equal(date, tableEntity["submittedAt"]);
        Assert.Equal("triaged", tableEntity["triageStatus"]);
        Assert.Equal("NeedsReply", tableEntity["replyStatus"]);
        Assert.Equal("Saved", tableEntity["ideaStatus"]);
        Assert.Equal(false, tableEntity["archived"]);
    }

    [Fact]
    public void LocationEntity_RoundTrips_AllColumns()
    {
        var entity = new LocationEntity
        {
            PartitionKey = "France",
            RowKey = "Paris",
            city = "Paris",
            country = "France",
            coordinates = "48.8566,2.3522",
            users = "test@example.com,another@example.com",
            uat = true,
            disabled = false,
            channel = "web",
            zipCode = "75000",
            lang = "fr",
            timezone = "Europe/Paris",
            offset = "+01:00",
            temperatureUnit = "C",
            minThreshold = 0.5,
            minTemperatureAdjustment = -1.5,
            weatherApiUrl = "https://example.test/{0}/{1}",
            appEnabled = true,
            utc_offset_minutes = 60,
            preferred_local_time_minutes = 510,
            hemisphere = "N",
        };

        var tableEntity = entity.ToTableEntity();

        Assert.Equal("Paris", entity.RowKey);
        Assert.Equal(true, tableEntity["uat"] as bool?);
        Assert.Equal(false, tableEntity["disabled"] as bool?);
        Assert.Equal(0.5, tableEntity["minThreshold"] as double?);
        Assert.Equal(-1.5, tableEntity["minTemperatureAdjustment"] as double?);
        Assert.Equal("https://example.test/{0}/{1}", tableEntity["weatherApiUrl"] as string);
        Assert.Equal(true, tableEntity["appEnabled"] as bool?);
        Assert.Equal(60, tableEntity["utc_offset_minutes"] as int?);
        Assert.Equal(510, tableEntity["preferred_local_time_minutes"] as int?);
        Assert.Equal("N", tableEntity["hemisphere"] as string);
    }

    [Fact]
    public void UserEntity_Disabled_IsBoolAndCreated_RemainsString()
    {
        var entity = new UserEntity
        {
            PartitionKey = "users",
            RowKey = "abc",
            email = "alice@example.com",
            disabled = true,
            created = "2025-01-01T00:00:00Z",
            userConsent = "true",
            lang = "fr",
        };

        var tableEntity = entity.ToTableEntity();

        Assert.Equal(typeof(bool), tableEntity["disabled"]?.GetType());
        Assert.Equal(typeof(string), tableEntity["created"]?.GetType());
        Assert.Equal(typeof(string), tableEntity["email"]?.GetType());
    }

    [Fact]
    public void LegacyNullableFields_AreSupported_WhenMissing()
    {
        var location = new LocationEntity
        {
            PartitionKey = "France",
            RowKey = "Paris",
            city = "Paris",
            country = "France",
        };

        var tableEntity = location.ToTableEntity();

        Assert.False(tableEntity.ContainsKey("disabled"));
        Assert.False(tableEntity.ContainsKey("appEnabled"));
        Assert.False(tableEntity.ContainsKey("minThreshold"));
        Assert.False(tableEntity.ContainsKey("weatherApiUrl"));
        Assert.False(tableEntity.ContainsKey("preferred_local_time_minutes"));
    }

    [Fact]
    public void UnsubscribeEntity_PreservesTokenField()
    {
        var entity = new UnsubscribeEntity
        {
            PartitionKey = "France",
            RowKey = "token-1",
            token = "abc123",
            user = "user@example.com",
            email = "user@example.com",
            locid = "France|Paris",
        };

        var tableEntity = entity.ToTableEntity();

        Assert.Equal("abc123", tableEntity["token"] as string);
        Assert.Equal("France|Paris", tableEntity["locid"] as string);
    }

    [Fact]
    public void RestrictedEmailDomain_RoundTripsReviewInformation()
    {
        var startedAt = DateTimeOffset.Parse("2026-12-01T08:00:00Z");
        var reviewAt = DateTimeOffset.Parse("2026-12-08T08:00:00Z");
        var entity = new RestrictedEmailDomainEntity
        {
            PartitionKey = "restricted",
            RowKey = "example.com",
            domain = "example.com",
            reason = "550 spam detected",
            startedAt = startedAt,
            reviewAt = reviewAt,
        };

        var tableEntity = entity.ToTableEntity();

        Assert.Equal("example.com", tableEntity["domain"]);
        Assert.Equal("550 spam detected", tableEntity["reason"]);
        Assert.Equal(startedAt, tableEntity["startedAt"]);
        Assert.Equal(reviewAt, tableEntity["reviewAt"]);
    }

    [Theory]
    [InlineData(" Example.COM ", "example.com")]
    [InlineData("bücher.example", "xn--bcher-kva.example")]
    public void TryNormalizeDomain_NormalizesValidDomains(string input, string expected)
    {
        Assert.True(RestrictedEmailDomains.TryNormalizeDomain(input, out var actual));
        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData("")]
    [InlineData("localhost")]
    [InlineData("user@example.com")]
    [InlineData("https://example.com")]
    [InlineData("example.com.")]
    public void TryNormalizeDomain_RejectsNonDomains(string input)
    {
        Assert.False(RestrictedEmailDomains.TryNormalizeDomain(input, out _));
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

        var result = RestrictedEmailDomains.ExcludeRestricted(
            recipients,
            new HashSet<string>(StringComparer.Ordinal) { "example.com" });

        Assert.Equal(["allowed@notexample.com", "allowed@sub.example.com"], result);
    }
}
