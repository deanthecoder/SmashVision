// Code authored by Dean Edis (DeanTheCoder).
// Anyone is free to copy, modify, use, compile, or distribute this software,
// either in source code form or as a compiled binary, for any purpose.
//
// If you modify the code, please retain this copyright header,
// and consider contributing back to the repository or letting us know
// about your modifications. Your contributions are valued!
//
// THE SOFTWARE IS PROVIDED AS IS, WITHOUT WARRANTY OF ANY KIND.

using System.Numerics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using DTC.Core.Gaming;

namespace SmashTV;

internal sealed class Program : Application
{
    [STAThread]
    public static void Main(string[] args) =>
        AppBuilder.Configure<Program>().UsePlatformDetect()
            // Keep bitmap uploads from stalling the next animation callback on Windows.
            .With(new Win32PlatformOptions { CompositionMode = [Win32CompositionMode.RedirectionSurface] })
            .StartWithClassicDesktopLifetime(args);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var session = new Session(sound: desktop.Args?.Contains("--mute") != true,
                demo: desktop.Args?.Contains("--demo") == true);
            using var icon = typeof(Program).Assembly.GetManifestResourceStream("SmashTV.ico");
            var window = new PixelGameWindow(session, Screen.Width, Screen.Height, 3, crtAtDoubleScale: true)
            {
                Title = "SmashVision",
                UseMeasuredFrameTime = OperatingSystem.IsWindows(),
                Icon = new WindowIcon(icon)
            };
            desktop.MainWindow = window;
            var hidden = new Cursor(StandardCursorType.None);
            if (window.Content is Control display) display.Cursor = hidden;
            window.Closed += (_, _) => hidden.Dispose();
            window.PointerMoved += Aim;
            window.PointerPressed += Aim;
            window.PointerReleased += Aim;
            window.PointerCaptureLost += (_, _) => session.Pointer(null, false);
            window.PointerExited += (_, _) => session.Pointer(null, false);

            void Aim(object sender, PointerEventArgs e)
            {
                var point = e.GetCurrentPoint(window);
                var size = window.ClientSize;
                double scale = Math.Min(size.Width / Screen.Width, size.Height / Screen.Height);
                if (scale <= 0) return;
                var target = new Vector2((float)((point.Position.X - size.Width / 2) / scale + Screen.Width / 2),
                    (float)((point.Position.Y - size.Height / 2) / scale + Screen.Height / 2));
                session.Pointer(target, point.Properties.IsLeftButtonPressed);
            }
        }
        base.OnFrameworkInitializationCompleted();
    }
}
