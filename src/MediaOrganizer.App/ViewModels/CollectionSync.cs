using System.Collections.ObjectModel;

namespace MediaOrganizer.App.ViewModels;

/// <summary>Atualiza uma lista já na tela mexendo só no que mudou, para não perder rolagem, foco e imagens carregadas.</summary>
internal static class CollectionSync
{
    public static void Apply<T>(ObservableCollection<T> target, IReadOnlyList<T> wanted) where T : notnull
    {
        var keep = wanted.ToHashSet();
        for (var i = target.Count - 1; i >= 0; i--)
            if (!keep.Contains(target[i])) target.RemoveAt(i);

        for (var i = 0; i < wanted.Count; i++)
        {
            if (i < target.Count && EqualityComparer<T>.Default.Equals(target[i], wanted[i])) continue;
            var current = target.IndexOf(wanted[i]);
            if (current >= 0) target.Move(current, i);
            else target.Insert(i, wanted[i]);
        }
    }
}
