using Content.Client._CE.ZLevels.Core.Overlays;
using Content.Shared._CE.ZLevels.Core.EntitySystems;
using Robust.Client.Graphics;

namespace Content.Client._CE.ZLevels.Core;

public sealed class CEClientZLevelsSystem : CESharedZLevelsSystem
{
    [Dependency] private IOverlayManager _overlays = default!;

    public override void Initialize()
    {
        base.Initialize();
        _overlays.AddOverlay(new CEZLevelBlurOverlay());
    }

    public override void Shutdown()
    {
        base.Shutdown();
        _overlays.RemoveOverlay<CEZLevelBlurOverlay>();
    }
}
