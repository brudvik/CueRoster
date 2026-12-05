namespace CueRoster.Domain;

/// <summary>Small helpers for the ordered lists inside the aggregate.</summary>
internal static class ListExtensions
{
    /// <summary>
    /// Moves the first item matching <paramref name="match"/> to <paramref name="newIndex"/>,
    /// shifting the items in between. The index is the position after the move.
    /// </summary>
    /// <returns><see langword="true"/> when the item was found.</returns>
    /// <exception cref="DomainException">The new position is outside the list.</exception>
    public static bool Move<T>(this List<T> list, Predicate<T> match, int newIndex)
    {
        var oldIndex = list.FindIndex(match);
        if (oldIndex < 0)
        {
            return false;
        }

        Guard.Index(newIndex, list.Count - 1);
        var item = list[oldIndex];
        list.RemoveAt(oldIndex);
        list.Insert(newIndex, item);
        return true;
    }

    /// <summary>Inserts at <paramref name="index"/>, or appends when it is <see langword="null"/>.</summary>
    /// <exception cref="DomainException">The position is outside 0..Count.</exception>
    public static void InsertOrAdd<T>(this List<T> list, T item, int? index)
    {
        if (index is null)
        {
            list.Add(item);
            return;
        }

        Guard.Index(index.Value, list.Count);
        list.Insert(index.Value, item);
    }
}
