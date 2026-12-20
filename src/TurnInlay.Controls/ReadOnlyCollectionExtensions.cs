using System.Collections.ObjectModel;

namespace TurnInlay.Controls;

internal static class ReadOnlyCollectionExtensions

{

    public static ReadOnlyCollection<T> ToReadOnly<T>(this IEnumerable<T> items)

    {

        return new ReadOnlyCollection<T>(items.ToList());

    }

}
