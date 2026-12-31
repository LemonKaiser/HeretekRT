using System.Diagnostics.CodeAnalysis;
using Content.Client.Guidebook.Richtext;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Localization;
using Robust.Shared.Utility;

namespace Content.Client._WH40K.Guidebook;

public sealed class LocalizedGuideText : RichTextLabel, IDocumentTag
{
    public bool TryParseTag(Dictionary<string, string> args, [NotNullWhen(true)] out Control? control)
    {
        control = null;
        if (!args.TryGetValue("Key", out var key) ||
            !IoCManager.Resolve<ILocalizationManager>().TryGetString(key, out var text))
            return false;

        HorizontalExpand = true;
        SetMessage(FormattedMessage.FromUnformatted(text), Color.White);
        control = this;
        return true;
    }
}
