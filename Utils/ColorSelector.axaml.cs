using System;
using Avalonia.Controls;
using Avalonia.Media;

namespace DaysCounter2;

public partial class ColorSelector : Window
{
    public Color? selectedColor;

    public ColorSelector(Color initialColor)
    {
        InitializeComponent();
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
