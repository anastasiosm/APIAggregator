using System.Net.Http.Headers;
using APIAggregator.API.Features.Statistics;
using Microsoft.Extensions.Http.Resilience;

namespace APIAggregator.API.Infrastructure.Http;

/// <summary>
/// Registers the HTTP clients of the external APIs with statistics, retries, a circuit breaker and timeouts.
/// </summary>
public static class HttpClientConfiguration
{
	/// <summary>
	/// The standard resilience handler applies, from the outside in: a total timeout of 30 seconds, up to 3 retries
	/// with increasing delays, the circuit breaker, and a timeout of 10 seconds for each attempt.
	/// </summary>
	public static void AddResilientHttpClientWithStats<TClient>(
		this IServiceCollection services,
		string baseUrl,
		string apiName,
		Action<HttpStandardResilienceOptions>? configure = null)
		where TClient : class
	{
		services.AddHttpClient<TClient>(client =>
		{
			client.BaseAddress = new Uri(baseUrl);
			client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
		})
		// Outermost, so the measured time includes the retries
		.AddHttpMessageHandler(sp =>
			new StatisticsTrackingHandler(sp.GetRequiredService<IStatisticsService>(), apiName))
		.AddStandardResilienceHandler(options =>
		{
			// Opens for 30 seconds when half of at least 10 attempts fail within 30 seconds.
			// A request makes up to 4 attempts, so a single failed request cannot open it.
			options.CircuitBreaker.MinimumThroughput = 10;
			options.CircuitBreaker.FailureRatio = 0.5;
			options.CircuitBreaker.SamplingDuration = TimeSpan.FromSeconds(30);
			options.CircuitBreaker.BreakDuration = TimeSpan.FromSeconds(30);

			configure?.Invoke(options);
		});
	}
}
