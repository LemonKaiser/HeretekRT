using System.Globalization;
using System.Text;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.RichText;
using Robust.Shared.IoC;
using Robust.Shared.Maths;
using Robust.Shared.Utility;
using static Robust.Client.UserInterface.Controls.BoxContainer;

namespace Content.Client._WH40K.Dialogue.UI;

/// <summary>
/// A dialogue response that wraps to its available width, optionally clamping to a
/// line budget with an ASCII ellipsis and full-text hover tooltip.
/// ContainerButton keeps the entire response clickable.
/// </summary>
public sealed class DialogueChoiceButton : ContainerButton
{
    private const float ButtonHorizontalPadding = 28f;
    private const float NumberColumnWidth = 28f;
    private const float RowSeparation = 10f;
    private const float LabelWidthSafetyEpsilon = 4f;
    private const float MinLabelWidth = 24f;
    private const float LayoutWidthTolerance = 0.5f;
    private const float LayoutScaleTolerance = 0.001f;
    private const float MinTooltipWidth = 220f;
    private const float WordBoundaryMinRatio = 0.6f;
    private const string Ellipsis = "...";

    private static readonly Color TooltipTextColor = new(255, 247, 225);
    private static readonly StyleBoxFlat TooltipPanelStyle = new()
    {
        BackgroundColor = new Color(37, 33, 28, 250),
        BorderColor = new Color(190, 158, 100),
        BorderThickness = new Thickness(1f),
        ContentMarginLeftOverride = 12f,
        ContentMarginRightOverride = 12f,
        ContentMarginTopOverride = 10f,
        ContentMarginBottomOverride = 10f
    };

    private readonly RichTextLabel _label;
    private readonly FormattedMessage _fullMessage;
    private readonly Rune[] _plainRunes;
    private readonly MarkupTagManager _tagManager;
    private readonly Font? _font;
    private readonly Font? _italicFont;
    private readonly Font? _boldFont;
    private readonly Font? _boldItalicFont;
    private readonly Stylesheet? _labelStylesheet;
    private readonly bool _hasNumber;

    private Color _textColor = Color.White;
    private FormattedMessage? _displayedMessage;
    private bool _showingTruncated;
    private bool _hasLayoutCache;
    private float _lastLabelWidth;
    private float _lastUiScale;
    private int _lastMaxLines;
    private float _lastMaxTooltipWidth;

    public string Text { get; }
    public bool IsTruncated { get; private set; }

    public Color TextColor
    {
        get => _textColor;
        set
        {
            if (_textColor == value)
                return;

            _textColor = value;
            _label.ModulateSelfOverride = value;
        }
    }

    public DialogueChoiceButton(
        string text,
        Font? font = null,
        int? number = null,
        Font? italicFont = null,
        Font? boldFont = null,
        Font? boldItalicFont = null)
    {
        RectClipContent = true;

        _tagManager = IoCManager.Resolve<MarkupTagManager>();
        _font = font;
        _italicFont = italicFont;
        _boldFont = boldFont;
        _boldItalicFont = boldItalicFont;
        _hasNumber = number.HasValue;

        _fullMessage = DialogueTextFormatter.FormatChoice(text, out var plainText);
        Text = plainText;
        _plainRunes = ExtractRunes(plainText);

        var row = new BoxContainer
        {
            Orientation = LayoutOrientation.Horizontal,
            SeparationOverride = (int) RowSeparation
        };
        if (number is { } index)
        {
            row.AddChild(new Label
            {
                Text = index.ToString("00", CultureInfo.InvariantCulture),
                FontOverride = font,
                FontColorOverride = new Color(215, 190, 132),
                MinWidth = NumberColumnWidth,
                VerticalAlignment = VAlignment.Center,
                MouseFilter = MouseFilterMode.Ignore
            });
        }

        _label = new RichTextLabel
        {
            HorizontalExpand = true,
            VerticalAlignment = VAlignment.Center,
            MouseFilter = MouseFilterMode.Ignore,
            ModulateSelfOverride = _textColor
        };

        _labelStylesheet = BuildLabelStylesheet();
        if (_labelStylesheet != null)
        {
            _label.Stylesheet = _labelStylesheet;
            _label.ForceRunStyleUpdate();
        }

        _label.SetMessage(_fullMessage, DialogueTextFormatter.AllowedTags, Color.White);
        _displayedMessage = _fullMessage;
        _showingTruncated = false;

        row.AddChild(_label);
        AddChild(row);
    }

    public void UpdateWrappingLayout(float buttonAvailableWidth, float uiScale, int maxLines, float maxTooltipWidth)
    {
        if (!float.IsFinite(buttonAvailableWidth) || buttonAvailableWidth <= 0f)
            return;

        var reservedWidth = ButtonHorizontalPadding
                            + (_hasNumber ? NumberColumnWidth + RowSeparation : 0f)
                            + LabelWidthSafetyEpsilon;
        var labelWidth = MathF.Max(MinLabelWidth, buttonAvailableWidth - reservedWidth);
        var effectiveUiScale = float.IsFinite(uiScale) && uiScale > 0f
            ? uiScale
            : (UIScale > 0f ? UIScale : 1f);
        var clampedMaxLines = Math.Max(1, maxLines);
        var effectiveMaxTooltipWidth = float.IsFinite(maxTooltipWidth)
            ? MathF.Max(MinTooltipWidth, maxTooltipWidth)
            : MinTooltipWidth;

        if (_hasLayoutCache
            && MathF.Abs(_lastLabelWidth - labelWidth) <= LayoutWidthTolerance
            && MathF.Abs(_lastUiScale - effectiveUiScale) <= LayoutScaleTolerance
            && _lastMaxLines == clampedMaxLines
            && MathF.Abs(_lastMaxTooltipWidth - effectiveMaxTooltipWidth) <= LayoutWidthTolerance)
        {
            return;
        }

        _hasLayoutCache = true;
        _lastLabelWidth = labelWidth;
        _lastUiScale = effectiveUiScale;
        _lastMaxLines = clampedMaxLines;
        _lastMaxTooltipWidth = effectiveMaxTooltipWidth;

        if (_label.Stylesheet != null && !_label.TryGetStyleProperty<Font>("font", out _))
            _label.ForceRunStyleUpdate();

        var defaultFont = ResolveBaseFont();
        var maxSizeX = labelWidth * effectiveUiScale;
        var fullLineCount = MeasureLineCount(_fullMessage, defaultFont, maxSizeX, effectiveUiScale);

        if (fullLineCount <= clampedMaxLines)
        {
            if (_showingTruncated || _displayedMessage == null)
            {
                _label.SetMessage(_fullMessage, DialogueTextFormatter.AllowedTags, Color.White);
                _displayedMessage = _fullMessage;
                _showingTruncated = false;
            }

            if (IsTruncated)
                HideTooltip();

            IsTruncated = false;
            TooltipSupplier = null;
            ToolTip = null;
            return;
        }

        var truncatedMessage = BuildTruncatedMessage(defaultFont, maxSizeX, effectiveUiScale, clampedMaxLines);
        if (!_showingTruncated || _displayedMessage == null || !_displayedMessage.Equals(truncatedMessage))
        {
            _label.SetMessage(truncatedMessage, DialogueTextFormatter.AllowedTags, Color.White);
            _displayedMessage = truncatedMessage;
            _showingTruncated = true;
        }

        IsTruncated = true;
        ToolTip = null;
        TooltipSupplier = _ => BuildFullTextTooltip(effectiveMaxTooltipWidth);
    }

    protected override void UIScaleChanged()
    {
        base.UIScaleChanged();
        _hasLayoutCache = false;
        _lastUiScale = 0f;
    }

    private Stylesheet? BuildLabelStylesheet()
    {
        if (_font == null)
            return null;

        return new Stylesheet(new[]
        {
            new StyleRule(new SelectorElement(typeof(RichTextLabel), null, null, null), new[]
            {
                new StyleProperty("font", _font),
                new StyleProperty(DialogueMarkupTags.StylePropertyRegularFont, _font),
                new StyleProperty(DialogueMarkupTags.StylePropertyItalicFont, _italicFont ?? _font),
                new StyleProperty(DialogueMarkupTags.StylePropertyBoldFont, _boldFont ?? _font),
                new StyleProperty(DialogueMarkupTags.StylePropertyBoldItalicFont, _boldItalicFont ?? _font),
            })
        });
    }

    private Font ResolveBaseFont()
    {
        if (_font != null)
            return _font;

        if (_label.TryGetStyleProperty<Font>("font", out var styleFont))
            return styleFont;

        return UserInterfaceManager.ThemeDefaults.DefaultFont;
    }

    private Control BuildFullTextTooltip(float maxTooltipWidth)
    {
        var effectiveWidth = float.IsFinite(maxTooltipWidth)
            ? MathF.Max(MinTooltipWidth, maxTooltipWidth)
            : MinTooltipWidth;

        var panel = new PanelContainer
        {
            MouseFilter = MouseFilterMode.Ignore,
            MaxWidth = effectiveWidth,
            PanelOverride = TooltipPanelStyle
        };

        var tooltipLabel = new RichTextLabel
        {
            HorizontalExpand = true,
            MouseFilter = MouseFilterMode.Ignore,
            ModulateSelfOverride = TooltipTextColor
        };

        if (_labelStylesheet != null)
            tooltipLabel.Stylesheet = _labelStylesheet;

        tooltipLabel.SetMessage(_fullMessage, DialogueTextFormatter.AllowedTags, Color.White);
        panel.AddChild(tooltipLabel);
        return panel;
    }

    private int MeasureLineCount(FormattedMessage message, Font defaultFont, float maxSizeX, float uiScale)
    {
        if (maxSizeX <= 0f || !float.IsFinite(maxSizeX))
            return int.MaxValue;

        var lineCount = 1;
        var wordWrap = new WordWrap(maxSizeX);
        var context = new MarkupDrawingContext(_label);
        context.Font.Push(defaultFont);
        context.Color.Push(Color.White);

        foreach (var node in message)
        {
            var text = ProcessNode(node, context, defaultFont);
            if (!context.Font.TryPeek(out var font))
                font = defaultFont;

            foreach (var rune in text.EnumerateRunes())
            {
                wordWrap.NextRune(rune, out var breakLine, out var breakNewLine, out var skip);
                if (breakLine.HasValue)
                    lineCount++;
                if (breakNewLine.HasValue)
                    lineCount++;
                if (skip)
                    continue;

                if (!font.TryGetCharMetrics(rune, uiScale, out var metrics))
                    continue;

                wordWrap.NextMetrics(metrics, out breakLine, out var abort);
                if (breakLine.HasValue)
                    lineCount++;
                if (abort)
                    return int.MaxValue;
            }
        }

        if (wordWrap.PosX > maxSizeX && !wordWrap.WordStartBreakIndex.HasValue)
            return int.MaxValue;

        wordWrap.FinalizeText(out var finalBreakLine);
        if (finalBreakLine.HasValue)
            lineCount++;

        return lineCount;
    }

    private string ProcessNode(MarkupNode node, MarkupDrawingContext context, Font defaultFont)
    {
        if (node.Name == null)
            return node.Value.StringValue ?? string.Empty;

        if (!_tagManager.TryGetMarkupTagHandler(node.Name, DialogueTextFormatter.AllowedTags, out var tag))
            return string.Empty;

        if (!node.Closing)
        {
            tag.PushDrawContext(node, context);
            return tag.TextBefore(node);
        }

        if (context.Font.Count == 0)
            context.Font.Push(defaultFont);
        if (context.Color.Count == 0)
            context.Color.Push(Color.White);

        tag.PopDrawContext(node, context);

        if (context.Font.Count == 0)
            context.Font.Push(defaultFont);
        if (context.Color.Count == 0)
            context.Color.Push(Color.White);

        return tag.TextAfter(node);
    }

    private FormattedMessage BuildTruncatedMessage(
        Font defaultFont,
        float maxSizeX,
        float uiScale,
        int maxLines)
    {
        var low = 0;
        var high = Math.Max(0, _plainRunes.Length - 1);
        var bestFit = 0;

        while (low <= high)
        {
            var mid = low + (high - low) / 2;
            var candidate = SliceMessageWithEllipsis(mid);
            if (MeasureLineCount(candidate, defaultFont, maxSizeX, uiScale) <= maxLines)
            {
                bestFit = mid;
                low = mid + 1;
            }
            else
            {
                high = mid - 1;
            }
        }

        var targetRunes = ChooseCleanPrefixLength(bestFit);
        var truncated = SliceMessageWithEllipsis(targetRunes);

        while (targetRunes > 0 && MeasureLineCount(truncated, defaultFont, maxSizeX, uiScale) > maxLines)
        {
            targetRunes = TrimTrailingRunes(targetRunes - 1);
            truncated = SliceMessageWithEllipsis(targetRunes);
        }

        return truncated;
    }

    private int ChooseCleanPrefixLength(int bestFit)
    {
        if (bestFit <= 0)
            return 0;

        var trimmedBest = TrimTrailingRunes(bestFit);
        if (trimmedBest <= 0)
            return 0;

        if (trimmedBest < bestFit || IsBoundaryAt(bestFit))
            return trimmedBest;

        var minLength = (int) MathF.Ceiling(bestFit * WordBoundaryMinRatio);
        for (var i = bestFit - 1; i >= minLength; i--)
        {
            if (IsWordBreakRune(_plainRunes[i]))
            {
                var candidate = TrimTrailingRunes(i);
                if (candidate >= minLength)
                    return candidate;

                break;
            }
        }

        return trimmedBest;
    }

    private int TrimTrailingRunes(int length)
    {
        while (length > 0 && IsTrimmedTrailingRune(_plainRunes[length - 1]))
        {
            length--;
        }

        return length;
    }

    private bool IsBoundaryAt(int index)
    {
        if (index >= _plainRunes.Length)
            return true;

        var rune = _plainRunes[index];
        return IsWordBreakRune(rune)
               || rune.Value is ',' or ';' or ':' or '.' or '!' or '?' or ')' or ']';
    }

    private static bool IsWordBreakRune(Rune rune)
    {
        return Rune.IsWhiteSpace(rune) || rune.Value == '-';
    }

    private static bool IsTrimmedTrailingRune(Rune rune)
    {
        return Rune.IsWhiteSpace(rune) || rune.Value is ',' or ';' or ':' or '.' or '-';
    }

    private FormattedMessage SliceMessageWithEllipsis(int runeLimit)
    {
        var result = new FormattedMessage();
        if (runeLimit <= 0)
        {
            result.AddText(Ellipsis);
            return result;
        }

        var remaining = runeLimit;
        var openTags = new Stack<string>();

        foreach (var node in _fullMessage.Nodes)
        {
            if (node.Name != null)
            {
                if (node.Closing)
                {
                    if (openTags.Count > 0 && string.Equals(openTags.Peek(), node.Name, StringComparison.OrdinalIgnoreCase))
                    {
                        result.Pop();
                        openTags.Pop();
                    }

                    continue;
                }

                if (remaining <= 0)
                    break;

                result.PushTag(node);
                openTags.Push(node.Name);
                continue;
            }

            if (remaining <= 0)
                break;

            var text = node.Value.StringValue;
            if (string.IsNullOrEmpty(text))
                continue;

            var taken = TakeRunes(text, remaining, out var runesTaken, out var reachedEndOfText);
            if (taken.Length > 0)
                result.AddText(taken);

            remaining -= runesTaken;
            if (remaining <= 0 && !reachedEndOfText)
                break;
        }

        result.AddText(Ellipsis);

        while (openTags.Count > 0)
        {
            result.Pop();
            openTags.Pop();
        }

        return result;
    }

    private static string TakeRunes(string text, int maxRunes, out int runesTaken, out bool reachedEnd)
    {
        runesTaken = 0;
        var charLength = 0;

        foreach (var rune in text.EnumerateRunes())
        {
            if (runesTaken >= maxRunes)
            {
                reachedEnd = false;
                return text[..charLength];
            }

            charLength += rune.Utf16SequenceLength;
            runesTaken++;
        }

        reachedEnd = true;
        return text;
    }

    private static Rune[] ExtractRunes(string text)
    {
        if (string.IsNullOrEmpty(text))
            return Array.Empty<Rune>();

        var runes = new List<Rune>(text.Length);
        foreach (var rune in text.EnumerateRunes())
        {
            runes.Add(rune);
        }

        return runes.ToArray();
    }
}
