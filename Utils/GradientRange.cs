using Avalonia.Controls;

namespace DaysCounter2.Utils;

internal sealed class GradientRange
{
    private readonly NumericUpDown low;
    private readonly NumericUpDown high;
    private bool editingHigh;

    internal GradientRange(NumericUpDown low, NumericUpDown high)
    {
        this.low = low;
        this.high = high;
        low.ValueChanged += Changed;
        high.ValueChanged += Changed;
        low.LostFocus += (_, _) => Commit();
        high.LostFocus += (_, _) => Commit();
    }

    private void Changed(object? sender, NumericUpDownValueChangedEventArgs args)
    {
        // A partial upper bound (e.g. "5" while typing "523") must not lower the other field.
        editingHigh = sender == high;
        if (!(editingHigh ? high : low).IsKeyboardFocusWithin) Commit();
    }

    internal void Commit()
    {
        if (low.Value > high.Value)
        {
            if (editingHigh) low.Value = high.Value;
            else high.Value = low.Value;
        }
    }
}
