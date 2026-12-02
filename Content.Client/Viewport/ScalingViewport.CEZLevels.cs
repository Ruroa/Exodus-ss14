using System.Linq;
using System.Numerics;
using Content.Client._CE.ZLevels.Core;
using Content.Shared._CE.ZLevels.Core.Components;
using Content.Shared.Maps;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Graphics;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;

namespace Content.Client.Viewport;

public sealed partial class ScalingViewport
{
    private const int MaxRenderedLevelsBelow = 5;
    private const float ZLevelScreenOffset = 0.7f;

    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IEyeManager _eyeManager = default!;
    [Dependency] private ITileDefinitionManager _tileDefinitions = default!;

    private SharedMapSystem? _mapSystem;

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

        _mapSystem ??= _entityManager.System<SharedMapSystem>();
        var zLevelsSystem = _entityManager.System<CEClientZLevelsSystem>();
        var levels = new List<(EntityUid Map, int Depth)> { (currentMap, 0) };
        var checkingMap = currentMap;
        for (var depth = -1; depth >= -MaxRenderedLevelsBelow; depth--)
        {
            if (!zLevelsSystem.TryMapOffset(checkingMap, -1, out var belowMap))
                break;

            if (!_entityManager.HasComponent<CEZMapComponent>(belowMap))
                break;

            levels.Add((belowMap, depth));
            checkingMap = belowMap;
            if (!TryFindEmptyTiles(checkingMap))
                break;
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

                    var rotation = fallbackEye.Rotation * -1;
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

    /// <summary>Returns true if this screen area contains an empty or transparent tile.</summary>
    private bool TryFindEmptyTiles(EntityUid mapUid)
    {
        if (!_entityManager.TryGetComponent<TransformComponent>(mapUid, out var xform))
            return true;

        var drawBox = GetDrawBox();
        var mapId = xform.MapID;
        var corners = new[]
        {
            _eyeManager.ScreenToMap(drawBox.BottomLeft).Position,
            _eyeManager.ScreenToMap(drawBox.BottomRight).Position,
            _eyeManager.ScreenToMap(drawBox.TopLeft).Position,
            _eyeManager.ScreenToMap(drawBox.TopRight).Position,
        };

        var minX = corners.Min(point => point.X);
        var minY = corners.Min(point => point.Y);
        var maxX = corners.Max(point => point.X);
        var maxY = corners.Max(point => point.Y);
        var bottomLeft = new MapCoordinates(new Vector2(minX, minY), mapId);
        var topRight = new MapCoordinates(new Vector2(maxX, maxY), mapId);

        if (_mapSystem == null || !_mapSystem.TryFindGridAt(mapUid, bottomLeft.Position, out var gridUid, out var grid))
            return true;

        var tileBottomLeft = _mapSystem.TileIndicesFor(gridUid, grid, bottomLeft);
        var tileTopRight = _mapSystem.TileIndicesFor(gridUid, grid, topRight);
        for (var x = tileBottomLeft.X - 1; x <= tileTopRight.X + 1; x++)
        {
            for (var y = tileBottomLeft.Y - 1; y <= tileTopRight.Y + 1; y++)
            {
                var tile = _mapSystem.GetTileRef(gridUid, grid, new Vector2i(x, y));
                var definition = (ContentTileDefinition) _tileDefinitions[tile.Tile.TypeId];
                if (definition.Transparent || tile.Tile.IsEmpty)
                    return true;
            }
        }

        return false;
    }

    public sealed partial class ZEye(int depth) : Robust.Shared.Graphics.Eye
    {
        public int Depth = depth;
    }
}
