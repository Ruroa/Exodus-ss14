using Content.Shared._CE.ZLevels.Core.Components;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;

namespace Content.Shared._CE.ZLevels.Core.EntitySystems;

/// <summary>
/// Shared map-network queries used by client rendering, server transitions, and mapping tools.
/// Levels are separate maps; this system never moves or edits entities on another level.
/// </summary>
public abstract class CESharedZLevelsSystem : EntitySystem
{
    [Dependency] private readonly SharedTransformSystem _transform = default!;

    public bool TryGetMapNetwork(EntityUid mapUid, out Entity<CEZMapNetworkComponent> network)
    {
        network = default;
        if (!TryComp<CEZMapComponent>(mapUid, out var zMap) ||
            TerminatingOrDeleted(zMap.NetworkUid) ||
            !TryComp<CEZMapNetworkComponent>(zMap.NetworkUid, out var networkComp))
            return false;

        network = (zMap.NetworkUid, networkComp);
        return true;
    }

    public bool TryGetMapAtDepth(EntityUid mapUid, int depth, out EntityUid targetMap)
    {
        targetMap = EntityUid.Invalid;
        if (TryGetMapNetwork(mapUid, out var network) && network.Comp.ZLevels.TryGetValue(depth, out targetMap))
            return !TerminatingOrDeleted(targetMap) && HasComp<CEZMapComponent>(targetMap);

        return TryComp<CEZMapComponent>(mapUid, out var current) &&
               TryMapOffset(mapUid, depth - current.Depth, out targetMap);
    }

    public bool TryMapOffset(EntityUid mapUid, int offset, out EntityUid targetMap)
    {
        targetMap = EntityUid.Invalid;
        if (!HasComp<CEZMapComponent>(mapUid))
            return false;

        var step = Math.Sign(offset);
        targetMap = mapUid;
        for (var i = 0; i < Math.Abs(offset); i++)
        {
            if (!TryComp<CEZMapComponent>(targetMap, out var current))
                return false;

            var next = step > 0 ? current.MapAbove : current.MapBelow;
            if (next is not { } nextMap || TerminatingOrDeleted(nextMap))
            {
                targetMap = EntityUid.Invalid;
                return false;
            }

            targetMap = nextMap;
        }

        return true;
    }

    public bool TryGetZLevelOffset(EntityUid mapA, EntityUid mapB, out int offset)
    {
        offset = 0;
        if (!TryComp<CEZMapComponent>(mapA, out var a) || !TryComp<CEZMapComponent>(mapB, out var b))
            return false;

        offset = b.Depth - a.Depth;
        return TryMapOffset(mapA, offset, out var targetMap) && targetMap == mapB;
    }

    /// <summary>Moves an entity to another map while preserving its map-space position.</summary>
    public bool TryMoveEntityToDepth(EntityUid entity, int depth)
    {
        var currentMap = Transform(entity).MapUid;
        if (currentMap is not { } mapUid ||
            !TryGetMapAtDepth(mapUid, depth, out var targetMap) ||
            !TryComp<MapComponent>(targetMap, out var mapComponent))
            return false;

        var coordinates = _transform.GetMapCoordinates(entity);
        _transform.SetMapCoordinates(entity, new MapCoordinates(coordinates.Position, mapComponent.MapId));
        return true;
    }

    public bool TryMoveEntityByOffset(EntityUid entity, int offset)
    {
        if (Transform(entity).MapUid is not { } mapUid ||
            !TryComp<CEZMapComponent>(mapUid, out var zMap))
            return false;

        return TryMoveEntityToDepth(entity, zMap.Depth + offset);
    }
}
