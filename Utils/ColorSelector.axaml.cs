using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;

namespace DaysCounter2;

public partial class ColorSelector : Window
{
    public Color? selectedColor;

    public ColorSelector(Color initialColor)
    {
        InitializeComponent();
        if (Utils.DisplayNumbers.InputConverter(Lang.Resources.Culture, "0") is { } converter)
        {
            // Localize only decimal channels. The hex code is a separate TextBox.
            ColorPicker.Styles.Add(new Style(x => x.OfType<NumericUpDown>())
            {
                Setters = { new Setter(NumericUpDown.TextConverterProperty, converter) }
            });
        }
        ColorPicker.Color = initialColor;
    }

    private void Button_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        selectedColor = ColorPicker.Color;
        Close();
    }

    public static Color Interpolate(Color start, Color end, double fraction) =>
        Utils.EventPresentation.Interpolate(start, end, fraction);

    public static Color Overlay(Color foreground, Color background) =>
        Utils.EventPresentation.Overlay(foreground, background);
}
