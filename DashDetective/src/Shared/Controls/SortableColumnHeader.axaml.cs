using Avalonia;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Layout;
using System.Linq;

namespace DashDetective.Shared.Controls;

/// <summary>
/// A table column header that sorts its table when clicked, showing a direction arrow while it is the
/// active sort. File Explorer and Processes list eleven of these between them; the markup lives here
/// once rather than being copy-pasted per column.
/// </summary>
public partial class SortableColumnHeader : UserControl {
    public static readonly StyledProperty<string?> TextProperty =
        AvaloniaProperty.Register<SortableColumnHeader, string?>(nameof(Text));

    public static readonly StyledProperty<SortColumn?> ColumnProperty =
        AvaloniaProperty.Register<SortableColumnHeader, SortColumn?>(nameof(Column));

    public static readonly StyledProperty<bool> ArrowFirstProperty =
        AvaloniaProperty.Register<SortableColumnHeader, bool>(nameof(ArrowFirst));

    public static readonly StyledProperty<HorizontalAlignment> ContentAlignmentProperty =
        AvaloniaProperty.Register<SortableColumnHeader, HorizontalAlignment>(
            nameof(ContentAlignment), HorizontalAlignment.Left);

    public static readonly StyledProperty<Thickness> ContentInsetProperty =
        AvaloniaProperty.Register<SortableColumnHeader, Thickness>(nameof(ContentInset));

    /// <summary>Feeds the label and arrow to <see cref="AccessibleName"/>.</summary>
    public static readonly IMultiValueConverter NameConverter = new FuncMultiValueConverter<object?, string>(
        values => {
            var parts = values.ToArray();
            return AccessibleName(parts[0] as string, parts[1] as string);
        });

    public SortableColumnHeader() {
        InitializeComponent();
    }

    /// <summary>The column label, already uppercased by the caller.</summary>
    public string? Text {
        get => GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    /// <summary>The column's sort state and command.</summary>
    public SortColumn? Column {
        get => GetValue(ColumnProperty);
        set => SetValue(ColumnProperty, value);
    }

    /// <summary>Puts the arrow before the label instead of after it — what a right-aligned numeric
    /// column wants, so the label stays flush against the column edge its digits line up on.</summary>
    public bool ArrowFirst {
        get => GetValue(ArrowFirstProperty);
        set => SetValue(ArrowFirstProperty, value);
    }

    /// <summary>Where the label sits inside the cell. Set this rather than the control's own
    /// HorizontalAlignment: aligning the control shrinks it to its text, so only the glyphs stay
    /// clickable and the rest of the column stops sorting.</summary>
    public HorizontalAlignment ContentAlignment {
        get => GetValue(ContentAlignmentProperty);
        set => SetValue(ContentAlignmentProperty, value);
    }

    /// <summary>Space between the cell's edge and its label, inside the button. Unlike a Margin on
    /// the control, the whole cell stays clickable and the drag hit-test bounds do not shrink.</summary>
    public Thickness ContentInset {
        get => GetValue(ContentInsetProperty);
        set => SetValue(ContentInsetProperty, value);
    }

    /// <summary>The header's screen-reader name: the label, plus the direction while it is the sort. Read
    /// off the arrow alone, which is empty on an inactive column: the active flag changes before it, so
    /// using both announced the wrong direction first.</summary>
    internal static string AccessibleName(string? label, string? arrow) => arrow switch {
        "↑" => $"{label}, sorted ascending",
        "↓" => $"{label}, sorted descending",
        _ => label ?? "",
    };
}
