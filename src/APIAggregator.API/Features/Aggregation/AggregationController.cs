using APIAggregator.API.Features.Aggregation;
using APIAggregator.API.Infrastructure.Authentication;
using APIAggregator.API.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

[ApiController]
[Route("api/[controller]")]
public class AggregationController : ControllerBase
{
    private readonly IAggregationService _aggregationService;
    private readonly IClientIpAddressProvider _ipAddressProvider;
    private readonly ILogger<AggregationController> _logger;

    public AggregationController(
        IAggregationService aggregationService,
        IClientIpAddressProvider ipAddressProvider,
        ILogger<AggregationController> logger)
    {
        _aggregationService = aggregationService;
        _ipAddressProvider = ipAddressProvider;
        _logger = logger;
    }

    /// <summary>
    /// Get aggregated data for a location based on IP address
    /// </summary>
    /// <param name="ip">IP address (optional - will auto-detect if not provided)</param>
    /// <param name="category">Filter by category</param>
    /// <param name="sortBy">Sort field. When omitted, results are sorted newest first</param>
    /// <param name="descending">Sort descending. Only applies together with sortBy</param>
    /// <param name="cancellationToken">Cancellation token</param>
    [HttpGet]
    [Authorize(Policy = AuthenticationConfiguration.ReadAggregation)]
    [ProducesResponseType(typeof(AggregatedItemDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<AggregatedItemDto>> GetAggregatedData(
        [FromQuery] string? ip = null,
        [FromQuery] string? category = null,
        [FromQuery] SortField? sortBy = null,
        [FromQuery] bool descending = false,
        CancellationToken cancellationToken = default)
    {
        // If IP not provided, detect from request
        if (string.IsNullOrWhiteSpace(ip))
        {
            ip = _ipAddressProvider.GetClientIpAddress();
        }

        // Validate
        if (!IpAddressNormalizer.TryNormalize(ip, out var validIp))
        {
            _logger.LogWarning("Rejected request without a valid IP address");
            return Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "A valid IPv4 or IPv6 address is required. Provide it using ?ip=YOUR_IP");
        }

        _logger.LogInformation("Processing aggregation request for IP: {Ip}", validIp);

        var result = await _aggregationService.GetAggregatedData(
            validIp,
            category: category,
            sortBy: sortBy,
            descending: descending,
            cancellationToken: cancellationToken);

        return Ok(result);
    }
}