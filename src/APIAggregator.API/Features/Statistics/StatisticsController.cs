using APIAggregator.API.Infrastructure.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace APIAggregator.API.Features.Statistics
{
	public record StatisticsDto(List<ApiStatisticsDto> Statistics);

	public record ApiStatisticsDto(string ApiName,int TotalRequests,double AverageResponseTime,	PerformanceBucketsDto PerformanceBuckets	);

	public record PerformanceBucketsDto(int Fast,int Average,int Slow);

	

	[ApiController]
	[Route("api/[controller]")]
	public class StatisticsController : ControllerBase
	{
		private readonly IStatisticsService _statisticsService;
		private readonly ILogger<StatisticsController> _logger;
		public StatisticsController(
			IStatisticsService statisticsService,
			ILogger<StatisticsController> logger)
		{
			_statisticsService = statisticsService;
			_logger = logger;
		}
		
		[HttpGet]
		[Authorize(Policy = AuthenticationConfiguration.ReadStatistics)]
		[ProducesResponseType(typeof(StatisticsDto), StatusCodes.Status200OK)]
		public async Task<ActionResult<StatisticsDto>> GetStatistics(
			CancellationToken cancellationToken = default)
		{
			_logger.LogInformation("Processing statistics request");
			var stats = await _statisticsService.GetStatistics(cancellationToken);
			return Ok(stats);
		}
	}	
}
