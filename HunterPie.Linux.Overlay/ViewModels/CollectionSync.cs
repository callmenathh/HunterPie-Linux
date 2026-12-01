using System.Collections.ObjectModel;

namespace HunterPie.Linux.Overlay.ViewModels;

internal static class CollectionSync
{
    /// <summary>
    /// Makes <paramref name="target"/> mirror <paramref name="source"/> (by key), reusing view models
    /// so bars animate instead of being recreated every tick.
    /// </summary>
    public static void Sync<TSource, TVm>(
        ObservableCollection<TVm> target,
        IReadOnlyList<TSource> source,
        Func<TSource, object> key,
        Func<TVm, object> vmKey,
        Func<TSource, TVm> create,
        Action<TVm, TSource> update)
    {
        var wanted = source.Select(key).ToHashSet();

        for (int i = target.Count - 1; i >= 0; i--)
            if (!wanted.Contains(vmKey(target[i])))
                target.RemoveAt(i);

        for (int i = 0; i < source.Count; i++)
        {
            object k = key(source[i]);
            int existing = -1;
            for (int j = 0; j < target.Count; j++)
                if (Equals(vmKey(target[j]), k)) { existing = j; break; }

            TVm vm;
            if (existing < 0)
            {
                vm = create(source[i]);
                target.Insert(Math.Min(i, target.Count), vm);
            }
            else
            {
                vm = target[existing];
                if (existing != i && i < target.Count)
                    target.Move(existing, i);
            }

            update(vm, source[i]);
        }
    }
}
