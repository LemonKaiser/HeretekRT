using System.Text;
using Content.Shared._WH40K.Dialogue;
using Robust.Client.UserInterface.RichText;
using Robust.Shared.Utility;

namespace Content.Client._WH40K.Dialogue.UI;

public static class DialogueTextFormatter
{
    public static readonly Type[] AllowedTags =
    [
        typeof(ColorTag),
        typeof(DialogueActionTag),
        typeof(DialogueThoughtTag),
        typeof(DialogueEmphasisTag),
        typeof(DialogueStrongTag),
        typeof(DialogueSpeechTag),
    ];

    public static FormattedMessage FormatDialogue(string rawText, DialogueLineType lineType, out int visibleCharCount)
    {
        if (string.IsNullOrEmpty(rawText))
        {
            visibleCharCount = 0;
            return new FormattedMessage();
        }

        string markup;
        if (HasExplicitDialogueMarkup(rawText))
            markup = rawText;
        else if (lineType == DialogueLineType.Speech)
            markup = NormalizeLegacyMixedSpeech(rawText);
        else
            markup = FormattedMessage.EscapeText(rawText);

        var message = FormattedMessage.FromMarkupPermissive(markup);
        visibleCharCount = CountVisibleCharacters(message);
        return message;
    }

    public static FormattedMessage FormatChoice(string rawText, out string plainText)
    {
        var message = HasExplicitDialogueMarkup(rawText)
            ? FormattedMessage.FromMarkupPermissive(rawText)
            : FormattedMessage.FromUnformatted(rawText);

        var builder = new StringBuilder();
        foreach (var node in message.Nodes)
        {
            if (node.Name == null && node.Value.StringValue is { } text)
                builder.Append(text);
        }

        plainText = builder.ToString();
        return message;
    }

    private static bool HasExplicitDialogueMarkup(string text)
    {
        return text.Contains("[action]", StringComparison.OrdinalIgnoreCase)
               || text.Contains("[thought]", StringComparison.OrdinalIgnoreCase)
               || text.Contains("[em]", StringComparison.OrdinalIgnoreCase)
               || text.Contains("[strong]", StringComparison.OrdinalIgnoreCase)
               || text.Contains("[speech]", StringComparison.OrdinalIgnoreCase)
               || text.Contains("[color=", StringComparison.OrdinalIgnoreCase);
    }

    private static string NormalizeLegacyMixedSpeech(string rawText)
    {
        var quoteCount = 0;
        for (var i = 0; i < rawText.Length; i++)
        {
            if (rawText[i] == '"')
                quoteCount++;
        }

        if (quoteCount < 2 || quoteCount % 2 != 0)
            return FormattedMessage.EscapeText(rawText);

        var trimmed = rawText.Trim();
        if (quoteCount == 2 && trimmed.Length >= 2 && trimmed[0] == '"' && trimmed[^1] == '"')
            return FormattedMessage.EscapeText(trimmed[1..^1]);

        var parts = rawText.Split('"');
        var builder = new StringBuilder(rawText.Length + 32);
        var hasWritten = false;
        var prevWasAction = false;
        var prevEndedSentence = false;

        for (var i = 0; i < parts.Length; i++)
        {
            var isSpeech = i % 2 == 1;
            var segment = parts[i].Trim();
            if (segment.Length == 0)
                continue;

            if (hasWritten)
                builder.Append(isSpeech == prevWasAction && prevEndedSentence ? '\n' : ' ');

            var escaped = FormattedMessage.EscapeText(segment);
            if (isSpeech)
            {
                builder.Append(escaped);
                prevWasAction = false;
            }
            else
            {
                builder.Append("[action]");
                builder.Append(escaped);
                builder.Append("[/action]");
                prevWasAction = true;
            }

            prevEndedSentence = segment[^1] is '.' or '!' or '?';
            hasWritten = true;
        }

        return builder.Length == 0 ? FormattedMessage.EscapeText(rawText) : builder.ToString();
    }

    private static int CountVisibleCharacters(FormattedMessage message)
    {
        var total = 0;
        foreach (var node in message.Nodes)
        {
            if (node.Name == null && node.Value.StringValue is { } text)
                total += text.Length;
        }

        return total;
    }
}
