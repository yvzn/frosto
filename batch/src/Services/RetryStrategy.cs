using System;
using System.IO;
using System.Net.Http;
using System.Net.Sockets;
using Polly;
using Polly.Timeout;

namespace batch.Services;

internal class RetryStrategy
{
	public ResiliencePipeline<HttpResponseMessage> InternalHttp { get; }

	public ResiliencePipeline<HttpResponseMessage> ExternalHttp { get; }

	public ResiliencePipeline DataAccess { get; }

	public ResiliencePipeline<string?> Smtp { get; }

#if DEBUG
	private static TimeSpan DefaultTimeout => TimeSpan.FromMinutes(2);
	private static TimeSpan LongTimeout => TimeSpan.FromMinutes(2);
	private const int MaxRetries = 1;
#else
	private static TimeSpan DefaultTimeout => TimeSpan.FromSeconds(15);
	private static TimeSpan LongTimeout => DefaultTimeout.Multiply(4);
	private const int MaxRetries = 5;
#endif

	// singleton
	public static RetryStrategy For { get; } = new();

	private RetryStrategy()
	{
		InternalHttp = new ResiliencePipelineBuilder<HttpResponseMessage>()
			.AddRetry(new()
			{
				ShouldHandle = new PredicateBuilder<HttpResponseMessage>()
					.Handle<Exception>(ex => IsHttpException(ex) || IsTimeoutException(ex))
					.HandleResult(r => !r.IsSuccessStatusCode && r.StatusCode != System.Net.HttpStatusCode.BadRequest && r.StatusCode != System.Net.HttpStatusCode.BadGateway),
				Delay = TimeSpan.FromSeconds(1),
				MaxRetryAttempts = MaxRetries,
				BackoffType = DelayBackoffType.Constant
			})
			.AddTimeout(DefaultTimeout)
			.Build();

		var externalHttp = new ResiliencePipelineBuilder<HttpResponseMessage>();
		ConfigureExternalHttp(externalHttp);
		ExternalHttp = externalHttp.Build();

		DataAccess = new ResiliencePipelineBuilder()
			.AddRetry(new()
			{
				ShouldHandle = new PredicateBuilder()
					.Handle<Azure.RequestFailedException>(),
				Delay = TimeSpan.FromSeconds(1),
				MaxRetryAttempts = MaxRetries,
				BackoffType = DelayBackoffType.Constant
			})
			.AddTimeout(DefaultTimeout)
			.Build();

		Smtp = new ResiliencePipelineBuilder<string?>()
			.AddRetry(new()
			{
				ShouldHandle = new PredicateBuilder<string?>()
					.Handle<Exception>(/* any exception */)
					.HandleResult(response => response is null || !response.StartsWith("2.")),
				Delay = TimeSpan.FromSeconds(1),
				MaxRetryAttempts = MaxRetries,
				BackoffType = DelayBackoffType.Exponential,
				UseJitter = true,
			})
			.AddTimeout(LongTimeout)
			.Build();
	}

	/// <summary>Policy of calls to external services. Also used by the HTTP client of the weather API (Program.cs).</summary>
	public static void ConfigureExternalHttp(ResiliencePipelineBuilder<HttpResponseMessage> builder)
	{
		builder
			.AddRetry(new()
			{
				ShouldHandle = new PredicateBuilder<HttpResponseMessage>()
					.Handle<Exception>(ex => IsHttpException(ex) || IsTimeoutException(ex))
					.HandleResult(r => !r.IsSuccessStatusCode),
				Delay = TimeSpan.FromSeconds(1),
				MaxRetryAttempts = MaxRetries,
				BackoffType = DelayBackoffType.Exponential,
				UseJitter = true,
			})
			.AddTimeout(DefaultTimeout);
	}

	/// <summary>
	/// Policy of the calls to Firebase (Program.cs). Other errors are final, such as 404 for an uninstalled app.
	/// </summary>
	public static void ConfigurePushHttp(ResiliencePipelineBuilder<HttpResponseMessage> builder)
	{
		builder
			.AddRetry(new()
			{
				ShouldHandle = new PredicateBuilder<HttpResponseMessage>()
					.Handle<Exception>(ex => IsHttpException(ex) || IsTimeoutException(ex))
					.HandleResult(r => r.StatusCode == System.Net.HttpStatusCode.TooManyRequests || (int)r.StatusCode >= 500),
				Delay = TimeSpan.FromSeconds(1),
				MaxRetryAttempts = MaxRetries,
				BackoffType = DelayBackoffType.Exponential,
				UseJitter = true,
			})
			.AddTimeout(DefaultTimeout);
	}

	private static bool IsHttpException(Exception ex) => ex is SocketException or IOException or HttpRequestException;

	private static bool IsTimeoutException(Exception ex) => ex is TimeoutRejectedException;
}
