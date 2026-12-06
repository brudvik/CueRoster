using Avalonia.Controls;
using Avalonia.Input;

namespace CueRoster.Desktop.Views;

/// <summary>
/// The hall screen window. This file adds full screen: F11 or a double-click
/// toggles it, Escape leaves it. The source bar hides in full screen.
/// </summary>
public sealed partial class HallScreenWindow : Window
{
    /// <summary>Creates the window.</summary>
    public HallScreenWindow()
    {
        InitializeComponent();
        KeyDown += OnKeyDown;
        DoubleTapped += (_, _) => ToggleFullScreen();
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.F11 || (e.Key == Key.Escape && WindowState == WindowState.FullScreen))
        {
            ToggleFullScreen();
            e.Handled = true;
        }
    }

    private void ToggleFullScreen()
    {
        WindowState = WindowState == WindowState.FullScreen ? WindowState.Normal : WindowState.FullScreen;
        Bar.IsVisible = WindowState != WindowState.FullScreen;
    }
}
