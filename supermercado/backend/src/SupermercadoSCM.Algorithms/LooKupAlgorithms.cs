namespace SupermercadoSCM.Algorithms;

/// <summary>
/// Índice Hash en memoria: construcción O(n), búsqueda por clave en O(1) promedio.
/// </summary>
public sealed class HashIndex<TKey, TValue> where TKey : notnull
{
    private readonly Dictionary<TKey, TValue> _buckets;

    public HashIndex(IEnumerable<TValue> items, Func<TValue, TKey> keySelector, IEqualityComparer<TKey>? comparer = null)
    {
        _buckets = new Dictionary<TKey, TValue>(comparer);
        foreach (var item in items)
        {
            _buckets[keySelector(item)] = item;
        }
    }

    public int Count => _buckets.Count;

    public bool Contains(TKey key) => _buckets.ContainsKey(key);

    public TValue? GetOrDefault(TKey key) =>
        _buckets.TryGetValue(key, out var value) ? value : default;
}

/// <summary>
/// Búsqueda Binaria sobre colecciones previamente ordenadas por código: O(log n).
/// </summary>
public static class BinarySearchCatalog
{
    public static T? SearchByCode<T>(IReadOnlyList<T> sortedItems, Func<T, string> codeSelector, string targetCode)
    {
        if (sortedItems.Count == 0 || string.IsNullOrWhiteSpace(targetCode))
        {
            return default;
        }

        var target = targetCode.Trim();
        var low = 0;
        var high = sortedItems.Count - 1;

        while (low <= high)
        {
            var mid = low + ((high - low) / 2); // Evita desbordamiento de enteros
            var midCode = codeSelector(sortedItems[mid]).Trim();
            var cmp = string.Compare(midCode, target, StringComparison.OrdinalIgnoreCase);

            if (cmp == 0)
            {
                return sortedItems[mid];
            }

            if (cmp < 0)
            {
                low = mid + 1;
            }
            else
            {
                high = mid - 1;
            }
        }

        return default;
    }
}
