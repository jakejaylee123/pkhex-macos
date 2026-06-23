using AppKit;
using CoreGraphics;
using Foundation;

namespace PKHeXMac.UI;

/// <summary>Factory helpers for a consistent, native macOS 26 (Liquid Glass) look.</summary>
public static class Theme
{
    /// <summary>Wraps a content view in a real macOS 26 Liquid Glass surface.</summary>
    public static NSView GlassCard(NSView content, nfloat cornerRadius)
    {
        content.TranslatesAutoresizingMaskIntoConstraints = false;
        var glass = new NSGlassEffectView
        {
            CornerRadius = cornerRadius,
            TranslatesAutoresizingMaskIntoConstraints = false,
            ContentView = content,
        };
        return glass;
    }

    /// <summary>A translucent material panel (used for grid backgrounds behind the glass chrome).</summary>
    public static NSVisualEffectView Material(NSVisualEffectMaterial material = NSVisualEffectMaterial.UnderWindowBackground)
    {
        return new NSVisualEffectView
        {
            Material = material,
            BlendingMode = NSVisualEffectBlendingMode.BehindWindow,
            State = NSVisualEffectState.FollowsWindowActiveState,
            TranslatesAutoresizingMaskIntoConstraints = false,
        };
    }

    public static NSTextField Label(string text, double size = 13, bool secondary = false)
    {
        var l = NSTextField.CreateLabel(text);
        l.Font = NSFont.SystemFontOfSize((nfloat)size);
        if (secondary)
            l.TextColor = NSColor.SecondaryLabel;
        l.TranslatesAutoresizingMaskIntoConstraints = false;
        return l;
    }

    public static NSTextField Title(string text, double size = 20)
    {
        var l = NSTextField.CreateLabel(text);
        l.Font = NSFont.BoldSystemFontOfSize((nfloat)size);
        l.TranslatesAutoresizingMaskIntoConstraints = false;
        return l;
    }

    public static NSTextField TextField(string value = "")
    {
        var t = new SettingsField { StringValue = value };
        t.WidthAnchor.ConstraintGreaterThanOrEqualTo(130).Active = true;
        return t;
    }

    /// <summary>Borderless integer field with min/max clamping via a number formatter.</summary>
    public static NSTextField IntField(int value, int min, int max, double width = 64)
    {
        var fmt = new NSNumberFormatter
        {
            NumberStyle = NSNumberFormatterStyle.None,
            Minimum = min,
            Maximum = max,
            AllowsFloats = false,
        };
        var t = new SettingsField { IntValue = value, Formatter = fmt };
        t.WidthAnchor.ConstraintEqualTo((nfloat)width).Active = true;
        return t;
    }

    /// <summary>A System Settings–style pop-up: borderless (flat text + chevron), with the
    /// rounded hover background / circular chevron drawn by macOS 26 on pointer-over.</summary>
    public static NSPopUpButton PopUp()
        => new(CGRect.Empty, pullsDown: false)
        {
            Bordered = false,
            TranslatesAutoresizingMaskIntoConstraints = false,
        };

    public static NSStackView VStack(double spacing = 10)
        => new()
        {
            Orientation = NSUserInterfaceLayoutOrientation.Vertical,
            Alignment = NSLayoutAttribute.Leading,
            Spacing = (nfloat)spacing,
            TranslatesAutoresizingMaskIntoConstraints = false,
        };

    public static NSStackView HStack(double spacing = 8)
        => new()
        {
            Orientation = NSUserInterfaceLayoutOrientation.Horizontal,
            Alignment = NSLayoutAttribute.CenterY,
            Spacing = (nfloat)spacing,
            TranslatesAutoresizingMaskIntoConstraints = false,
        };

    /// <summary>Pins a child to fill its parent with optional padding.</summary>
    public static void Fill(NSView child, NSView parent, double inset = 0)
    {
        child.TranslatesAutoresizingMaskIntoConstraints = false;
        NSLayoutConstraint.ActivateConstraints(
        [
            child.TopAnchor.ConstraintEqualTo(parent.TopAnchor, (nfloat)inset),
            child.BottomAnchor.ConstraintEqualTo(parent.BottomAnchor, -(nfloat)inset),
            child.LeadingAnchor.ConstraintEqualTo(parent.LeadingAnchor, (nfloat)inset),
            child.TrailingAnchor.ConstraintEqualTo(parent.TrailingAnchor, -(nfloat)inset),
        ]);
    }
}
