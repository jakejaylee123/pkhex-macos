using AppKit;
using Foundation;
using PKHeX.Core;

namespace PKHeXMac.UI;

/// <summary>
/// An editable, auto-completing combo box backed by (Text, Value) <see cref="ComboItem"/>s.
/// Exposes the selected PKHeX id via <see cref="SelectedValue"/>.
/// </summary>
public sealed class ComboField : NSComboBox
{
    private readonly List<ComboItem> _items;

    public ComboField(IReadOnlyList<ComboItem> items)
    {
        _items = [.. items];
        Completes = true;
        Editable = true;
        Bezeled = true;
        VisibleItems = 12;
        TranslatesAutoresizingMaskIntoConstraints = false;
        foreach (var it in _items)
            Add(new NSString(it.Text));
        WidthAnchor.ConstraintGreaterThanOrEqualTo(160).Active = true;
    }

    public int SelectedId
    {
        get
        {
            var idx = (int)SelectedIndex;
            if (idx >= 0 && idx < _items.Count)
                return _items[idx].Value;

            var text = StringValue;
            foreach (var it in _items)
            {
                if (string.Equals(it.Text, text, StringComparison.OrdinalIgnoreCase))
                    return it.Value;
            }
            return -1;
        }
        set
        {
            var idx = _items.FindIndex(i => i.Value == value);
            if (idx >= 0)
            {
                SelectItem(idx);
                StringValue = _items[idx].Text;
            }
            else
            {
                StringValue = string.Empty;
            }
        }
    }
}
