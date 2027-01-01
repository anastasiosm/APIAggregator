using APIAggregator.API.Interfaces;

namespace APIAggregator.API.Features.Earthquakes;

/// <param name="Category">Minor, Light, Moderate or Strong, based on the magnitude.</param>
/// <param name="Relevance">The significance that USGS gives to the earthquake. Higher is more significant.</param>
public record EarthquakeDto(
    string? Place,
    double? Magnitude,
    string? Url,
    DateTime? CreatedAt,
    string? Category,
    int? Relevance) : IFilterable;
