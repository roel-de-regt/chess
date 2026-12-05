using System;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using ChessApp.Platform;

namespace ChessApp;

public partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var window = new MainWindow();
            if (OperatingSystem.IsMacOS())
                window.Opened += (_, _) => MacDockIcon.Apply();

            desktop.MainWindow = window;
        }

        base.OnFrameworkInitializationCompleted();
    }
}