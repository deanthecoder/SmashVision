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
using System.Runtime.InteropServices.JavaScript;
using Avalonia.Input;

[assembly: System.Runtime.Versioning.SupportedOSPlatform("browser")]

namespace SmashTV;

internal static partial class BrowserGame
{
    private static readonly int[] Frame = GC.AllocateArray<int>(Screen.Width * Screen.Height, pinned: true);
    private static Session s_game;

    public static void Main() { }

    [JSImport("image", "host")]
    private static partial void ReadImage(string name, int address, int width, int height);

    [JSImport("openCoffee", "host")]
    public static partial void OpenCoffee(string url);

    public static unsafe int[] Image(string name, int width, int height)
    {
        var pixels = new int[width * height];
        fixed (int* p = pixels) ReadImage(name, (int)p, width, height);
        return pixels;
    }

    [JSExport]
    public static void Start() => s_game = new Session(sound: true);

    [JSExport]
    public static unsafe int Tick(double elapsed)
    {
        s_game.Update(elapsed);
        s_game.CopyFrame(Frame);
        fixed (int* p = Frame) return (int)p;
    }

    [JSExport]
    public static void Input(string name, bool pressed, bool pad)
    {
        if (!Enum.TryParse<Key>(name, out var key)) return;
        if (pad) s_game.SetGamepadKey(key, pressed);
        else s_game.SetKey(key, pressed);
    }

    [JSExport]
    public static void Aim(double x, double y) => s_game.SetGamepadAim(new Vector2((float)x, (float)y));

    [JSExport]
    public static void Pointer(double x, double y, bool pressed) =>
        s_game.Pointer(x < 0 ? null : new Vector2((float)x, (float)y), pressed);

    [JSExport]
    public static void Clear() => s_game.ClearInput();
}
