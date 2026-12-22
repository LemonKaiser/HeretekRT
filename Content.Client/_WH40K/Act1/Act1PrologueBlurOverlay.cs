using System;
using Robust.Client.Graphics;
using Robust.Shared.Enums;
using Robust.Shared.Prototypes;

namespace Content.Client._WH40K.Act1;

/// <summary>
/// Full-screen subtle defocus blur played during the Act I cryo awakening eye-open animation.
/// </summary>
public sealed partial class Act1PrologueBlurOverlay : Overlay
{
    private static readonly ProtoId<ShaderPrototype> BlurShader = "HeretekAct1CryoBlur";

    [Dependency] private IPrototypeManager _prototypes = default!;

    private readonly ShaderInstance _shader;

    public float BlurStrength { get; set; }

    public Act1PrologueBlurOverlay()
    {
        IoCManager.InjectDependencies(this);
        _shader = _prototypes.Index(BlurShader).Instance().Duplicate();
    }

    public override OverlaySpace Space => OverlaySpace.WorldSpace;
    public override bool RequestScreenTexture => true;

    protected override bool BeforeDraw(in OverlayDrawArgs args) => BlurStrength > 0.001f;

    protected override void Draw(in OverlayDrawArgs args)
    {
        if (ScreenTexture == null)
            return;

        _shader.SetParameter("SCREEN_TEXTURE", ScreenTexture);
        _shader.SetParameter("blurStrength", Math.Clamp(BlurStrength, 0f, 1f));
        args.WorldHandle.UseShader(_shader);
        args.WorldHandle.DrawRect(args.WorldBounds, Color.White);
        args.WorldHandle.UseShader(null);
    }
}
