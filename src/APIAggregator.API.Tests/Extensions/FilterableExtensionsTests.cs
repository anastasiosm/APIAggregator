using System.Text.Json;
using APIAggregator.API.Extensions;
using APIAggregator.API.Features.Aggregation;
using APIAggregator.API.Interfaces;

namespace APIAggregator.API.Tests.Extensions;

public class FilterableExtensionsTests
{
    private record Article(string Title, DateTime? CreatedAt, string? Category, int? Relevance) : IFilterable;

    private static AggregatedItemDto CreateData() => new(
        "Athens", "Greece", 37.98, 23.73,
        new Dictionary<string, object?>
        {
            ["News"] = new List<Article>
            {
                new("old", new DateTime(2026, 1, 1), "Sports", 2),
                new("new", new DateTime(2026, 3, 1), "Tech", 1),
                new("middle", new DateTime(2026, 2, 1), "Sports", 3)
            }
        });

    private static string Titles(AggregatedItemDto data) =>
        string.Join(",", ((IEnumerable<object>)data.Data["News"]!).Cast<Article>().Select(a => a.Title));

    [Fact]
    public void NoSortField_SortsNewestFirst()
    {
        var data = CreateData();

        data.ApplyFilteringAndSorting(category: null);

        Assert.Equal("new,middle,old", Titles(data));
    }

    [Fact]
    public void Category_KeepsOnlyMatchingItems()
    {
        var data = CreateData();

        data.ApplyFilteringAndSorting("Sports");

        Assert.Equal("middle,old", Titles(data));
    }

    [Fact]
    public void SortField_SortsAscendingByDefault()
    {
        var data = CreateData();

        data.ApplyFilteringAndSorting(null, SortField.Relevance);

        Assert.Equal("new,old,middle", Titles(data));
    }

    [Fact]
    public void SortFieldWithDescending_SortsDescending()
    {
        var data = CreateData();

        data.ApplyFilteringAndSorting(null, SortField.Relevance, descending: true);

        Assert.Equal("middle,old,new", Titles(data));
    }

    [Fact]
    public void UnsupportedSortField_Throws()
    {
        var data = CreateData();

        Assert.Throws<ArgumentOutOfRangeException>(
            () => data.ApplyFilteringAndSorting(null, (SortField)99));
    }

    [Fact]
    public void FilteredItems_KeepTheirOwnPropertiesInJson()
    {
        var data = CreateData();

        data.ApplyFilteringAndSorting("Tech");

        Assert.Contains("\"title\":\"new\"", JsonSerializer.Serialize(data, JsonSerializerOptions.Web));
    }
}
