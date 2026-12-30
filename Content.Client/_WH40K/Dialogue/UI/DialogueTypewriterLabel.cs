using System.Numerics;
using System.Text;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Utility;

namespace Content.Client._WH40K.Dialogue.UI;

/// <summary>
/// Keeps the complete line's RichTextLabel layout while revealing its glyphs.
/// Reveal updates share a single counter across all font variants so inline
/// tags ([action], [thought], [em], [strong], [speech]) reveal in lockstep.
/// </summary>
public sealed class DialogueTypewriterLabel : RichTextLabel
{
    private readonly RevealCounter _counter = new();
    private readonly RevealFont _regularFont;
    private readonly RevealFont _italicFont;
    private readonly RevealFont _boldFont;
    private readonly RevealFont _boldItalicFont;
    private RevealFont _baseFont;
    private float _lastMeasuredWidth = float.NaN;
    private string? _layoutKey;
    private Color _textColor;

    public DialogueTypewriterLabel()
    {
        var defaultFont = UserInterfaceManager.ThemeDefaults.DefaultFont;
        _regularFont = new RevealFont(defaultFont, _counter);
        _italicFont = new RevealFont(defaultFont, _counter);
        _boldFont = new RevealFont(defaultFont, _counter);
        _boldItalicFont = new RevealFont(defaultFont, _counter);
        _baseFont = _regularFont;
        RebuildStylesheet();
    }

    public void SetFont(Font font)
    {
        if (ReferenceEquals(_regularFont.Source, font)
            && ReferenceEquals(_italicFont.Source, font)
            && ReferenceEquals(_boldFont.Source, font)
            && ReferenceEquals(_boldItalicFont.Source, font))
        {
            return;
        }

        _regularFont.Source = font;
        _italicFont.Source = font;
        _boldFont.Source = font;
        _boldItalicFont.Source = font;
        InvalidateMeasure();
    }

    public void SetFonts(Font regular, Font italic, Font bold, Font boldItalic, bool baseItalic)
    {
        var targetBase = baseItalic ? _italicFont : _regularFont;
        if (ReferenceEquals(_regularFont.Source, regular)
            && ReferenceEquals(_italicFont.Source, italic)
            && ReferenceEquals(_boldFont.Source, bold)
            && ReferenceEquals(_boldItalicFont.Source, boldItalic)
            && ReferenceEquals(_baseFont, targetBase))
        {
            return;
        }

        _regularFont.Source = regular;
        _italicFont.Source = italic;
        _boldFont.Source = bold;
        _boldItalicFont.Source = boldItalic;

        if (!ReferenceEquals(_baseFont, targetBase))
        {
            _baseFont = targetBase;
            RebuildStylesheet();
        }

        InvalidateMeasure();
    }

    public void SetRevealedText(string layoutText, int visibleCharacters, Color color)
    {
        var key = $"plain:{layoutText}";
        if (_layoutKey != key || _textColor != color)
        {
            _layoutKey = key;
            _textColor = color;
            SetMessage(layoutText, color);
        }

        _counter.VisibleCharacters = visibleCharacters >= layoutText.Length
            ? int.MaxValue
            : Math.Max(0, visibleCharacters);
    }

    public void SetRevealedMessage(
        FormattedMessage message,
        string cacheKey,
        int totalVisibleCharacters,
        int visibleCharacters,
        Color color)
    {
        if (_layoutKey != cacheKey || _textColor != color)
        {
            _layoutKey = cacheKey;
            _textColor = color;
            SetMessage(message, DialogueTextFormatter.AllowedTags, color);
        }

        _counter.VisibleCharacters = visibleCharacters >= totalVisibleCharacters
            ? int.MaxValue
            : Math.Max(0, visibleCharacters);
    }

    private void RebuildStylesheet()
    {
        Stylesheet = new Stylesheet(new[]
        {
            new StyleRule(new SelectorElement(typeof(RichTextLabel), null, null, null), new[]
            {
                new StyleProperty("font", _baseFont),
                new StyleProperty(DialogueMarkupTags.StylePropertyRegularFont, _regularFont),
                new StyleProperty(DialogueMarkupTags.StylePropertyItalicFont, _italicFont),
                new StyleProperty(DialogueMarkupTags.StylePropertyBoldFont, _boldFont),
                new StyleProperty(DialogueMarkupTags.StylePropertyBoldItalicFont, _boldItalicFont),
            })
        });
        ForceRunStyleUpdate();
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        _lastMeasuredWidth = availableSize.X;
        return base.MeasureOverride(availableSize);
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        if (Size.X <= 0f || !float.IsFinite(Size.X))
            return;

        if (!IsMeasureValid
            || !float.IsFinite(_lastMeasuredWidth)
            || _lastMeasuredWidth <= 0f
            || Size.X + 0.5f < _lastMeasuredWidth)
        {
            // Refresh the RichTextEntry wrap state at the arranged width without
            // calling Control.Measure mid-render, which would mutate layout state
            // and can invalidate the parent ScrollContainer during Draw.
            _lastMeasuredWidth = Size.X;
            base.MeasureOverride(new Vector2(Size.X, float.PositiveInfinity));
        }

        _counter.BeginDraw();
        base.Draw(handle);
    }

    private sealed class RevealCounter
    {
        public int VisibleCharacters;
        public int DrawnCharacters;
        public int OutlinedCharacters;

        public void BeginDraw()
        {
            DrawnCharacters = 0;
            OutlinedCharacters = 0;
        }
    }

    private sealed class RevealFont(Font source, RevealCounter counter) : Font
    {
        public Font Source { get; set; } = source;

        public override int GetAscent(float scale) => Source.GetAscent(scale);
        public override int GetHeight(float scale) => Source.GetHeight(scale);
        public override int GetDescent(float scale) => Source.GetDescent(scale);
        public override int GetLineHeight(float scale) => Source.GetLineHeight(scale);
        public override CharMetrics? GetCharMetrics(Rune rune, float scale, bool fallback = true)
            => Source.GetCharMetrics(rune, scale, fallback);

        public override float DrawCharOutline(DrawingHandleBase handle, Rune rune, Vector2 baseline, float scale,
            TextOutline outline, bool fallback = true)
        {
            counter.OutlinedCharacters += rune.Utf16SequenceLength;
            return counter.OutlinedCharacters <= counter.VisibleCharacters
                ? Source.DrawCharOutline(handle, rune, baseline, scale, outline, fallback)
                : Source.GetCharMetrics(rune, scale, fallback)?.Advance ?? 0;
        }

        public override float DrawChar(DrawingHandleBase handle, Rune rune, Vector2 baseline, float scale, Color color, bool fallback = true)
        {
            counter.DrawnCharacters += rune.Utf16SequenceLength;
            return counter.DrawnCharacters <= counter.VisibleCharacters
                ? Source.DrawChar(handle, rune, baseline, scale, color, fallback)
                : Source.GetCharMetrics(rune, scale, fallback)?.Advance ?? 0;
        }
    }
}
