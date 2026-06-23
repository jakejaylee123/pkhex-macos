using AppKit;
using CoreGraphics;

namespace PKHeXMac.UI;

/// <summary>
/// A System Settings–style editable text field: borderless plain text by default, with a subtle
/// rounded background on hover (the same affordance as the borderless pop-ups) so it reads as
/// interactive. While being edited the field editor shows the caret on top of that background.
/// </summary>
public sealed class SettingsField : NSTextField
{
    private bool _hover;
    private NSTrackingArea? _tracking;

    public SettingsField()
    {
        Bordered = false;
        Bezeled = false;
        DrawsBackground = false;
        Editable = true;
        Selectable = true;
        Alignment = NSTextAlignment.Right;
        Font = NSFont.SystemFontOfSize(13);
        FocusRingType = NSFocusRingType.None;
        WantsLayer = true;
        TranslatesAutoresizingMaskIntoConstraints = false;
    }

    public override bool WantsUpdateLayer => true;

    public override void UpdateLayer()
    {
        Layer!.CornerRadius = 6;
        var active = Enabled && Editable && (_hover || CurrentEditor is not null);
        Layer.BackgroundColor = active ? NSColor.QuaternaryLabel.CGColor : NSColor.Clear.CGColor;
    }

    public override void UpdateTrackingAreas()
    {
        base.UpdateTrackingAreas();
        if (_tracking is not null)
            RemoveTrackingArea(_tracking);
        _tracking = new NSTrackingArea(
            Bounds,
            NSTrackingAreaOptions.MouseEnteredAndExited | NSTrackingAreaOptions.ActiveInKeyWindow | NSTrackingAreaOptions.InVisibleRect,
            this,
            null);
        AddTrackingArea(_tracking);
    }

    public override void MouseEntered(NSEvent theEvent)
    {
        _hover = true;
        NeedsDisplay = true;
    }

    public override void MouseExited(NSEvent theEvent)
    {
        _hover = false;
        NeedsDisplay = true;
    }

    public override bool BecomeFirstResponder()
    {
        var result = base.BecomeFirstResponder();
        NeedsDisplay = true;
        return result;
    }
}
