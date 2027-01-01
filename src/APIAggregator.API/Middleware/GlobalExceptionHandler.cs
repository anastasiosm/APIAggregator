using System.Diagnostics;
using APIAggregator.API.Features.IpGeolocation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace APIAggregator.API.Middleware;

/// <summary>
/// Turns unhandled exceptions into ProblemDetails (RFC 9457).
/// The exception goes only to the log, because its message can reveal internal details.
/// </summary>
public class GlobalExceptionHandler : IExceptionHandler
{
	private readonly IProblemDetailsService _problemDetails;
	private readonly ILogger<GlobalExceptionHandler> _logger;

	public GlobalExceptionHandler(IProblemDetailsService problemDetails, ILogger<GlobalExceptionHandler> logger)
	{
		_problemDetails = problemDetails;
		_logger = logger;
	}

	public async ValueTask<bool> TryHandleAsync(
		HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
	{
		// Same value as the traceId that ProblemDetails returns to the client
		_logger.LogError(
			exception,
			"Unhandled exception occurred. TraceId: {TraceId}",
			Activity.Current?.Id ?? httpContext.TraceIdentifier);

		var (status, title) = exception is LocationUnavailableException
			? (StatusCodes.Status502BadGateway, "The location of this IP address could not be determined.")
			: (StatusCodes.Status500InternalServerError, "An unexpected error occurred.");

		httpContext.Response.StatusCode = status;

		return await _problemDetails.TryWriteAsync(new ProblemDetailsContext
		{
			HttpContext = httpContext,
			ProblemDetails = new ProblemDetails { Status = status, Title = title }
		});
	}
}
