using System.Net;
using System.Text.Json;

namespace APIAggregator.API.Middleware;

/// <summary>
/// Catches unhandled exceptions and returns a JSON 500 response.
/// </summary>
public class ErrorHandlingMiddleware
{
	private readonly RequestDelegate _next;
	private readonly ILogger<ErrorHandlingMiddleware> _logger;

	public ErrorHandlingMiddleware(RequestDelegate next, ILogger<ErrorHandlingMiddleware> logger)
	{
		_next = next;
		_logger = logger;
	}

	public async Task InvokeAsync(HttpContext context)
	{
		try
		{
			await _next(context);
		}
		catch (Exception ex)
		{
			_logger.LogError(ex, "Unhandled exception occurred");
			context.Response.ContentType = "application/json";
			context.Response.StatusCode = (int)HttpStatusCode.InternalServerError;

			var result = JsonSerializer.Serialize(new
			{
				error = "An unexpected error occurred.",
				details = ex.Message 
			});

			await context.Response.WriteAsync(result);
		}
	}
}