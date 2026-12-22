using Content.Shared._WH40K.Quests;
using Robust.Client.Graphics;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace Content.Client._WH40K.Quests;

internal static class Wh40kQuestGlyph
{
    private static readonly Rgba32 Gold = new(225, 203, 151);
    private static readonly Rgba32 Brass = new(166, 130, 74);
    private static readonly Rgba32 Crimson = new(196, 82, 72);
    private static readonly Rgba32 Teal = new(118, 184, 178);
    private static readonly Rgba32 Dark = new(56, 42, 26);

    public static Dictionary<Wh40kQuestCategory, OwnedTexture> CreateAll(IClyde clyde)
    {
        var glyphs = new Dictionary<Wh40kQuestCategory, OwnedTexture>();
        foreach (var category in Enum.GetValues<Wh40kQuestCategory>())
            glyphs[category] = Create(clyde, category);
        return glyphs;
    }

    private static OwnedTexture Create(IClyde clyde, Wh40kQuestCategory category)
    {
        using var image = new Image<Rgba32>(16, 16);
        switch (category)
        {
            case Wh40kQuestCategory.Inspection:
                DrawInspection(image);
                break;
            case Wh40kQuestCategory.Cleanup:
                DrawCleanup(image);
                break;
            case Wh40kQuestCategory.Search:
                DrawSearch(image);
                break;
            case Wh40kQuestCategory.Delivery:
                DrawDelivery(image);
                break;
            case Wh40kQuestCategory.Combat:
                DrawCombat(image);
                break;
            case Wh40kQuestCategory.Boss:
                DrawBoss(image);
                break;
            case Wh40kQuestCategory.Travel:
                DrawTravel(image);
                break;
            default:
                DrawGeneral(image);
                break;
        }

        return clyde.LoadTextureFromImage(image, $"wh40k-quest-glyph-{category.ToString().ToLowerInvariant()}");
    }

    private static void DrawGeneral(Image<Rgba32> img)
    {
        FillRect(img, 3, 2, 10, 12, Dark);
        FillRect(img, 4, 3, 8, 10, Gold);
        FillRect(img, 5, 5, 6, 1, Brass);
        FillRect(img, 5, 8, 6, 1, Brass);
        FillRect(img, 5, 11, 4, 1, Brass);
    }

    private static void DrawInspection(Image<Rgba32> img)
    {
        DrawCircleOutline(img, 7, 7, 4, Gold);
        DrawLine(img, 10, 10, 13, 13, Brass);
        FillRect(img, 6, 6, 2, 2, Teal);
    }

    private static void DrawCleanup(Image<Rgba32> img)
    {
        DrawLine(img, 3, 12, 12, 3, Brass);
        FillRect(img, 2, 10, 5, 4, Teal);
        FillRect(img, 10, 2, 3, 3, Gold);
    }

    private static void DrawSearch(Image<Rgba32> img)
    {
        DrawCircleOutline(img, 8, 8, 5, Gold);
        FillRect(img, 7, 2, 2, 3, Brass);
        FillRect(img, 7, 11, 2, 3, Brass);
        FillRect(img, 2, 7, 3, 2, Brass);
        FillRect(img, 11, 7, 3, 2, Brass);
        FillRect(img, 7, 7, 2, 2, Crimson);
    }

    private static void DrawDelivery(Image<Rgba32> img)
    {
        FillRect(img, 2, 4, 12, 9, Dark);
        FillRect(img, 3, 5, 10, 7, Brass);
        FillRect(img, 3, 8, 10, 1, Gold);
        FillRect(img, 7, 5, 2, 7, Gold);
    }

    private static void DrawCombat(Image<Rgba32> img)
    {
        DrawLine(img, 3, 12, 12, 3, Gold);
        DrawLine(img, 3, 3, 12, 12, Brass);
        FillRect(img, 2, 10, 4, 2, Crimson);
        FillRect(img, 10, 10, 4, 2, Crimson);
    }

    private static void DrawBoss(Image<Rgba32> img)
    {
        FillRect(img, 4, 3, 8, 7, Gold);
        FillRect(img, 5, 10, 6, 3, Brass);
        FillRect(img, 5, 5, 2, 2, Crimson);
        FillRect(img, 9, 5, 2, 2, Crimson);
        FillRect(img, 7, 8, 2, 1, Dark);
    }

    private static void DrawTravel(Image<Rgba32> img)
    {
        DrawLine(img, 8, 2, 8, 13, Brass);
        DrawLine(img, 2, 8, 13, 8, Brass);
        DrawLine(img, 8, 2, 11, 7, Gold);
        DrawLine(img, 8, 2, 5, 7, Gold);
        FillRect(img, 7, 7, 2, 2, Teal);
    }

    private static void FillRect(Image<Rgba32> img, int x, int y, int width, int height, Rgba32 color)
    {
        for (var py = Math.Max(0, y); py < Math.Min(img.Height, y + height); py++)
        {
            for (var px = Math.Max(0, x); px < Math.Min(img.Width, x + width); px++)
                img[px, py] = color;
        }
    }

    private static void DrawLine(Image<Rgba32> img, int x0, int y0, int x1, int y1, Rgba32 color)
    {
        var dx = Math.Abs(x1 - x0);
        var dy = -Math.Abs(y1 - y0);
        var sx = x0 < x1 ? 1 : -1;
        var sy = y0 < y1 ? 1 : -1;
        var err = dx + dy;
        while (true)
        {
            if (x0 >= 0 && x0 < img.Width && y0 >= 0 && y0 < img.Height)
                img[x0, y0] = color;
            if (x0 == x1 && y0 == y1)
                break;
            var e2 = 2 * err;
            if (e2 >= dy)
            {
                err += dy;
                x0 += sx;
            }
            if (e2 <= dx)
            {
                err += dx;
                y0 += sy;
            }
        }
    }

    private static void DrawCircleOutline(Image<Rgba32> img, int cx, int cy, int radius, Rgba32 color)
    {
        var outer = (radius + 0.5f) * (radius + 0.5f);
        var inner = (radius - 0.5f) * (radius - 0.5f);
        for (var y = 0; y < img.Height; y++)
        {
            for (var x = 0; x < img.Width; x++)
            {
                var distSq = (x - cx) * (x - cx) + (y - cy) * (y - cy);
                if (distSq >= inner && distSq <= outer)
                    img[x, y] = color;
            }
        }
    }
}
