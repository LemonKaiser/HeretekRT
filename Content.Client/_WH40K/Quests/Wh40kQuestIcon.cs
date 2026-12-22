using Robust.Client.Graphics;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace Content.Client._WH40K.Quests;

internal static class Wh40kQuestIcon
{
    public static OwnedTexture Create(IClyde clyde)
    {
        using var image = new Image<Rgba32>(18, 18);
        var cover = new Rgba32(100, 72, 39);
        var paper = new Rgba32(225, 203, 151);
        var ink = new Rgba32(146, 115, 64);
        for (var y = 2; y < 16; y++)
        {
            for (var x = 3; x < 15; x++)
                image[x, y] = x < 5 || x == 14 || y is 2 or 15 ? cover : paper;
        }
        for (var y = 6; y < 13; y += 3)
        {
            for (var x = 7; x < 12; x++)
                image[x, y] = ink;
        }
        return clyde.LoadTextureFromImage(image, "wh40k-quest-journal");
    }
}
