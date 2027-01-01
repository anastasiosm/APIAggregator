using System.Text.Json.Serialization;

namespace APIAggregator.API.Features.Aggregation;

/// <summary>
/// Fields that filterable results can be sorted by.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<SortField>))]
public enum SortField
{
	CreatedAt,
	Category,
	Relevance
}
