using AppKit;
using CoreGraphics;
using Foundation;
using PKHeX.Core;

namespace PKHeXMac.UI;

/// <summary>
/// Center pane for "Mystery Gifts" on Gen 8/9 saves, which have no editable gift album. Instead the
/// user imports a Wonder Card (.wc8 / .wc9 / …); PKHeX extracts the event Pokémon from it, this view
/// shows a preview and a legality verdict, and "Add to Box" injects it into the first open box slot.
/// </summary>
public sealed class GiftInjectViewController : NSViewController
{
    private readonly EditorState _state;
    private NSView _previewHost = null!;
    private PKM? _pk;
    private string _cardTitle = string.Empty;

    public GiftInjectViewController(EditorState state)
    {
        _state = state;
        _state.SaveLoaded += OnSaveLoaded;
    }

    public override void LoadView()
    {
        var intro = WrappingLabel(
            "Import a Wonder Card (.wc8 / .wc9) to extract its event Pokémon, check its legality, " +
            "and add it to your boxes. You can fine-tune the Pokémon afterwards in the inspector.");

        var importButton = GlassButton("Import Wonder Card…", Import);

        _previewHost = new NSView { TranslatesAutoresizingMaskIntoConstraints = false };

        var page = new NSStackView
        {
            Orientation = NSUserInterfaceLayoutOrientation.Vertical,
            Alignment = NSLayoutAttribute.Leading,
            Spacing = 16,
            TranslatesAutoresizingMaskIntoConstraints = false,
        };
        // Second section: forge a BCAT package so the gift can be claimed in-game (the only way to get
        // gifts whose effects aren't stored in the save, e.g. event missions that just give items).
        var divider = new NSBox { BoxType = NSBoxType.NSBoxSeparator, TranslatesAutoresizingMaskIntoConstraints = false };
        var bcatCaption = WrappingLabel(
            "Claim a gift in-game instead: forge a BCAT package from the Wonder Card, restore it to your " +
            "Switch with JKSV, then redeem it via Mystery Gift → Receive via Internet. You'll be asked for " +
            "the Wonder Card file(s), a BCAT folder you already dumped with JKSV (used as the template), and " +
            "where to save the forged package.", secondary: true, size: 12);
        var bcatButton = GlassButton("Forge BCAT package…", ForgeBcat);

        page.AddArrangedSubview(intro);
        page.AddArrangedSubview(importButton);
        page.AddArrangedSubview(_previewHost);
        page.AddArrangedSubview(divider);
        page.AddArrangedSubview(bcatCaption);
        page.AddArrangedSubview(bcatButton);
        foreach (var v in new NSView[] { intro, _previewHost, divider, bcatCaption })
        {
            v.LeadingAnchor.ConstraintEqualTo(page.LeadingAnchor).Active = true;
            v.TrailingAnchor.ConstraintEqualTo(page.TrailingAnchor).Active = true;
        }
        divider.HeightAnchor.ConstraintEqualTo(1).Active = true;

        View = Chrome.ScrollPage("Mystery Gifts", page);
        ShowPreview();
    }

    private void OnSaveLoaded()
    {
        _pk = null;
        _cardTitle = string.Empty;
        ShowPreview();
    }

    private void Import()
    {
        if (_state.Save is not { } sav)
            return;
        if (GiftFiles.Prompt("Import Wonder Card") is not { } path)
            return;

        DataMysteryGift? gift;
        try
        {
            var data = File.ReadAllBytes(path);
            gift = MysteryGift.GetMysteryGift(data, Path.GetExtension(path.AsSpan()));
        }
        catch (Exception ex)
        {
            Alert("Could not read Wonder Card", ex.Message);
            return;
        }

        if (gift is null)
        {
            Alert("Unsupported Wonder Card", "This file was not recognized as a Wonder Card.");
            return;
        }

        if (!gift.IsEntity)
        {
            Alert("Not a Pokémon gift", "This Wonder Card grants an item, not a Pokémon, so it can't be added to a box.");
            return;
        }

        PKM pk;
        try
        {
            pk = gift.ConvertToPKM(sav);

            // Coerce to the save's entity format (e.g. transferring a card from another game) if needed.
            if (pk.GetType() != sav.PKMType)
            {
                var converted = EntityConverter.ConvertToType(pk, sav.PKMType, out _);
                if (converted is null)
                {
                    Alert("Incompatible Wonder Card", "This Wonder Card is for a different game and can't be added to this save.");
                    return;
                }
                pk = converted;
            }
        }
        catch (Exception ex)
        {
            Alert("Could not extract the Pokémon", ex.Message);
            return;
        }

        _pk = pk;
        _cardTitle = gift.CardTitle;
        ShowPreview();
    }

    // Three-step flow: pick the Wonder Card file(s), the dumped BCAT template folder, and a destination.
    private void ForgeBcat()
    {
        var cards = GiftFiles.PromptMany("Select Wonder Card file(s) to forge");
        if (cards.Length == 0)
            return;

        if (BcatForge.DetectGame(cards[0]) is not { } game)
        {
            Alert("Unrecognized Wonder Card", $"{Path.GetFileName(cards[0])} isn't a recognized Wonder Card file.");
            return;
        }

        if (PromptDirectory($"Select your JKSV-dumped BCAT folder (template for {game})", "Use This BCAT", canCreate: false) is not { } source)
            return;
        if (!BcatForge.IsValidBcatSource(source))
        {
            Alert("Not a dumped BCAT folder",
                "That folder doesn't look like a BCAT dump. It must contain directories/, directories.meta, etag.bin, " +
                "list.msgpack, na_required and passphrase.bin. Dump your game's BCAT with JKSV first.");
            return;
        }

        if (PromptDirectory("Choose where to save the forged BCAT package", "Save Here", canCreate: true) is not { } dest)
            return;

        var result = BcatForge.Forge(cards, source, dest);
        if (!result.Ok)
        {
            Alert("Couldn't forge the BCAT package", result.Error ?? "Unknown error.");
            return;
        }

        var alert = new NSAlert
        {
            AlertStyle = NSAlertStyle.Informational,
            MessageText = "BCAT package forged",
            InformativeText =
                $"Saved to:\n{result.OutputDir}\n\nRestore this folder to your Switch with JKSV, then in-game open " +
                "Mystery Gift → Receive via Internet to claim the gift. Restore your original BCAT when you're done.",
        };
        alert.AddButton("Reveal in Finder");
        alert.AddButton("Done");
        if (alert.RunModal() == (nint)NSAlertButtonReturn.First && result.OutputDir is { } dir)
            NSWorkspace.SharedWorkspace.ActivateFileViewer([NSUrl.FromFilename(dir)]);
    }

    private static string? PromptDirectory(string title, string prompt, bool canCreate)
    {
        var panel = NSOpenPanel.OpenPanel;
        panel.CanChooseFiles = false;
        panel.CanChooseDirectories = true;
        panel.AllowsMultipleSelection = false;
        panel.CanCreateDirectories = canCreate;
        panel.Title = title;
        panel.Prompt = prompt;
        if (panel.RunModal() != 1 || panel.Url?.Path is not { } path)
            return null;
        return path;
    }

    private void AddToBox()
    {
        if (_pk is not { } pk)
            return;

        if (_state.InjectIntoBox(pk) is not { } at)
        {
            Alert("Boxes are full", "There's no open box slot to place this Pokémon. Free a slot and try again.");
            return;
        }

        // Jump to the box it landed in and select it so the inspector opens on the new Pokémon.
        _state.Navigate(NavSection.Box, at.Box);
        _state.SelectSlot(at.Slot);
    }

    private void ShowPreview()
    {
        if (_previewHost is null)
            return;
        foreach (var v in _previewHost.Subviews)
            v.RemoveFromSuperview();

        if (_pk is not { } pk)
        {
            var hint = Theme.Label("No Wonder Card loaded yet.", 13, secondary: true);
            _previewHost.AddSubview(hint);
            NSLayoutConstraint.ActivateConstraints(
            [
                hint.LeadingAnchor.ConstraintEqualTo(_previewHost.LeadingAnchor),
                hint.TopAnchor.ConstraintEqualTo(_previewHost.TopAnchor, 4),
                hint.BottomAnchor.ConstraintEqualTo(_previewHost.BottomAnchor),
            ]);
            return;
        }

        var preview = BuildPreview(pk);
        _previewHost.AddSubview(preview);
        Theme.Fill(preview, _previewHost);
    }

    private NSView BuildPreview(PKM pk)
    {
        // Hero: sprite + name.
        var hero = Theme.HStack(12);
        if (SpriteProvider.ForEntity(pk) is { } sprite)
        {
            var image = new NSImageView { Image = sprite, ImageScaling = NSImageScale.ProportionallyUpOrDown, TranslatesAutoresizingMaskIntoConstraints = false };
            image.WidthAnchor.ConstraintEqualTo(68).Active = true;
            image.HeightAnchor.ConstraintEqualTo(56).Active = true;
            hero.AddArrangedSubview(image);
        }
        var nameStack = Theme.VStack(2);
        nameStack.AddArrangedSubview(Theme.Title(Db.Species(pk.Species) + (pk.IsShiny ? "  ★" : string.Empty), 20));
        if (!string.IsNullOrWhiteSpace(_cardTitle))
            nameStack.AddArrangedSubview(Theme.Label(_cardTitle, 12, secondary: true));
        hero.AddArrangedSubview(nameStack);

        // Details.
        var rows = new List<NSView>
        {
            Settings.ValueRow("Level", pk.CurrentLevel.ToString()),
            Settings.ValueRow("Nature", Db.Nature((int)pk.Nature)),
            Settings.ValueRow("Ability", Db.Ability(pk.Ability)),
            Settings.ValueRow("Held Item", pk.HeldItem > 0 ? Db.Item(pk.HeldItem) : "—"),
        };
        if (pk is ITeraType tera)
            rows.Add(Settings.ValueRow("Tera Type", GameInfo.Strings.Types[(int)tera.TeraType]));
        rows.Add(Settings.ValueRow("Shiny", pk.IsShiny ? "Yes" : "No"));
        rows.Add(Settings.ValueRow("Moves", MovesText(pk)));
        var details = Settings.Group("Pokémon", rows.ToArray());

        // Legality verdict + report.
        var la = new LegalityAnalysis(pk);
        var legality = BuildLegality(la);

        var add = GlassButton("Add to Box", AddToBox);

        var stack = new NSStackView
        {
            Orientation = NSUserInterfaceLayoutOrientation.Vertical,
            Alignment = NSLayoutAttribute.Leading,
            Spacing = 16,
            TranslatesAutoresizingMaskIntoConstraints = false,
        };
        stack.AddArrangedSubview(hero);
        stack.AddArrangedSubview(details);
        stack.AddArrangedSubview(legality);
        stack.AddArrangedSubview(add);
        details.LeadingAnchor.ConstraintEqualTo(stack.LeadingAnchor).Active = true;
        details.TrailingAnchor.ConstraintEqualTo(stack.TrailingAnchor).Active = true;
        legality.LeadingAnchor.ConstraintEqualTo(stack.LeadingAnchor).Active = true;
        legality.TrailingAnchor.ConstraintEqualTo(stack.TrailingAnchor).Active = true;
        return stack;
    }

    private static NSView BuildLegality(LegalityAnalysis la)
    {
        var valid = la.Valid;
        var icon = new NSImageView
        {
            Image = NSImage.GetSystemSymbol(valid ? "checkmark.seal.fill" : "exclamationmark.triangle.fill", null),
            ContentTintColor = valid ? NSColor.SystemGreen : NSColor.SystemOrange,
            TranslatesAutoresizingMaskIntoConstraints = false,
        };
        icon.WidthAnchor.ConstraintEqualTo(18).Active = true;

        var heading = Theme.Label(valid ? "Legal" : "Not legal", 13);
        var headRow = Theme.HStack(8);
        headRow.AddArrangedSubview(icon);
        headRow.AddArrangedSubview(heading);

        var stack = Theme.VStack(6);
        stack.AddArrangedSubview(headRow);
        if (!valid)
        {
            var report = la.Report();
            if (!string.IsNullOrWhiteSpace(report))
            {
                var reportLabel = WrappingLabel(report, secondary: true, size: 12);
                stack.AddArrangedSubview(reportLabel);
                // Force full-width so the multi-line report actually wraps (the VStack won't stretch it).
                reportLabel.TrailingAnchor.ConstraintEqualTo(stack.TrailingAnchor).Active = true;
            }
        }
        // Group builds the rounded card; pass the content as a single row (don't wrap in Card here).
        return Settings.Group("Legality", WrapRow(stack));
    }

    // Wrap arbitrary content as a single card row with the standard insets.
    private static NSView WrapRow(NSView content)
    {
        var row = new NSView { TranslatesAutoresizingMaskIntoConstraints = false };
        content.TranslatesAutoresizingMaskIntoConstraints = false;
        row.AddSubview(content);
        NSLayoutConstraint.ActivateConstraints(
        [
            content.LeadingAnchor.ConstraintEqualTo(row.LeadingAnchor, Settings.RowLeading),
            content.TrailingAnchor.ConstraintEqualTo(row.TrailingAnchor, -Settings.RowTrailing),
            content.TopAnchor.ConstraintEqualTo(row.TopAnchor, 12),
            content.BottomAnchor.ConstraintEqualTo(row.BottomAnchor, -12),
        ]);
        return row;
    }

    private static string MovesText(PKM pk)
    {
        var moves = new[] { pk.Move1, pk.Move2, pk.Move3, pk.Move4 };
        var names = moves.Where(m => m != 0).Select(m => Db.Move(m));
        var text = string.Join(", ", names);
        return string.IsNullOrEmpty(text) ? "—" : text;
    }

    private static NSTextField WrappingLabel(string text, bool secondary = false, double size = 13)
    {
        var l = NSTextField.CreateLabel(text);
        l.Font = NSFont.SystemFontOfSize((nfloat)size);
        l.LineBreakMode = NSLineBreakMode.ByWordWrapping;
        l.Cell.Wraps = true;
        l.Cell.Scrollable = false;
        if (secondary)
            l.TextColor = NSColor.SecondaryLabel;
        l.TranslatesAutoresizingMaskIntoConstraints = false;
        return l;
    }

    private static NSButton GlassButton(string title, Action handler)
    {
        var b = NSButton.CreateButton(title, handler);
        b.BezelStyle = NSBezelStyle.Glass;
        b.TranslatesAutoresizingMaskIntoConstraints = false;
        return b;
    }

    private static void Alert(string message, string detail)
    {
        var alert = new NSAlert
        {
            AlertStyle = NSAlertStyle.Warning,
            MessageText = message,
            InformativeText = detail,
        };
        alert.RunModal();
    }
}
