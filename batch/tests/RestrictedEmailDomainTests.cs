using batch.Services;
using Microsoft.Extensions.Caching.Memory;
using Polly;
using Polly.Retry;

namespace batch.Tests;

public class RestrictedEmailDomainTests
{
	[Fact]
	public void NotifyAtLocationFiltersRestrictedRecipientsByExactNormalizedDomain()
	{
		var users = new[]
		{
			"blocked@example.com",
			"allowed@notexample.com",
			"allowed@sub.example.com",
		};

		var result = NotifyAtLocation2.FilterRestrictedUsers(
			users,
			new HashSet<string>(StringComparer.Ordinal) { "example.com" });

		Assert.Equal(["allowed@notexample.com", "allowed@sub.example.com"], result);
	}

	[Fact]
	public async Task ReaderRetriesDataAccessFailuresBeforeReturningDomains()
	{
		var attempts = 0;
		var pipeline = RetryImmediately(maxRetries: 2);
		using var cache = new MemoryCache(new MemoryCacheOptions());
		var reader = new RestrictedEmailDomainReader(
			_ =>
			{
				attempts++;
				return attempts < 3
					? Task.FromException<HashSet<string>>(new InvalidOperationException("transient"))
					: Task.FromResult(new HashSet<string>(StringComparer.Ordinal) { "example.com" });
			},
			pipeline,
			cache,
			TimeSpan.FromMinutes(1));

		var result = await reader.GetAsync(CancellationToken.None);

		Assert.Equal(3, attempts);
		Assert.Contains("example.com", result);
	}

	[Fact]
	public async Task ReaderFailsClosedWhenRetriesAreExhausted()
	{
		var attempts = 0;
		var pipeline = RetryImmediately(maxRetries: 2);
		using var cache = new MemoryCache(new MemoryCacheOptions());
		var reader = new RestrictedEmailDomainReader(
			_ =>
			{
				attempts++;
				return Task.FromException<HashSet<string>>(new InvalidOperationException("unavailable"));
			},
			pipeline,
			cache,
			TimeSpan.FromMinutes(1));

		await Assert.ThrowsAsync<InvalidOperationException>(
			() => reader.GetAsync(CancellationToken.None));

		Assert.Equal(3, attempts);
		Assert.False(cache.TryGetValue("restricted-email-domains", out _));
	}

	[Fact]
	public async Task ReaderCachesSuccessfulRestrictionRead()
	{
		var attempts = 0;
		var pipeline = RetryImmediately(maxRetries: 1);
		using var cache = new MemoryCache(new MemoryCacheOptions());
		var reader = new RestrictedEmailDomainReader(
			_ =>
			{
				attempts++;
				return Task.FromResult(new HashSet<string>(StringComparer.Ordinal) { "example.com" });
			},
			pipeline,
			cache,
			TimeSpan.FromMinutes(1));

		await reader.GetAsync(CancellationToken.None);
		await reader.GetAsync(CancellationToken.None);

		Assert.Equal(1, attempts);
	}

	private static ResiliencePipeline RetryImmediately(int maxRetries) =>
		new ResiliencePipelineBuilder()
			.AddRetry(new RetryStrategyOptions
			{
				ShouldHandle = new PredicateBuilder().Handle<InvalidOperationException>(),
				Delay = TimeSpan.Zero,
				MaxRetryAttempts = maxRetries,
			})
			.Build();
}
