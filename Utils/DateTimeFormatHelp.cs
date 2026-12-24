using System;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;

namespace DaysCounter2.Utils;

internal static class DateTimeFormatHelp
{
    private static readonly IBrush HeadingFill = new SolidColorBrush(Color.FromArgb(35, 128, 128, 128));
    private static readonly IBrush Rule = new SolidColorBrush(Color.FromArgb(85, 128, 128, 128));

    internal static Control Create(CultureInfo culture, ComboBox calendar, bool mobile)
    {
        var content = new StackPanel { Spacing = 18 };
        // Mixed Latin fields and Arabic text can fail during line wrapping when
        // the selected font lacks Arabic glyphs. Keep it if it covers the script.
        if (culture.TwoLetterISOLanguageName is "ar" or "fa")
        {
            content.AttachedToVisualTree += (_, _) =>
            {
                var fonts = FontManager.Current;
                var typeface = new Typeface(TextElement.GetFontFamily(content));
                if (fonts.TryGetGlyphTypeface(typeface, out var glyphs) && glyphs.TryGetGlyph('م', out _)) return;
                if (fonts.TryMatchCharacter('م', FontStyle.Normal, FontWeight.Normal,
                    FontStretch.Normal, null, culture, out var fallback))
                    TextElement.SetFontFamily(content, fallback.FontFamily);
            };
        }

        // Keep one instant across calendar changes, even if the dialog stays open past midnight.
        var sample = DateTime.Now;
        var guide = SelectedGuide();
        bool compact = mobile;
        DateTimeFormatGuide SelectedGuide() => new(culture, DisplayCalendars.FromIndex(calendar.SelectedIndex), sample);

        void Render()
        {
            content.Children.Clear();
            var reference = Label(guide.Reference, true);
            reference.FlowDirection = FlowDirection.LeftToRight;
            content.Children.Add(new WrapPanel
            {
                ItemSpacing = 12, LineSpacing = 4,
                Children = { Label(guide.Text("reference")), reference }
            });
            foreach (var section in guide.Sections)
            {
                var group = new StackPanel { Spacing = 8 };
                group.Children.Add(Label(section.Title, true));
                group.Children.Add(Label(section.Note));
                group.Children.Add(Table(guide, section, compact));
                if (section == guide.Sections[0])
                    group.Children.Add(Label(guide.Text("specialNote")));
                content.Children.Add(group);
            }
        }

        calendar.SelectionChanged += (_, _) =>
        {
            if (calendar.SelectedIndex < 0) return;
            guide = SelectedGuide();
            Render();
        };
        content.SizeChanged += (_, e) =>
        {
            // Reflow only at the breakpoint. Long translations and large system
            // fonts must not force a second, horizontal scroll direction.
            bool narrow = e.NewSize.Width < Math.Max(600, 35 * TextElement.GetFontSize(content));
            if (narrow == compact) return;
            compact = narrow;
            Render();
        };
        Render();
        return content;
    }

    private static TextBlock Label(string text, bool bold = false) => new()
    {
        Text = text, TextWrapping = TextWrapping.Wrap,
        FontWeight = bold ? FontWeight.SemiBold : FontWeight.Normal
    };

    private static SelectableTextBlock Value(string text) => new()
    {
        Text = text, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center
    };

    private static Grid Table(DateTimeFormatGuide guide, DateTimeFormatGuide.Section section, bool compact)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions(compact ? "*" : "1.55*,2.1*,2.35*") };
        int row = -1;
        void Cell(Control cell, int column)
        {
            cell.Margin = compact ? new Thickness(4, 10) : new Thickness(12, 8);
            cell.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetRow(cell, row);
            Grid.SetColumn(cell, column);
            grid.Children.Add(cell);
        }
        void Line(bool heading)
        {
            row++;
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            var line = new Border
            {
                Background = heading ? HeadingFill : null,
                BorderBrush = Rule, BorderThickness = new Thickness(0, 0, 0, 1)
            };
            Grid.SetRow(line, row);
            Grid.SetColumnSpan(line, grid.ColumnDefinitions.Count);
            grid.Children.Add(line);
        }

        if (!compact)
        {
            Line(true);
            Cell(Label(guide.Text("specifier"), true), 0);
            Cell(Label(guide.Text("description"), true), 1);
            Cell(Label(guide.Text("example"), true), 2);
        }

        foreach (var entry in section.Rows)
        {
            Line(false);
            var tokens = new WrapPanel { FlowDirection = FlowDirection.LeftToRight, ItemSpacing = 8 };
            void Token(string pattern)
            {
                var code = Value(pattern);
                code.FontWeight = FontWeight.SemiBold;
                tokens.Children.Add(code);
            }
            Token(entry.Pattern);
            foreach (string alias in entry.Aliases)
            {
                tokens.Children.Add(new TextBlock { Text = "/", Opacity = 0.55 });
                Token(alias);
            }
            var description = Label(entry.Description);
            var example = Value(entry.Example.Length == 0 ? guide.Text("empty") : entry.Example);
            if (entry.Example.Length == 0) example.Opacity = 0.68;
            if (compact)
            {
                description.Opacity = 0.8;
                Cell(new StackPanel { Spacing = 4, Children = { tokens, description, example } }, 0);
            }
            else
            {
                Cell(tokens, 0);
                Cell(description, 1);
                Cell(example, 2);
            }
        }
        return grid;
    }
}
