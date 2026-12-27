using System;
using Windows.Graphics;

namespace SMBLinker.Core;

/// <summary>Where the main window was last, in physical pixels. The position also identifies the monitor.</summary>
public sealed class WindowPlacement
{
    public int X { get; set; }
    public int Y { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public bool Maximized { get; set; }

    /// <summary>
    /// The saved bounds, made no larger than the given monitor work area, or null if the title bar
    /// would be out of reach there (monitor removed, moved or changed resolution).
    /// </summary>
    public RectInt32? FitTo(RectInt32 area)
    {
        const int border = 16;      // invisible resize borders reach past the screen edge
        const int minVisible = 100; // enough of the title bar to grab
        if (Width <= 0 || Height <= 0) return null;
        int width = Math.Min(Width, area.Width + border), height = Math.Min(Height, area.Height + border);
        int visible = Math.Min(X + width, area.X + area.Width) - Math.Max(X, area.X);
        bool reachable = visible >= minVisible && Y >= area.Y - border && Y <= area.Y + area.Height - minVisible;
        return reachable ? new RectInt32(X, Y, width, height) : null;
    }
}
