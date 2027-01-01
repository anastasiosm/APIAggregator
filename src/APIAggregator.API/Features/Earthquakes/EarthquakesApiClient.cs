using APIAggregator.API.Interfaces;

namespace APIAggregator.API.Features.Earthquakes;

/// <summary>
/// Returns the earthquakes of the last 30 days near a location, from the USGS catalog. No API key is needed.
/// </summary>
public class EarthquakesApiClient : ILocationDataProvider
{
    private const int RadiusKm = 300;
    private const int MaxResults = 20;

    private readonly HttpClient _client;
    private readonly ILogger<EarthquakesApiClient> _logger;

    public EarthquakesApiClient(HttpClient client, ILogger<EarthquakesApiClient> logger)
    {
        _client = client;
        _logger = logger;
    }

    public string Name => "Earthquakes";

    public async Task<object?> GetDataAsync(double latitude, double longitude, CancellationToken cancellationToken)
    {
        // Without a start time, USGS returns the last 30 days
        var url = FormattableString.Invariant(
            $"fdsnws/event/1/query?format=geojson&eventtype=earthquake&latitude={latitude}&longitude={longitude}&maxradiuskm={RadiusKm}&minmagnitude=2.5&orderby=time&limit={MaxResults}");

        try
        {
            var response = await _client.GetFromJsonAsync<UsgsResponse>(url, cancellationToken);

            // An empty list means no earthquakes, while null means no answer
            return response?.Features?.Select(feature => ToDto(feature.Properties)).ToList();
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogError(ex, "Error fetching earthquakes");
            return null;
        }
    }

    private static EarthquakeDto ToDto(UsgsProperties earthquake) => new(
        earthquake.Place,
        earthquake.Mag,
        earthquake.Url,
        earthquake.Time is { } time ? DateTimeOffset.FromUnixTimeMilliseconds(time).UtcDateTime : null,
        ToCategory(earthquake.Mag),
        earthquake.Sig);

    internal static string? ToCategory(double? magnitude) => magnitude switch
    {
        null => null,
        < 4 => "Minor",
        < 5 => "Light",
        < 6 => "Moderate",
        _ => "Strong"
    };

    private record UsgsResponse(List<UsgsFeature>? Features);

    private record UsgsFeature(UsgsProperties Properties);

    private record UsgsProperties(double? Mag, string? Place, long? Time, string? Url, int? Sig);
}
