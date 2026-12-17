using System;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace DaysCounter2.Utils;

internal static class HomeControls
{
    internal static Button AddClearButton(TextBox search, int size)
    {
        var button = new Button
        {
            Content = new PathIcon
            {
                Width = 12, Height = 12,
                Data = Geometry.Parse("M0,1.5 L1.5,0 6,4.5 10.5,0 12,1.5 7.5,6 12,10.5 10.5,12 6,7.5 1.5,12 0,10.5 4.5,6 Z")
            },
            Background = Brushes.Transparent, BorderThickness = new Thickness(0), Padding = new Thickness(0),
            VerticalContentAlignment = VerticalAlignment.Center, HorizontalContentAlignment = HorizontalAlignment.Center,
            Width = size, Height = size, IsVisible = !string.IsNullOrEmpty(search.Text)
        };
        AutomationProperties.SetName(button, HomeText.Get("clearSearch"));
        button.Click += (_, _) =>
        {
            search.Clear();
            search.Focus();
        };
        search.InnerRightContent = button;
        search.TextChanged += (_, _) => button.IsVisible = !string.IsNullOrEmpty(search.Text);
        return button;
    }

    internal static StackPanel WorkspaceOptions(WorkspaceManager manager, Action<Workspace> select, int minHeight)
    {
        var options = new StackPanel { Spacing = 2 };
        foreach (var workspace in manager.Choices)
        {
            bool current = workspace == manager.Current;
            var label = new TextBlock
            {
                Text = workspace.Name, TextWrapping = TextWrapping.Wrap,
                FontWeight = current ? FontWeight.SemiBold : FontWeight.Normal,
                VerticalAlignment = VerticalAlignment.Center
            };
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,20"), ColumnSpacing = 8 };
            row.Children.Add(label);
            if (current)
            {
                var mark = new PathIcon
                {
                    Width = 15, Height = 12, Data = Geometry.Parse("M0,6 L2,4 6,8 14,0 16,2 6,12 Z")
                };
                Grid.SetColumn(mark, 1);
                row.Children.Add(mark);
            }
            var option = new Button
            {
                Content = row, MinHeight = minHeight,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                VerticalContentAlignment = VerticalAlignment.Center,
                Background = Brushes.Transparent, BorderThickness = new Thickness(0)
            };
            AutomationProperties.SetName(option, workspace.Name);
            option.Click += (_, _) => select(workspace);
            options.Children.Add(option);
        }
        return options;
    }
}
