using Enums;
using SwitchGiftDataManager.Core;

namespace PKHeXMac;

/// <summary>
/// Forges a Nintendo BCAT package from wonder-card files so a Switch (with JKSV) can serve the gift
/// through the in-game Mystery Gift menu — the only way to "claim" Gen 8/9 gifts that aren't stored in
/// the save. Wraps <see cref="BCATManager"/> from the bundled Switch-Gift-Data-Manager library and
/// replicates its command-line save layout.
///
/// The user must supply a real dumped BCAT folder (from JKSV) as the template; we copy it and replace
/// only its <c>directories/&lt;folder&gt;/files.meta</c> and <c>files/&lt;name&gt;</c> with the forged gift data.
/// </summary>
public static class BcatForge
{
    public sealed record Result(bool Ok, string? OutputDir, string? Error);

    // Files a valid dumped BCAT folder must contain (see Switch-Gift-Data-Manager's CheckValidBcatPath).
    private static readonly string[] RequiredFiles =
        ["directories.meta", "etag.bin", "list.msgpack", "na_required", "passphrase.bin"];

    public static bool IsValidBcatSource(string path)
        => Directory.Exists(Path.Combine(path, "directories"))
        && RequiredFiles.All(f => File.Exists(Path.Combine(path, f)));

    /// <summary>Detects the game a wonder-card file targets (or null if unrecognized).</summary>
    public static Games? DetectGame(string cardFile)
    {
        try
        {
            var game = BCATManager.GetCompatibleGamesFromWC(File.ReadAllBytes(cardFile));
            return game is Games.None ? null : game;
        }
        catch
        {
            return null;
        }
    }

    public static Result Forge(IReadOnlyList<string> cardFiles, string sourceBcat, string destParent)
    {
        if (cardFiles.Count == 0)
            return new(false, null, "No wonder card files were selected.");
        if (!IsValidBcatSource(sourceBcat))
            return new(false, null,
                "That folder isn't a dumped BCAT. It must contain directories/, directories.meta, etag.bin, list.msgpack, na_required and passphrase.bin (dump it with JKSV first).");

        byte[] firstBytes;
        try { firstBytes = File.ReadAllBytes(cardFiles[0]); }
        catch (Exception ex) { return new(false, null, $"Could not read {Path.GetFileName(cardFiles[0])}: {ex.Message}"); }

        var game = BCATManager.GetCompatibleGamesFromWC(firstBytes);
        if (game is Games.None)
            return new(false, null, $"{Path.GetFileName(cardFiles[0])} isn't a recognized wonder card.");

        var mgr = new BCATManager(game);
        foreach (var file in cardFiles)
        {
            byte[] data;
            try { data = File.ReadAllBytes(file); }
            catch (Exception ex) { return new(false, null, $"Could not read {Path.GetFileName(file)}: {ex.Message}"); }
            if (!mgr.TryAddWondercards(data))
                return new(false, null, $"{Path.GetFileName(file)} isn't a valid {game} wonder card (all files must be for the same game).");
        }
        if (mgr.Count() == 0)
            return new(false, null, "None of the selected files were valid wonder cards.");
        mgr.Sort();

        // LGPE only supports separate files; every other game merges into one distribution file.
        bool merge = game is not Games.LGPE;
        var destDir = Path.Combine(destParent, $"Forged_BCAT_{game}");

        try
        {
            CopyDirectory(sourceBcat, destDir);

            var folderDir = Path.Combine(destDir, "directories", mgr.GetDefaultBcatFolderName());
            var filesDir = Path.Combine(folderDir, "files");
            if (Directory.Exists(folderDir))
                DeleteRecursive(folderDir);
            Directory.CreateDirectory(filesDir);

            if (merge)
            {
                var wcdata = mgr.ConcatenateFiles().ToArray();
                var meta = mgr.ForgeMetaInfo(wcdata).ToArray();
                File.WriteAllBytes(Path.Combine(folderDir, "files.meta"), meta);
                File.WriteAllBytes(Path.Combine(filesDir, mgr.GetDefaultBcatFileName()), wcdata);
            }
            else
            {
                var meta = mgr.ForgeMetaInfo().ToArray();
                File.WriteAllBytes(Path.Combine(folderDir, "files.meta"), meta);
                if (!mgr.TrySaveAllWondercards(filesDir))
                    return new(false, null, "Failed to write the wonder card files into the package.");
            }
        }
        catch (Exception ex)
        {
            return new(false, null, $"Forge failed: {ex.Message}");
        }

        return new(true, destDir, null);
    }

    private static void CopyDirectory(string source, string dest)
    {
        Directory.CreateDirectory(dest);
        var dir = new DirectoryInfo(source);
        foreach (var file in dir.GetFiles())
        {
            var target = Path.Combine(dest, file.Name);
            if (!File.Exists(target))
                file.CopyTo(target);
        }
        foreach (var sub in dir.GetDirectories())
            CopyDirectory(sub.FullName, Path.Combine(dest, sub.Name));
    }

    private static void DeleteRecursive(string dir)
    {
        foreach (var file in Directory.GetFiles(dir))
        {
            File.SetAttributes(file, FileAttributes.Normal);
            File.Delete(file);
        }
        foreach (var sub in Directory.GetDirectories(dir))
            DeleteRecursive(sub);
        Directory.Delete(dir, false);
    }
}
