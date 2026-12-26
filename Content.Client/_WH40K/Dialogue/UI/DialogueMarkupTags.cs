using JetBrains.Annotations;
using Robust.Client.Graphics;
using Robust.Client.UserInterface.RichText;
using Robust.Shared.Maths;
using Robust.Shared.Utility;

namespace Content.Client._WH40K.Dialogue.UI;

public static class DialogueMarkupTags
{
    public const string StylePropertyRegularFont = "dialogue-font-regular";
    public const string StylePropertyItalicFont = "dialogue-font-italic";
    public const string StylePropertyBoldFont = "dialogue-font-bold";
    public const string StylePropertyBoldItalicFont = "dialogue-font-bolditalic";

    public static readonly Color SpeechColor = new(239, 231, 216);
    public static readonly Color ThoughtColor = new(157, 185, 214);
    public static readonly Color ActionColor = new(184, 177, 163);
    public static readonly Color StrongColor = new(242, 222, 168);
}

[UsedImplicitly]
public sealed class DialogueActionTag : IMarkupTagHandler
{
    public string Name => "action";

    public void PushDrawContext(MarkupNode node, MarkupDrawingContext context)
    {
        if (context.TryGetStyleProperty<Font>(DialogueMarkupTags.StylePropertyItalicFont, out var font))
            context.Font.Push(font);

        context.Color.Push(DialogueMarkupTags.ActionColor);
    }

    public void PopDrawContext(MarkupNode node, MarkupDrawingContext context)
    {
        if (context.TryGetStyleProperty<Font>(DialogueMarkupTags.StylePropertyItalicFont, out _) && context.Font.Count > 1)
            context.Font.Pop();

        if (context.Color.Count > 1)
            context.Color.Pop();
    }
}

[UsedImplicitly]
public sealed class DialogueThoughtTag : IMarkupTagHandler
{
    public string Name => "thought";

    public void PushDrawContext(MarkupNode node, MarkupDrawingContext context)
    {
        if (context.TryGetStyleProperty<Font>(DialogueMarkupTags.StylePropertyItalicFont, out var font))
            context.Font.Push(font);

        context.Color.Push(DialogueMarkupTags.ThoughtColor);
    }

    public void PopDrawContext(MarkupNode node, MarkupDrawingContext context)
    {
        if (context.TryGetStyleProperty<Font>(DialogueMarkupTags.StylePropertyItalicFont, out _) && context.Font.Count > 1)
            context.Font.Pop();

        if (context.Color.Count > 1)
            context.Color.Pop();
    }
}

[UsedImplicitly]
public sealed class DialogueEmphasisTag : IMarkupTagHandler
{
    public string Name => "em";

    public void PushDrawContext(MarkupNode node, MarkupDrawingContext context)
    {
        if (context.TryGetStyleProperty<Font>(DialogueMarkupTags.StylePropertyItalicFont, out var font))
            context.Font.Push(font);
    }

    public void PopDrawContext(MarkupNode node, MarkupDrawingContext context)
    {
        if (context.TryGetStyleProperty<Font>(DialogueMarkupTags.StylePropertyItalicFont, out _) && context.Font.Count > 1)
            context.Font.Pop();
    }
}

[UsedImplicitly]
public sealed class DialogueStrongTag : IMarkupTagHandler
{
    public string Name => "strong";

    public void PushDrawContext(MarkupNode node, MarkupDrawingContext context)
    {
        if (context.TryGetStyleProperty<Font>(DialogueMarkupTags.StylePropertyBoldFont, out var font))
            context.Font.Push(font);

        context.Color.Push(DialogueMarkupTags.StrongColor);
    }

    public void PopDrawContext(MarkupNode node, MarkupDrawingContext context)
    {
        if (context.TryGetStyleProperty<Font>(DialogueMarkupTags.StylePropertyBoldFont, out _) && context.Font.Count > 1)
            context.Font.Pop();

        if (context.Color.Count > 1)
            context.Color.Pop();
    }
}

[UsedImplicitly]
public sealed class DialogueSpeechTag : IMarkupTagHandler
{
    public string Name => "speech";

    public void PushDrawContext(MarkupNode node, MarkupDrawingContext context)
    {
        if (context.TryGetStyleProperty<Font>(DialogueMarkupTags.StylePropertyRegularFont, out var font))
            context.Font.Push(font);

        context.Color.Push(DialogueMarkupTags.SpeechColor);
    }

    public void PopDrawContext(MarkupNode node, MarkupDrawingContext context)
    {
        if (context.TryGetStyleProperty<Font>(DialogueMarkupTags.StylePropertyRegularFont, out _) && context.Font.Count > 1)
            context.Font.Pop();

        if (context.Color.Count > 1)
            context.Color.Pop();
    }
}
