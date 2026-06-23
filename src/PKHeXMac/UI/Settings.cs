using AppKit;
using CoreGraphics;
using Foundation;

namespace PKHeXMac.UI;

/// <summary>
/// Builders for macOS System Settings–style grouped "inset" forms: bold section headers above
/// rounded cards of label-left / control-right rows separated by hairlines.
/// </summary>
public static class Settings
{
    public static readonly nfloat RowHeight = 42;
    public static readonly nfloat CardCornerRadius = 12;
    public static readonly nfloat RowLeading = 16;
    public static readonly nfloat RowTrailing = 14;

    /// <summary>A vertical stack of groups with the standard inter-group spacing.</summary>
    public static NSStackView Page(params NSView[] groups)
    {
        var page = VStack(20);
        foreach (var g in groups)
        {
            page.AddArrangedSubview(g);
            g.LeadingAnchor.ConstraintEqualTo(page.LeadingAnchor).Active = true;
            g.TrailingAnchor.ConstraintEqualTo(page.TrailingAnchor).Active = true;
        }
        return page;
    }

    /// <summary>A section: optional bold header above a card of rows.</summary>
    public static NSView Group(string? header, params NSView[] rows)
    {
        var stack = VStack(6);
        if (!string.IsNullOrEmpty(header))
        {
            var h = NSTextField.CreateLabel(header);
            h.Font = NSFont.SystemFontOfSize(14, NSFontWeight.Semibold);
            h.TranslatesAutoresizingMaskIntoConstraints = false;
            stack.AddArrangedSubview(h);
            h.LeadingAnchor.ConstraintEqualTo(stack.LeadingAnchor, 6).Active = true;
        }

        var card = Card(rows);
        stack.AddArrangedSubview(card);
        card.LeadingAnchor.ConstraintEqualTo(stack.LeadingAnchor).Active = true;
        card.TrailingAnchor.ConstraintEqualTo(stack.TrailingAnchor).Active = true;
        return stack;
    }

    /// <summary>A rounded card holding the given rows, hairline-separated.</summary>
    public static NSView Card(params NSView[] rows)
    {
        var card = new CardView { WantsLayer = true, TranslatesAutoresizingMaskIntoConstraints = false };

        NSView? prev = null;
        foreach (var row in rows)
        {
            row.TranslatesAutoresizingMaskIntoConstraints = false;
            card.AddSubview(row);
            row.LeadingAnchor.ConstraintEqualTo(card.LeadingAnchor).Active = true;
            row.TrailingAnchor.ConstraintEqualTo(card.TrailingAnchor).Active = true;

            if (prev is null)
            {
                row.TopAnchor.ConstraintEqualTo(card.TopAnchor).Active = true;
            }
            else
            {
                var sep = Separator();
                card.AddSubview(sep);
                sep.LeadingAnchor.ConstraintEqualTo(card.LeadingAnchor, RowLeading).Active = true;
                sep.TrailingAnchor.ConstraintEqualTo(card.TrailingAnchor).Active = true;
                sep.TopAnchor.ConstraintEqualTo(prev.BottomAnchor).Active = true;
                sep.HeightAnchor.ConstraintEqualTo(1).Active = true;
                row.TopAnchor.ConstraintEqualTo(sep.BottomAnchor).Active = true;
            }
            prev = row;
        }
        prev?.BottomAnchor.ConstraintEqualTo(card.BottomAnchor).Active = true;
        return card;
    }

    /// <summary>A row: a left label and a right-aligned control.</summary>
    public static NSView Row(string label, NSView control)
    {
        var row = new NSView { TranslatesAutoresizingMaskIntoConstraints = false };
        var l = NSTextField.CreateLabel(label);
        l.Font = NSFont.SystemFontOfSize(13);
        l.TranslatesAutoresizingMaskIntoConstraints = false;
        l.SetContentCompressionResistancePriority(700, NSLayoutConstraintOrientation.Horizontal);
        control.TranslatesAutoresizingMaskIntoConstraints = false;

        row.AddSubview(l);
        row.AddSubview(control);

        NSLayoutConstraint.ActivateConstraints(
        [
            row.HeightAnchor.ConstraintGreaterThanOrEqualTo(RowHeight),
            l.LeadingAnchor.ConstraintEqualTo(row.LeadingAnchor, RowLeading),
            l.CenterYAnchor.ConstraintEqualTo(row.CenterYAnchor),
            control.TrailingAnchor.ConstraintEqualTo(row.TrailingAnchor, -RowTrailing),
            control.CenterYAnchor.ConstraintEqualTo(row.CenterYAnchor),
            control.LeadingAnchor.ConstraintGreaterThanOrEqualTo(l.TrailingAnchor, 12),
            control.TopAnchor.ConstraintGreaterThanOrEqualTo(row.TopAnchor, 6),
            control.BottomAnchor.ConstraintLessThanOrEqualTo(row.BottomAnchor, -6),
        ]);
        return row;
    }

    /// <summary>A read-only "label : value" row (secondary value text).</summary>
    public static NSView ValueRow(string label, string value)
    {
        var v = NSTextField.CreateLabel(value);
        v.Font = NSFont.SystemFontOfSize(13);
        v.TextColor = NSColor.SecondaryLabel;
        v.Alignment = NSTextAlignment.Right;
        return Row(label, v);
    }

    public static NSView Separator()
    {
        var v = new SeparatorView { WantsLayer = true, TranslatesAutoresizingMaskIntoConstraints = false };
        return v;
    }

    private static NSStackView VStack(nfloat spacing) => new()
    {
        Orientation = NSUserInterfaceLayoutOrientation.Vertical,
        Alignment = NSLayoutAttribute.Leading,
        Spacing = spacing,
        TranslatesAutoresizingMaskIntoConstraints = false,
    };

    /// <summary>Rounded card background that tracks the current appearance (light/dark).</summary>
    private sealed class CardView : NSView
    {
        public override bool WantsUpdateLayer => true;
        public override void UpdateLayer()
        {
            Layer!.CornerRadius = CardCornerRadius;
            Layer.BackgroundColor = NSColor.ControlBackground.CGColor;
        }
    }

    private sealed class SeparatorView : NSView
    {
        public override bool WantsUpdateLayer => true;
        public override void UpdateLayer() => Layer!.BackgroundColor = NSColor.Separator.CGColor;
    }
}
