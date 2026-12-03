using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Azure.Data.Tables;
using Microsoft.Extensions.Azure;
using Microsoft.Extensions.Caching.Memory;
using Polly;

namespace batch.Services;

public sealed class RestrictedEmailDomainReader
{
	private const string CacheKey = "restricted-email-domains";
	private static readonly TimeSpan CacheDuration = TimeSpan.FromSeconds(45);
	private readonly Func<CancellationToken, Task<HashSet<string>>> _readDomainsAsync;
	private readonly ResiliencePipeline _retryPipeline;
	private readonly IMemoryCache _cache;
	private readonly TimeSpan _cacheDuration;

	public RestrictedEmailDomainReader(
		IAzureClientFactory<TableClient> azureClientFactory,
		IMemoryCache cache)
		: this(
			cancellationToken => RestrictedEmailDomains.ReadAsync(
				azureClientFactory.CreateClient("restricteddomainTableClient"),
				cancellationToken),
			RetryStrategy.For.DataAccess,
			cache,
			CacheDuration)
	{
	}

	internal RestrictedEmailDomainReader(
		Func<CancellationToken, Task<HashSet<string>>> readDomainsAsync,
		ResiliencePipeline retryPipeline,
		IMemoryCache cache,
		TimeSpan cacheDuration)
	{
		_readDomainsAsync = readDomainsAsync;
		_retryPipeline = retryPipeline;
		_cache = cache;
		_cacheDuration = cacheDuration;
	}

	public async Task<IReadOnlySet<string>> GetAsync(CancellationToken cancellationToken)
	{
		if (_cache.TryGetValue<IReadOnlySet<string>>(CacheKey, out var cached) &&
			cached is not null)
		{
			return cached;
		}

		var domains = await _retryPipeline.ExecuteAsync(
			async token => await _readDomainsAsync(token),
			cancellationToken);
		_cache.Set(CacheKey, (IReadOnlySet<string>)domains, _cacheDuration);
		return domains;
	}
}
