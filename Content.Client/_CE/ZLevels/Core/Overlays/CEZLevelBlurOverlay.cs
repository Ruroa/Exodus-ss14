using System.Numerics;
using Content.Client.Viewport;
using Robust.Client.Graphics;
using Robust.Shared.Enums;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;

namespace Content.Client._CE.ZLevels.Core.Overlays;

public sealed partial class CEZLevelBlurOverlay : Overlay
{
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private IEntityManager _entities = default!;

    private readonly ShaderInstance _blurShader;
    private readonly ProtoId<ShaderPrototype> _shaderId = "CEZBlur";

    public override bool RequestScreenTexture => true;
    public override OverlaySpace Space => OverlaySpace.WorldSpace;

    public CEZLevelBlurOverlay()
    {
        IoCManager.InjectDependencies(this);
        _blurShader = _prototypes.Index(_shaderId).InstanceUnique();
    }

    protected override bool BeforeDraw(in OverlayDrawArgs args)
    {
        return args.Viewport.Eye is ScalingViewport.ZEye eye && eye.Depth < 0 && args.MapId != MapId.Nullspace;
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        if (ScreenTexture == null || args.Viewport.Eye == null)
            return;

        var ambient = new Vector3(0, 0, 1);
        if (_entities.TryGetComponent<MapLightComponent>(args.MapUid, out var mapLight))
        {
            ambient = new Vector3(mapLight.AmbientLightColor.R, mapLight.AmbientLightColor.G, mapLight.AmbientLightColor.B);
        }

        _blurShader.SetParameter("SCREEN_TEXTURE", ScreenTexture);
        _blurShader.SetParameter("BLUR_COLOR", ambient);
        args.WorldHandle.UseShader(_blurShader);
        args.WorldHandle.DrawRect(args.WorldBounds, Color.White);
        args.WorldHandle.UseShader(null);
    }
}
