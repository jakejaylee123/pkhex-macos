using PKHeX.Core;

namespace PKHeXMac;

/// <summary>
/// Thin convenience layer over <see cref="GameInfo"/> string tables. Names are indexed by id
/// (species id, move id, …); the *Items lists are id-ordered (Text, Value) pairs for dropdowns,
/// with empty/reserved names filtered out.
/// </summary>
public static class Db
{
    private static GameStrings S => GameInfo.Strings;

    public static string Species(int id) => Name(S.Species, id);
    public static string Move(int id) => Name(S.Move, id);
    public static string Item(int id) => Name(S.Item, id);
    public static string Ability(int id) => Name(S.Ability, id);
    public static string Nature(int id) => Name(S.Natures, id);

    private static string Name(IReadOnlyList<string> list, int id)
        => (uint)id < (uint)list.Count ? list[id] : id.ToString();

    public static IReadOnlyList<ComboItem> SpeciesItems { get; } = BuildItems(S.Species, includeZeroAs: "(none)");
    public static IReadOnlyList<ComboItem> MoveItems { get; } = BuildItems(S.Move, includeZeroAs: "(none)");
    public static IReadOnlyList<ComboItem> ItemItems { get; } = BuildItems(S.Item, includeZeroAs: "(none)");
    public static IReadOnlyList<ComboItem> NatureItems { get; } = BuildItems(S.Natures, includeZeroAs: null);

    private static List<ComboItem> BuildItems(IReadOnlyList<string> names, string? includeZeroAs)
    {
        var list = new List<ComboItem>(names.Count);
        if (includeZeroAs is not null)
            list.Add(new ComboItem(includeZeroAs, 0));
        for (int i = 1; i < names.Count; i++)
        {
            var n = names[i];
            if (!string.IsNullOrWhiteSpace(n))
                list.Add(new ComboItem(n, i));
        }
        return list;
    }
}
