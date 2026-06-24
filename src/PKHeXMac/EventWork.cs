using PKHeX.Core;

namespace PKHeXMac;

/// <summary>
/// Read/write helpers for Pokémon Legends Z-A "EventWork" storage blocks (event flags, work/quest
/// values). Each block is a contiguous table of <c>(FNV-1a-64 hash key, value)</c> entries terminated
/// by an empty slot.
///
/// In practice the game zero-initializes empty slots (key == 0), which does <em>not</em> match the
/// <see cref="FnvHash.HashEmpty"/> sentinel that PKHeX's built-in <c>CountUsed</c>/<c>HasSpace</c>/
/// <c>Sort</c> helpers assume — so those helpers are unreliable on real saves. These methods instead
/// treat key 0 (and the sentinel) as empty, keep the used region packed at the front, and re-sort by
/// key after inserting so the table matches what the game writes.
///
/// This is reverse-engineered, brand-new territory: setting an event/quest flag the game didn't set
/// itself can leave story state inconsistent. Always keep a save backup.
/// </summary>
public static class EventWork
{
    public static ulong Hash(ReadOnlySpan<char> name) => FnvHash.HashFnv1a_64(name);

    public static bool IsEmptyKey(ulong key) => key == 0 || key == FnvHash.HashEmpty;

    /// <summary>Number of populated entries (slots before the first empty key).</summary>
    public static int UsedCount<T>(EventWorkStorage64<T> store) where T : struct, IEquatable<T>
    {
        int cap = store.Count;
        for (int i = 0; i < cap; i++)
        {
            if (IsEmptyKey(store.GetKey(i)))
                return i;
        }
        return cap;
    }

    /// <summary>Index of the entry with the given hash, or -1 if absent.</summary>
    public static int Find<T>(EventWorkStorage64<T> store, ulong hash) where T : struct, IEquatable<T>
    {
        int cap = store.Count;
        for (int i = 0; i < cap; i++)
        {
            var key = store.GetKey(i);
            if (key == hash)
                return i;
            if (IsEmptyKey(key))
                break;
        }
        return -1;
    }

    public static bool TryGet<T>(EventWorkStorage64<T> store, ulong hash, out T value) where T : struct, IEquatable<T>
    {
        int idx = Find(store, hash);
        if (idx < 0)
        {
            value = default;
            return false;
        }
        value = store.GetValue(idx);
        return true;
    }

    /// <summary>
    /// Sets (or inserts) the value for the given hash. Returns false only if the block is full and the
    /// key isn't already present.
    /// </summary>
    public static bool Set<T>(EventWorkStorage64<T> store, ulong hash, T value) where T : struct, IEquatable<T>
    {
        int idx = Find(store, hash);
        bool added = false;
        if (idx < 0)
        {
            int used = UsedCount(store);
            if (used >= store.Count)
                return false; // table full
            idx = used;
            store.SetKey(idx, hash);
            added = true;
        }
        store.SetValue(idx, value);
        if (added)
            SortUsed(store); // keep the table key-sorted like the game does
        return true;
    }

    /// <summary>Removes the entry for the given hash, shifting later entries down. Returns false if absent.</summary>
    public static bool Delete<T>(EventWorkStorage64<T> store, ulong hash) where T : struct, IEquatable<T>
    {
        int idx = Find(store, hash);
        if (idx < 0)
            return false;

        int used = UsedCount(store);
        for (int i = idx; i < used - 1; i++)
        {
            store.SetKey(i, store.GetKey(i + 1));
            store.SetValue(i, store.GetValue(i + 1));
        }
        store.SetKey(used - 1, 0);
        store.SetValue(used - 1, default);
        return true;
    }

    // Sort the populated region ascending by key (matches the game's on-disk ordering), leaving the
    // empty slots (key 0) after it.
    private static void SortUsed<T>(EventWorkStorage64<T> store) where T : struct, IEquatable<T>
    {
        int used = UsedCount(store);
        var entries = new (ulong Key, T Value)[used];
        for (int i = 0; i < used; i++)
            entries[i] = (store.GetKey(i), store.GetValue(i));
        Array.Sort(entries, static (a, b) => a.Key.CompareTo(b.Key));
        for (int i = 0; i < used; i++)
        {
            store.SetKey(i, entries[i].Key);
            store.SetValue(i, entries[i].Value);
        }
    }
}
