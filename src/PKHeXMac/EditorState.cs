using PKHeX.Core;

namespace PKHeXMac;

/// <summary>Which collection the center grid is currently showing.</summary>
public enum NavSection
{
    Trainer,
    Party,
    Box,
    Items,
    MysteryGifts,
    EventFlags,
}

/// <summary>
/// Shared, observable application state: the loaded <see cref="SaveFile"/>, current
/// navigation target, and the selected slot. View controllers subscribe to the events.
/// </summary>
public sealed class EditorState
{
    public SaveFile? Save { get; private set; }
    public string? FilePath { get; private set; }
    public bool IsDirty { get; private set; }

    public NavSection Section { get; private set; } = NavSection.Trainer;
    public int BoxIndex { get; private set; }
    public int SelectedSlot { get; private set; } = -1;

    /// <summary>A different save file was opened (or the file was closed).</summary>
    public event Action? SaveLoaded;
    /// <summary>The navigation target (Trainer / Party / a Box) changed.</summary>
    public event Action? NavigationChanged;
    /// <summary>The selected grid slot changed.</summary>
    public event Action? SelectionChanged;
    /// <summary>The dirty (unsaved-changes) flag changed.</summary>
    public event Action? DirtyChanged;
    /// <summary>A single grid slot's contents changed and its tile should refresh.</summary>
    public event Action<int>? SlotChanged;

    public bool HasSave => Save is not null;
    public bool SupportsItems => Save is { } s && s.Inventory.Pouches.Count > 0;
    public bool SupportsMysteryGifts => Save is IMysteryGiftStorageProvider;
    public IMysteryGiftStorage? GiftStorage => (Save as IMysteryGiftStorageProvider)?.MysteryGiftStorage;
    /// <summary>Gen 8/9 saves have no editable gift album; instead a Wonder Card is converted to a Pokémon and injected into a box.</summary>
    public bool SupportsGiftInject => Save is { Generation: 8 or 9 };
    /// <summary>Whether to surface a "Mystery Gifts" section at all: the album editor (Gen 4–7) or gift injection (Gen 8/9).</summary>
    public bool ShowMysteryGifts => SupportsMysteryGifts || SupportsGiftInject;
    /// <summary>Legends Z-A stores event/quest progress as FNV-keyed "EventWork" blocks we can edit.</summary>
    public bool SupportsEventFlags => Save is SAV9ZA;
    public int BoxCount => Save?.BoxCount ?? 0;
    public int SlotsPerBox => Save?.BoxSlotCount ?? 30;
    public int GridSlotCount => Section == NavSection.Party ? 6 : SlotsPerBox;

    public void Load(string path)
    {
        var data = File.ReadAllBytes(path);
        var sav = SaveUtil.GetSaveFile(data, path)
                  ?? throw new InvalidDataException("This file was not recognized as a supported Pokémon save file.");
        Save = sav;
        FilePath = path;
        IsDirty = false;
        Section = NavSection.Box;
        BoxIndex = Math.Clamp(sav.CurrentBox, 0, Math.Max(0, sav.BoxCount - 1));
        SelectedSlot = -1;

        SaveLoaded?.Invoke();
        NavigationChanged?.Invoke();
        SelectionChanged?.Invoke();
        DirtyChanged?.Invoke();
    }

    public void SaveTo(string path)
    {
        if (Save is not { } sav)
            return;
        File.WriteAllBytes(path, sav.Write().ToArray());
        FilePath = path;
        IsDirty = false;
        DirtyChanged?.Invoke();
    }

    public string BoxName(int box)
        => Save is IBoxDetailNameRead named ? named.GetBoxName(box) : BoxDetailNameExtensions.GetDefaultBoxName(box);

    public void Navigate(NavSection section, int boxIndex = 0)
    {
        Section = section;
        BoxIndex = boxIndex;
        SelectedSlot = -1;
        NavigationChanged?.Invoke();
        SelectionChanged?.Invoke();
    }

    public void SelectSlot(int slot)
    {
        SelectedSlot = slot;
        SelectionChanged?.Invoke();
    }

    /// <summary>Flags unsaved changes (used by direct edits such as trainer fields).</summary>
    public void MarkDirty()
    {
        if (IsDirty)
            return;
        IsDirty = true;
        DirtyChanged?.Invoke();
    }

    /// <summary>Returns the entity at the given grid slot, or null for an empty slot.</summary>
    public PKM? GetGridSlot(int slot)
    {
        if (Save is not { } sav)
            return null;

        if (Section == NavSection.Party)
        {
            if (slot >= sav.PartyCount)
                return null;
            var party = sav.GetPartySlotAtIndex(slot);
            return party.Species == 0 ? null : party;
        }

        var pk = sav.GetBoxSlotAtIndex(BoxIndex, slot);
        return pk.Species == 0 ? null : pk;
    }

    /// <summary>
    /// Places a Pokémon in the first open box slot (recalculating checksums) and flags unsaved changes.
    /// Returns the box/slot it landed in, or null if every box slot is occupied.
    /// </summary>
    public (int Box, int Slot)? InjectIntoBox(PKM pk)
    {
        if (Save is not { } sav)
            return null;

        int index = sav.NextOpenBoxSlot();
        if (index < 0)
            return null;

        pk.RefreshChecksum();
        sav.SetBoxSlotAtIndex(pk, index);
        MarkDirty();
        return (index / sav.BoxSlotCount, index % sav.BoxSlotCount);
    }

    /// <summary>Writes an edited entity back into the current grid slot, recalculating checksums.</summary>
    public void CommitGridSlot(PKM pk, int slot)
    {
        if (Save is not { } sav)
            return;

        pk.RefreshChecksum();
        if (Section == NavSection.Party)
            sav.SetPartySlotAtIndex(pk, slot);
        else
            sav.SetBoxSlotAtIndex(pk, BoxIndex, slot);

        if (!IsDirty)
        {
            IsDirty = true;
            DirtyChanged?.Invoke();
        }
        SlotChanged?.Invoke(slot);
    }
}
