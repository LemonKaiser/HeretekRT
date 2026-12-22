using System;
using System.Numerics;
using Content.Shared._WH40K.Act1;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Input;
using Robust.Shared.IoC;
using Robust.Shared.Maths;

namespace Content.Client._WH40K.Act1.UI;

/// <summary>
/// Non-interactive full-screen black fade used before the player is shown the white room.
/// </summary>
public sealed class Act1ProloguePresentationControl : Control
{
    private readonly Font _titleFont;
    private readonly string _title;
    private Act1ProloguePresentationCue _cue;
    private TimeSpan _elapsed;

    public Act1ProloguePresentationControl()
    {
        var resources = IoCManager.Resolve<IResourceCache>();
        _titleFont = new VectorFont(
            resources.GetResource<FontResource>("/Fonts/_WH40K/CormorantSC/CormorantSC-Regular.ttf"),
            52);
        _title = Loc.GetString("heretek-act1-presentation-title");

        MouseFilter = MouseFilterMode.Ignore;
        RectClipContent = true;
    }

    public Act1ProloguePresentationCue CurrentCue => _cue;
    public TimeSpan Duration => Act1ProloguePresentationTiming.GetDuration(_cue);

    public void Start(Act1ProloguePresentationCue cue)
    {
        _cue = cue;
        _elapsed = TimeSpan.Zero;
        Visible = true;
    }

    public void SetElapsed(TimeSpan elapsed)
    {
        _elapsed = elapsed < TimeSpan.Zero ? TimeSpan.Zero : elapsed;
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);

        if (PixelSize.X <= 0f || PixelSize.Y <= 0f)
            return;

        switch (_cue)
        {
            case Act1ProloguePresentationCue.Intro:
                DrawIntro(handle);
                break;
            case Act1ProloguePresentationCue.FadeToBlack:
                DrawFadeToBlack(handle);
                break;
            case Act1ProloguePresentationCue.FadeFromBlack:
                DrawFadeFromBlack(handle);
                break;
            case Act1ProloguePresentationCue.EyeOpen:
                DrawEyeOpen(handle);
                break;
            case Act1ProloguePresentationCue.QuickFadeToBlack:
                DrawQuickFadeToBlack(handle);
                break;
            case Act1ProloguePresentationCue.QuickFadeFromBlack:
                DrawQuickFadeFromBlack(handle);
                break;
        }
    }

    private void DrawIntro(DrawingHandleScreen handle)
    {
        var hold = Act1ProloguePresentationTiming.IntroHoldDuration;
        var fade = Act1ProloguePresentationTiming.IntroFadeDuration;
        var fadeProgress = Math.Clamp((float) ((_elapsed - hold) / fade), 0f, 1f);
        var blackOpacity = 1f - SmoothStep(fadeProgress);
        handle.DrawRect(PixelSizeBox, Color.Black.WithAlpha(blackOpacity));

        var titleFadeIn = Math.Clamp((float) (_elapsed.TotalSeconds / 0.45f), 0f, 1f);
        var titleOpacity = SmoothStep(titleFadeIn) * blackOpacity;
        if (titleOpacity <= 0f)
            return;

        var textSize = handle.GetDimensions(_titleFont, _title, UIScale);
        var position = (PixelSize - textSize) / 2f;
        handle.DrawString(_titleFont, position, _title, UIScale, Color.White.WithAlpha(titleOpacity));
    }

    private void DrawFadeToBlack(DrawingHandleScreen handle)
    {
        var duration = Act1ProloguePresentationTiming.FadeToBlackDuration;
        var progress = Math.Clamp((float) (_elapsed / duration), 0f, 1f);
        handle.DrawRect(PixelSizeBox, Color.Black.WithAlpha(SmoothStep(progress)));
    }

    private void DrawFadeFromBlack(DrawingHandleScreen handle)
    {
        var duration = Act1ProloguePresentationTiming.FadeFromBlackDuration;
        var progress = Math.Clamp((float) (_elapsed / duration), 0f, 1f);
        handle.DrawRect(PixelSizeBox, Color.Black.WithAlpha(1f - SmoothStep(progress)));
    }

    private const float EyelidEdge = 0.14f;
    private const int EyelidEdgeBands = 14;

    private void DrawEyeOpen(DrawingHandleScreen handle)
    {
        var t = (float) _elapsed.TotalSeconds;
        var closure = EvaluateEyeOpenClosure(t);
        if (closure <= 0.001f)
            return;

        if (closure >= 0.999f)
        {
            handle.DrawRect(PixelSizeBox, Color.Black);
            return;
        }

        // Лёгкая пелена расфокусировки в первые мгновения пробуждения.
        var veilAlpha = Math.Clamp(closure * 0.18f, 0f, 0.18f);
        if (veilAlpha > 0.001f)
            handle.DrawRect(PixelSizeBox, Color.Black.WithAlpha(veilAlpha));

        var box = PixelSizeBox;
        var top = box.Top;
        var bottom = box.Bottom;
        var height = bottom - top;
        var edge = height * EyelidEdge;

        var reach = closure * (height / 2f + edge);
        var solid = reach - edge;
        if (solid > 0f)
        {
            handle.DrawRect(new UIBox2(box.Left, top, box.Right, top + solid), Color.Black);
            handle.DrawRect(new UIBox2(box.Left, bottom - solid, box.Right, bottom), Color.Black);
        }

        var band = edge / EyelidEdgeBands;
        for (var i = 0; i < EyelidEdgeBands; i++)
        {
            var from = solid + band * i;
            if (from + band <= 0f)
                continue;

            var alpha = 1f - (i + 0.5f) / EyelidEdgeBands;
            var color = Color.Black.WithAlpha(alpha);
            var start = Math.Max(0f, from);
            handle.DrawRect(new UIBox2(box.Left, top + start, box.Right, top + from + band), color);
            handle.DrawRect(new UIBox2(box.Left, bottom - from - band, box.Right, bottom - start), color);
        }
    }

    private static float EvaluateEyeOpenClosure(float seconds)
    {
        if (seconds <= 0.65f)
            return 1f;
        if (seconds <= 2.05f)
            return Lerp(1f, 0.52f, SmoothStep((seconds - 0.65f) / 1.40f));
        if (seconds <= 2.65f)
            return Lerp(0.52f, 0.48f, SmoothStep((seconds - 2.05f) / 0.60f));
        if (seconds <= 3.10f)
            return Lerp(0.48f, 0.92f, SmoothStep((seconds - 2.65f) / 0.45f));
        if (seconds <= 3.85f)
            return Lerp(0.92f, 0.24f, SmoothStep((seconds - 3.10f) / 0.75f));
        if (seconds <= 4.15f)
            return Lerp(0.24f, 0.78f, SmoothStep((seconds - 3.85f) / 0.30f));
        if (seconds <= 5.20f)
            return Lerp(0.78f, 0f, SmoothStep((seconds - 4.15f) / 1.05f));
        return 0f;
    }

    public static float EvaluateEyeOpenBlur(float seconds)
    {
        if (seconds <= 2.05f)
            return 0.95f;
        if (seconds <= 2.65f)
            return Lerp(0.95f, 0.85f, SmoothStep((seconds - 2.05f) / 0.60f));
        if (seconds <= 3.10f)
            return Lerp(0.85f, 0.55f, SmoothStep((seconds - 2.65f) / 0.45f));
        if (seconds <= 3.85f)
            return Lerp(0.55f, 0.42f, SmoothStep((seconds - 3.10f) / 0.75f));
        if (seconds <= 4.15f)
            return Lerp(0.42f, 0.14f, SmoothStep((seconds - 3.85f) / 0.30f));
        if (seconds <= 5.55f)
            return Lerp(0.14f, 0f, SmoothStep((seconds - 4.15f) / 1.40f));
        return 0f;
    }

    private void DrawQuickFadeToBlack(DrawingHandleScreen handle)
    {
        var duration = Act1ProloguePresentationTiming.QuickFadeToBlackDuration;
        var progress = Math.Clamp((float) (_elapsed / duration), 0f, 1f);
        handle.DrawRect(PixelSizeBox, Color.Black.WithAlpha(SmoothStep(progress)));
    }

    private void DrawQuickFadeFromBlack(DrawingHandleScreen handle)
    {
        var duration = Act1ProloguePresentationTiming.QuickFadeFromBlackDuration;
        var progress = Math.Clamp((float) (_elapsed / duration), 0f, 1f);
        handle.DrawRect(PixelSizeBox, Color.Black.WithAlpha(1f - SmoothStep(progress)));
    }

    private static float Lerp(float start, float end, float t) => start + (end - start) * Math.Clamp(t, 0f, 1f);

    private static float SmoothStep(float value)
    {
        return value * value * (3f - 2f * value);
    }
}
