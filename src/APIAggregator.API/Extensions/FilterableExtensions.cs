using APIAggregator.API.Features.Aggregation;
using APIAggregator.API.Interfaces;

namespace APIAggregator.API.Extensions
{
	/// <summary>
	/// Provides extension methods for filtering and sorting collections of <see cref="IFilterable"/> items.
	/// </summary>
	public static class FilterableExtensions
	{
		/// <summary>
		/// Applies filtering and sorting to all entries in an <see cref="AggregatedItemDto"/> 
		/// that contain collections of <see cref="IFilterable"/> items.
		/// </summary>
		/// <param name="aggregated">
		/// The aggregated data object containing a dictionary of data sets.
		/// </param>
		/// <param name="category">
		/// Optional category used for filtering. 
		/// If null, no category filter is applied.
		/// </param>
		/// <param name="sortBy">Optional field to sort by. If null, items are sorted newest first.</param>
		/// <param name="descending">Sort direction. Only applies when <paramref name="sortBy"/> is provided.</param>
		public static void ApplyFilteringAndSorting(
			this AggregatedItemDto aggregated,
			string? category,
			SortField? sortBy = null,
			bool descending = false)
		{
			if (aggregated == null) throw new ArgumentNullException(nameof(aggregated));

			foreach (var key in aggregated.Data.Keys.ToList())
			{
				if (aggregated.Data[key] is IEnumerable<IFilterable> items)
				{
					// List<object>, so that JSON includes all properties of each item and not only those of IFilterable
					aggregated.Data[key] = FilterAndSortItems(items, category, sortBy, descending).ToList<object>();
				}
			}
		}

		/// <summary>
		/// Filters and sorts a collection of <see cref="IFilterable"/> items.
		/// Only items with a valid CreatedAt date are included in the results.
		/// </summary>
		/// <param name="items">The collection of filterable items to process. Cannot be null.</param>
		/// <param name="category">The category to filter by, or null to include all items.</param>
		/// <param name="sortBy">The field to sort by, or null to sort newest to oldest.</param>
		/// <param name="descending">Sort direction when <paramref name="sortBy"/> is provided.</param>
		/// <returns>
		/// The filtered and sorted collection of items with valid dates. 
		/// Items without a CreatedAt date are excluded. Never null.
		/// </returns>
		private static IEnumerable<IFilterable> FilterAndSortItems(
			IEnumerable<IFilterable> items, string? category, SortField? sortBy, bool descending)
		{
			if (items == null) throw new ArgumentNullException(nameof(items));
			return items
				.Where(x => x.CreatedAt.HasValue)               // Exclude items without dates
				.FilterAndSort(
					filter: x => MatchesCategory(x, category),
					sortBy: x => GetSortValue(x, sortBy ?? SortField.CreatedAt)!,
					descending: sortBy == null || descending
				);
		}

		private static object? GetSortValue(IFilterable item, SortField sortBy) => sortBy switch
		{
			SortField.CreatedAt => item.CreatedAt,
			SortField.Category => item.Category,
			SortField.Relevance => item.Relevance,
			_ => throw new ArgumentOutOfRangeException(nameof(sortBy), sortBy, "Unsupported sort field.")
		};

		/// <summary>
		/// Determines whether a given <see cref="IFilterable"/> item matches the specified category.
		/// </summary>
		/// <param name="item">The item to evaluate. Cannot be null.</param>
		/// <param name="category">The category to compare against. If null, all items match.</param>
		/// <returns>
		/// True if the category is null (no filtering), or if the item's category matches the specified category.
		/// </returns>
		private static bool MatchesCategory(IFilterable item, string? category)
		{
			if (item == null)
				throw new ArgumentNullException(nameof(item));

			return category == null || item.Category == category;
		}
	}
}
