using System.Numerics;
using System.Text;
using JetBrains.Annotations;
using Robust.Client.Graphics;
using Robust.Client.UserInterface.RichText;
using Robust.Shared.Maths;
using Robust.Shared.Utility;

namespace Content.Client.UserInterface.Systems.Chat.RichText;

/// <summary>
/// Suppresses both glyph fill and glyph outline rendering while keeping exact layout metrics
/// for the active font during typewriter animations.
/// </summary>
[UsedImplicitly]
public sealed partial class TypewriterHiddenTag : IMarkupTagHandler
{
    public const string TagName = "typewriterhidden";

    public string Name => TagName;

    public void PushDrawContext(MarkupNode node, MarkupDrawingContext context)
    {
        context.Font.Push(new TypewriterHiddenFont(context.Font.Peek()));
    }

    public void PopDrawContext(MarkupNode node, MarkupDrawingContext context)
    {
        context.Font.Pop();
    }
}

internal sealed class TypewriterHiddenFont : ChatFont
{
    public TypewriterHiddenFont(Font baseFont) : base(baseFont)
    {
    }

    public override float DrawCharOutline(
        DrawingHandleBase handle,
        Rune rune,
        Vector2 baseline,
        float scale,
        TextOutline outline,
        bool fallback = true)
        => BaseFont.GetCharMetrics(rune, scale, fallback)?.Advance ?? 0f;

    public override float DrawChar(
        DrawingHandleBase handle,
        Rune rune,
        Vector2 baseline,
        float scale,
        Color color,
        bool fallback = true)
        => BaseFont.GetCharMetrics(rune, scale, fallback)?.Advance ?? 0f;
}
