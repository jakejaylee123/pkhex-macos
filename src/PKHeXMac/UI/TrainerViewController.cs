using AppKit;
using CoreGraphics;
using PKHeX.Core;

namespace PKHeXMac.UI;

/// <summary>Center pane for the "Trainer" sidebar item, styled like macOS System Settings.</summary>
public sealed class TrainerViewController : NSViewController
{
    private readonly EditorState _state;

    private NSTextField _ot = null!;
    private NSTextField _tid = null!;
    private NSTextField _sid = null!;
    private NSTextField _money = null!;
    private NSPopUpButton _gender = null!;
    private NSTextField _game = null!;
    private NSTextField _playtime = null!;

    public TrainerViewController(EditorState state)
    {
        _state = state;
        _state.SaveLoaded += Reload;
    }

    public override void LoadView()
    {
        _ot = Theme.TextField();
        _ot.Changed += (_, _) => Edit(s => s.OT = _ot.StringValue);

        _tid = Theme.IntField(0, 0, 999999, 96);
        _tid.Changed += (_, _) => Edit(s => s.DisplayTID = (uint)_tid.IntValue);

        _sid = Theme.IntField(0, 0, 999999, 96);
        _sid.Changed += (_, _) => Edit(s => s.DisplaySID = (uint)_sid.IntValue);

        _money = Theme.IntField(0, 0, 9999999, 120);
        _money.Changed += (_, _) => Edit(s => s.Money = (uint)_money.IntValue);

        _gender = Theme.PopUp();
        _gender.AddItems(["Male", "Female"]);
        _gender.Activated += (_, _) => Edit(s => s.Gender = (byte)_gender.IndexOfSelectedItem);

        _game = ValueLabel();
        _playtime = ValueLabel();

        var page = Settings.Page(
            Settings.Group("Identity",
                Settings.Row("Trainer Name", _ot),
                Settings.Row("TID", _tid),
                Settings.Row("SID", _sid),
                Settings.Row("Gender", _gender)),
            Settings.Group("Status",
                Settings.Row("Money", _money),
                Settings.Row("Game", _game),
                Settings.Row("Play Time", _playtime)));

        View = Chrome.ScrollPage("Trainer", page);
        Reload();
    }

    private static NSTextField ValueLabel()
    {
        var v = NSTextField.CreateLabel("—");
        v.Font = NSFont.SystemFontOfSize(13);
        v.TextColor = NSColor.SecondaryLabel;
        v.Alignment = NSTextAlignment.Right;
        v.TranslatesAutoresizingMaskIntoConstraints = false;
        return v;
    }

    private bool _loading;

    private void Edit(Action<SaveFile> apply)
    {
        if (_loading || _state.Save is not { } sav)
            return;
        apply(sav);
        _state.MarkDirty();
    }

    private void Reload()
    {
        if (!ViewLoaded)
            return;
        _loading = true;
        if (_state.Save is { } sav)
        {
            _ot.StringValue = sav.OT;
            _tid.IntValue = (int)sav.DisplayTID;
            _sid.IntValue = (int)sav.DisplaySID;
            _money.IntValue = (int)Math.Min(sav.Money, int.MaxValue);
            _gender.SelectItem(Math.Clamp((int)sav.Gender, 0, 1));
            _game.StringValue = GameInfo.GetVersionName(sav.Version);
            _playtime.StringValue = sav.PlayTimeString;
        }
        else
        {
            _ot.StringValue = string.Empty;
            _game.StringValue = "—";
            _playtime.StringValue = "—";
        }
        _loading = false;
    }
}
