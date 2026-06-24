using PKHeX.Core;

namespace PKHeXMac;

/// <summary>
/// Headless utility commands (also handy for tests):
///   --make-blank &lt;GameVersion&gt; &lt;path&gt;   create a fresh blank save (e.g. SV, USUM, SWSH)
///   --selftest   &lt;path&gt;                   load → edit slot 0 → save → reload → verify
/// </summary>
internal static class Cli
{
    public static bool IsCommand(string[] args)
        => args.Length > 0 && args[0] is "--make-blank" or "--selftest";

    public static int Run(string[] args)
    {
        try
        {
            return args[0] switch
            {
                "--make-blank" => MakeBlank(args),
                "--selftest" => SelfTest(args),
                _ => Fail("unknown command"),
            };
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex);
            return 1;
        }
    }

    private static int MakeBlank(string[] args)
    {
        var version = Enum.Parse<GameVersion>(args.Length > 1 ? args[1] : "SV", ignoreCase: true);
        var path = args.Length > 2 ? args[2] : "blank.sav";
        var sav = BlankSaveFile.Get(version, "TESTER");
        File.WriteAllBytes(path, sav.Write().ToArray());
        Console.Error.WriteLine($"[make-blank] {version} -> {path} ({new FileInfo(path).Length} bytes)");
        return 0;
    }

    private static int SelfTest(string[] args)
    {
        var path = args[1];
        var state = new EditorState();
        state.Load(path);
        var sav = state.Save!;
        Console.Error.WriteLine($"[selftest] loaded {sav.GetType().Name}  OT={sav.OT}  boxes={sav.BoxCount}  slotsPerBox={sav.BoxSlotCount}");

        state.Navigate(NavSection.Box, 0);

        var pk = sav.BlankPKM;
        pk.Species = 25; // Pikachu
        pk.CurrentLevel = 50;
        pk.SetShiny();
        pk.Nature = Nature.Timid;
        pk.IV_HP = pk.IV_ATK = pk.IV_DEF = pk.IV_SPA = pk.IV_SPD = pk.IV_SPE = 31;
        pk.EV_SPA = 252; pk.EV_SPE = 252; pk.EV_HP = 6;
        pk.Move1 = 85;  // Thunderbolt
        pk.HealPP();
        state.CommitGridSlot(pk, 0);

        // Items: drop a legal item into the first pouch's first empty slot.
        ushort itemId = 0;
        if (state.Save!.Inventory.Pouches.Count > 0)
        {
            var bag = state.Save.Inventory;
            var pouch = bag.Pouches[0];
            var legal = pouch.GetAllItems();
            if (legal.Length > 0)
            {
                itemId = legal[0];
                var emptySlot = pouch.FindIndexFirstEmptySlot();
                if (emptySlot >= 0)
                {
                    pouch.Items[emptySlot].Index = itemId;
                    pouch.Items[emptySlot].Count = 5;
                    bag.CopyTo(state.Save);
                }
            }
        }

        var outPath = path + ".out";
        state.SaveTo(outPath);
        Console.Error.WriteLine($"[selftest] saved -> {outPath} (dirty now {state.IsDirty})");

        var reload = new EditorState();
        reload.Load(outPath);
        var got = reload.Save!.GetBoxSlotAtIndex(0, 0);
        Console.Error.WriteLine($"[selftest] reloaded slot0: species={got.Species} ({Db.Species(got.Species)}) " +
                                $"level={got.CurrentLevel} shiny={got.IsShiny} move1={Db.Move(got.Move1)} " +
                                $"ivSpe={got.IV_SPE} evSpa={got.EV_SPA} entityChecksumValid={got.ChecksumValid}");

        if (itemId != 0 && reload.Save!.Inventory.Pouches.Count > 0)
        {
            var pouch = reload.Save.Inventory.Pouches[0];
            var match = pouch.Items.Any(it => it.Index == itemId && it.Count == 5);
            Console.Error.WriteLine($"[selftest] items: pouch0={pouch.Type} added item={Db.Item(itemId)} x5 persisted={match}");
        }

        if (reload.Save is IMysteryGiftStorageProvider provider)
        {
            var store = provider.MysteryGiftStorage;
            var g0 = store.GetMysteryGift(0);
            Console.Error.WriteLine($"[selftest] mystery gifts: max={store.GiftCountMax} slot0Empty={g0.IsEmpty} title='{g0.CardTitle}' used={g0.GiftUsed}");
        }
        else
        {
            Console.Error.WriteLine("[selftest] mystery gifts: not supported by this save");
        }

        var ok = got.Species == 25 && got.CurrentLevel == 50 && got.IsShiny
                 && got.Move1 == 85 && got.IV_SPE == 31 && got.EV_SPA == 252 && got.ChecksumValid;
        Console.Error.WriteLine($"[selftest] RESULT={(ok ? "PASS" : "FAIL")}");
        return ok ? 0 : 1;
    }

    private static int Fail(string message)
    {
        Console.Error.WriteLine(message);
        return 2;
    }
}
