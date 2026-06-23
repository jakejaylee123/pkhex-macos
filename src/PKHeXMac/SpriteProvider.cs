using AppKit;
using Foundation;
using PKHeX.Core;

namespace PKHeXMac;

/// <summary>
/// Loads bundled PKHeX box sprites (<c>b_&lt;species&gt;[-form][s].png</c>) by entity, with
/// graceful fallbacks for missing forms / shiny variants. Loaded images are cached.
/// </summary>
public static class SpriteProvider
{
    private static readonly string SpriteRoot =
        Path.Combine(NSBundle.MainBundle.ResourcePath ?? AppContext.BaseDirectory, "Sprites");

    private static readonly Dictionary<string, NSImage?> Cache = new();

    /// <summary>Sprite for an entity, honouring species/form/shiny. Returns null for an empty slot.</summary>
    public static NSImage? ForEntity(PKM? pk)
    {
        if (pk is null || pk.Species == 0)
            return null;
        return ForSpecies(pk.Species, pk.Form, pk.IsShiny);
    }

    public static NSImage? ForSpecies(ushort species, byte form = 0, bool shiny = false)
    {
        // Most specific first, then progressively fall back.
        foreach (var name in CandidateNames(species, form, shiny))
        {
            var img = Load(name);
            if (img is not null)
                return img;
        }
        return null;
    }

    private static IEnumerable<string> CandidateNames(ushort species, byte form, bool shiny)
    {
        var s = shiny ? "s" : "";
        if (form > 0)
        {
            if (shiny) yield return $"b_{species}-{form}s";
            yield return $"b_{species}-{form}";
        }
        if (shiny) yield return $"b_{species}s";
        yield return $"b_{species}";
        // last resort: the generic "unknown" sprite
        yield return "b_0";
    }

    private static NSImage? Load(string baseName)
    {
        if (Cache.TryGetValue(baseName, out var cached))
            return cached;

        var path = Path.Combine(SpriteRoot, baseName + ".png");
        NSImage? image = File.Exists(path) ? new NSImage(path) : null;
        Cache[baseName] = image;
        return image;
    }
}
