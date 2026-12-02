using Content.Client._CE.ZLevels.Core;
using Content.Shared._CE.ZLevels.Core.Components;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Graphics;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;

namespace Content.Client.Viewport;

public sealed partial class ScalingViewport
{
    private const float ZLevelScreenOffset = 0.7f;

    [Dependency] private IPlayerManager _player = default!;

    private void RenderZLevels(IClydeViewport viewport)
    {
        var fallbackEye = _eye;
        if (fallbackEye is null ||
            _player.LocalEntity is not { } player ||
            !_entityManager.TryGetComponent<CEZLevelViewerComponent>(player, out _) ||
            !_entityManager.TryGetComponent<TransformComponent>(player, out var playerXform) ||
            playerXform.MapUid is not { } currentMap ||
            fallbackEye.Position.MapId != playerXform.MapID ||
            !_entityManager.HasComponent<CEZMapComponent>(currentMap))
        {
            viewport.Eye = fallbackEye;
            viewport.Render();
            return;
        }

        var zLevelsSystem = _entityManager.System<CEClientZLevelsSystem>();
        var levels = new List<(EntityUid Map, int Depth)> { (currentMap, 0) };
        if (zLevelsSystem.TryMapOffset(currentMap, -1, out var belowMap) &&
            _entityManager.HasComponent<CEZMapComponent>(belowMap))
        {
            levels.Add((belowMap, -1));
        }

        levels.Reverse();
        var first = true;
        var clearColor = viewport.ClearColor;
        try
        {
            foreach (var (mapUid, depth) in levels)
            {
                if (mapUid == currentMap)
                {
                    viewport.Eye = fallbackEye;
                }
                else
                {
                    if (!_entityManager.TryGetComponent<MapComponent>(mapUid, out var mapComp))
                        continue;

                    Angle rotation = fallbackEye.Rotation * -1;
                    var offset = rotation.ToWorldVec() * ZLevelScreenOffset * depth;
                    viewport.Eye = new ZEye(depth)
                    {
                        Position = new MapCoordinates(fallbackEye.Position.Position, mapComp.MapId),
                        DrawFov = false,
                        DrawLight = fallbackEye.DrawLight,
                        Offset = fallbackEye.Offset + offset,
                        Rotation = fallbackEye.Rotation,
                        Scale = fallbackEye.Scale,
                    };
                }

                viewport.ClearColor = first ? Color.Black : null;
                first = false;
                viewport.Render();
            }
        }
        finally
        {
            viewport.Eye = fallbackEye;
            viewport.ClearColor = clearColor;
        }
    }

    public sealed partial class ZEye(int depth) : Robust.Shared.Graphics.Eye
    {
        public int Depth = depth;
    }
}
