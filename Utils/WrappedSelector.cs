using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;

namespace DaysCounter2.Utils;

internal static class WrappedSelector
{
    internal static void Configure<T>(ComboBox box, Func<T, TextBlock> show)
    {
        var template = new FuncDataTemplate<T>((item, _) =>
        {
            // Both the popup and the current selection can lose their data
            // while Avalonia recycles a row or replaces the items source.
            if (item is null) return null;
            var label = show(item);
            label.TextWrapping = TextWrapping.Wrap;
            return label;
        });
        box.ItemTemplate = box.SelectionBoxItemTemplate = template;
        box.TemplateApplied += (_, args) =>
        {
            if (args.NameScope.Find<Popup>("PART_Popup") is { } popup)
                popup.Bind(Layoutable.MaxWidthProperty, new Binding("Bounds.Width") { Source = box });
        };
    }
}
