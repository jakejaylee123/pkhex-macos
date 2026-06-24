using AppKit;
using UniformTypeIdentifiers;

namespace PKHeXMac.UI;

/// <summary>Shared file-type metadata and an open-panel prompt for Wonder Card (Mystery Gift) files.</summary>
public static class GiftFiles
{
    // Extensions PKHeX can parse (see MysteryGift.GetMysteryGift).
    public static readonly string[] Extensions =
    [
        "wc6", "wc7", "wc8", "wb8", "wa8", "wc9", "wa9",
        "pgt", "pcd", "wc4", "pgf", "wr7", "wb7", "wb7full",
        "wc5full", "wc6full", "wc7full", "wc8full",
    ];

    // Map the importable extensions to content types for an open panel's file filter.
    // Unregistered extensions resolve to dynamic UTTypes, which still filter by extension.
    public static UTType[] ContentTypes()
    {
        var types = new List<UTType>(Extensions.Length);
        foreach (var ext in Extensions)
        {
            if (UTType.CreateFromExtension(ext) is { } t)
                types.Add(t);
        }
        return [.. types];
    }

    /// <summary>Prompts for a Wonder Card file; returns the chosen path, or null if cancelled.</summary>
    public static string? Prompt(string title)
        => PromptMany(title, allowMultiple: false) is [var path, ..] ? path : null;

    /// <summary>Prompts for one or more Wonder Card files; returns the chosen paths (empty if cancelled).</summary>
    public static string[] PromptMany(string title, bool allowMultiple = true)
    {
        var panel = NSOpenPanel.OpenPanel;
        panel.CanChooseFiles = true;
        panel.CanChooseDirectories = false;
        panel.AllowsMultipleSelection = allowMultiple;
        panel.Title = title;
        panel.Prompt = "Choose";
        var types = ContentTypes();
        if (types.Length > 0)
            panel.AllowedContentTypes = types;
        if (panel.RunModal() != 1)
            return [];
        return panel.Urls.Select(u => u.Path).Where(p => p is not null).ToArray()!;
    }
}
