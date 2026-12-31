using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

/// <summary>A small question with OK and Cancel over the launcher (HostPlatform.Ask). Enter is OK; Esc and closing it are Cancel.</summary>
internal static class AskWindow
{
    public static Task<bool> Show(object? owner, string title, string question)
    {
        if (TopLevel.GetTopLevel(owner as Visual) is not Window parent) return Task.FromResult(false);
        var ok = new Button { Name = "ask.ok", Content = "OK", IsDefault = true };
        var cancel = new Button { Name = "ask.cancel", Content = "Cancel", IsCancel = true };
        var window = new Window
        {
            Title = title, Width = 440, SizeToContent = SizeToContent.Height, CanResize = false, ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = new StackPanel
            {
                Margin = new Thickness(20), Spacing = 18,
                Children =
                {
                    new TextBlock { Text = question, TextWrapping = TextWrapping.Wrap },
                    new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Right, Children = { ok, cancel } },
                },
            },
        };
        ok.Click += (_, _) => window.Close(true);
        cancel.Click += (_, _) => window.Close(false);
        return window.ShowDialog<bool>(parent);
    }
}
