/*
 * This file is sublicensed under MIT License
 * https://github.com/space-wizards/space-station-14/blob/master/LICENSE.TXT
 */

using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Content.Shared._CE.ZLevels.Core.Components;
using Content.Shared.Chasm;
using JetBrains.Annotations;
using Robust.Shared.Audio;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;

namespace Content.Shared._CE.ZLevels.Core.EntitySystems;

public abstract partial class CESharedZLevelsSystem
{
    /// <summary>
    /// Checks whether the map is in the zLevels network. If so, returns true and the current depth + Entity of the current zLevels network.
    /// </summary>
    [PublicAPI]
    public bool TryGetMapNetwork(EntityUid mapUid, out Entity<CEZMapNetworkComponent> zLevel)
    {
        zLevel = default;
        if (_zMapQuery.TryComp(mapUid, out var zMap) &&
            zMap.NetworkUid.IsValid() &&
            !TerminatingOrDeleted(zMap.NetworkUid) &&
            _zNetworkQuery.TryComp(zMap.NetworkUid, out var cachedNetwork))
        {
            zLevel = (zMap.NetworkUid, cachedNetwork);
            return true;
        }

        // Recover from stale/missing map-side state using the authoritative network index.
        var query = EntityQueryEnumerator<CEZMapNetworkComponent>();
        while (query.MoveNext(out var networkUid, out var network))
        {
            if (!network.ZLevelByEntity.ContainsKey(mapUid))
                continue;

            zLevel = (networkUid, network);
            return true;
        }

        return false;
    }

    [PublicAPI]
    public bool IsMapInNetwork(Entity<CEZMapNetworkComponent> network, EntityUid mapUid) =>
        network.Comp.ZLevelByEntity.ContainsKey(mapUid);

    [PublicAPI]
    public bool IsSameZNetwork(MapId mapId, MapId otherMapId) =>
        mapId == otherMapId ||
        _map.TryGetMap(mapId, out var mapUid) &&
        _map.TryGetMap(otherMapId, out var otherMapUid) &&
        IsSameZNetwork(mapUid.Value, otherMapUid.Value);

    [PublicAPI]
    public bool IsSameZNetwork(EntityUid? mapUid, EntityUid otherMapUid) =>
        mapUid is { } map &&
        (map == otherMapUid ||
         TryGetMapNetwork(otherMapUid, out var network) && IsMapInNetwork(network, map));

    [PublicAPI]
    public List<EntityUid> GetAllNetworkMaps(EntityUid mapUid)
    {
        var maps = new List<EntityUid> { mapUid };
        if (!TryGetMapNetwork(mapUid, out var network) ||
            !TryGetDepthBounds(network, out var minDepth, out var maxDepth))
            return maps;

        for (var depth = minDepth; depth <= maxDepth; depth++)
        {
            if (TryGetMapAtDepth(network, depth, out var map) && map != mapUid)
                maps.Add(map);
        }

        return maps;
    }

    [PublicAPI]
    public HashSet<MapId> GetAllNetworkMapIds(MapId mapId)
    {
        var ids = new HashSet<MapId> { mapId };
        foreach (var map in GetAllNetworkMaps(_map.GetMap(mapId)))
            ids.Add(_transform.GetMapId(map));
        return ids;
    }

    [PublicAPI]
    public bool TryMapOffset(Entity<CEZMapComponent?> entity, int offset, out Entity<CEZMapComponent> output)
    {
        return TryMapOffset(entity, offset, out output, out _);
    }

    [PublicAPI]
    public bool TryMapOffset(Entity<CEZMapComponent?> entity, int offset, out Entity<CEZMapComponent> output, [NotNullWhen(true)] out MapComponent? mapComponent)
    {
        output = default;
        mapComponent = null;

        if (MapOffset(entity, offset) is not { } result)
            return false;

        if (!TryComp(result, out mapComponent))
            return false;

        output = result;
        return true;
    }

    [PublicAPI]
    public bool TryMapUp(Entity<CEZMapComponent?> inputMapUid, out Entity<CEZMapComponent> aboveMapUid) =>
        TryMapOffset(inputMapUid, 1, out aboveMapUid);

    [PublicAPI]
    public bool TryMapDown(Entity<CEZMapComponent?> inputMapUid, out Entity<CEZMapComponent> belowMapUid) =>
        TryMapOffset(inputMapUid, -1, out belowMapUid);

    [PublicAPI]
    public bool TryGetMapCoordinates(EntityUid map, Vector2 worldPosition, out MapCoordinates coordinates)
    {
        coordinates = default;
        if (!_mapQuery.TryComp(map, out var mapComp))
            return false;

        coordinates = new MapCoordinates(worldPosition, mapComp.MapId);
        return true;
    }

    [PublicAPI]
    public bool TryProjectToZMap(
        Entity<CEZMapComponent?> inputMap,
        int offset,
        Vector2 worldPosition,
        out MapCoordinates coordinates,
        out Entity<CEZMapComponent> outputMap)
    {
        coordinates = default;
        outputMap = default;
        if (!TryMapOffset(inputMap, offset, out outputMap, out var mapComp))
            return false;

        coordinates = new MapCoordinates(worldPosition, mapComp.MapId);
        return true;
    }

    /// <summary>
    /// Returns a list of all maps above the specified map. The closest map at the top is returned first.
    /// </summary>
    [PublicAPI]
    public List<EntityUid> GetAllMapsAbove(Entity<CEZMapComponent> entity)
    {
        if (!_zNetworkQuery.TryComp(entity.Comp.NetworkUid, out var network) || entity.Comp.Depth >= network.SortedMax)
            return new List<EntityUid>();

        var startIndex = entity.Comp.Depth < network.SortedMin ? 0 : entity.Comp.Depth - network.SortedMin + 1;
        var estimatedCount = network.SortedZLevels.Count - startIndex;
        var result = new List<EntityUid>(estimatedCount);
        var zLevels = network.SortedZLevels;

        for (var i = startIndex; i < zLevels.Count; i++)
        {
            var uid = zLevels[i];
            if (uid == EntityUid.Invalid)
                continue;

            if (_zMapQuery.HasComp(uid))
                result.Add(uid);
        }

        return result;
    }

    /// <summary>
    /// Returns a list of all maps above the specified map. The closest map at the top is returned first.
    /// </summary>
    [PublicAPI]
    public void GetAllMapsAbove(Entity<CEZMapComponent> entity, List<EntityUid> result)
    {
        result.Clear();

        if (!_zNetworkQuery.TryComp(entity.Comp.NetworkUid, out var network) || entity.Comp.Depth >= network.SortedMax)
            return;

        var startIndex = entity.Comp.Depth < network.SortedMin ? 0 : entity.Comp.Depth - network.SortedMin + 1;
        var zLevels = network.SortedZLevels;

        for (var i = startIndex; i < zLevels.Count; i++)
        {
            var uid = zLevels[i];

            if (uid.IsValid() && _zMapQuery.HasComp(uid))
                result.Add(uid);
        }
    }

    /// <summary>
    /// Returns a list of all maps below the specified map. The closest map at the bottom is returned first.
    /// </summary>
    [PublicAPI]
    public List<EntityUid> GetAllMapsBelow(Entity<CEZMapComponent> entity)
    {
        if (!_zNetworkQuery.TryComp(entity.Comp.NetworkUid, out var network) || entity.Comp.Depth <= network.SortedMin)
            return new List<EntityUid>();

        var endIndex = entity.Comp.Depth - network.SortedMin;
        var result = new List<EntityUid>(endIndex);
        var zLevels = network.SortedZLevels;

        // Iterate backwards for nearest-first ordering.
        for (var i = endIndex - 1; i >= 0; i--)
        {
            var uid = zLevels[i];
            if (uid == EntityUid.Invalid)
                continue;

            if (_zMapQuery.HasComp(uid))
                result.Add(uid);
        }

        return result;
    }

    [PublicAPI]
    public bool TryGetDepthBounds(Entity<CEZMapNetworkComponent> network, out int minDepth, out int maxDepth)
    {
        minDepth = int.MaxValue;
        maxDepth = int.MinValue;
        foreach (var (depth, map) in network.Comp.ZLevels)
        {
            if (!map.HasValue)
                continue;

            minDepth = Math.Min(minDepth, depth);
            maxDepth = Math.Max(maxDepth, depth);
        }

        return minDepth != int.MaxValue;
    }

    [PublicAPI]
    public bool TryGetMapAtDepth(Entity<CEZMapNetworkComponent> network, int depth, out EntityUid map)
    {
        map = EntityUid.Invalid;
        if (!network.Comp.ZLevels.TryGetValue(depth, out var mapUid) || mapUid is not { } resolved)
            return false;

        map = resolved;
        return true;
    }

    [PublicAPI]
    public bool TryGetMapAtDepth(
        Entity<CEZMapNetworkComponent> network,
        int depth,
        out EntityUid map,
        [NotNullWhen(true)] out MapComponent? mapComp)
    {
        mapComp = null;
        return TryGetMapAtDepth(network, depth, out map) && _mapQuery.TryComp(map, out mapComp);
    }

    private Entity<CEZMapComponent>? MapOffset(Entity<CEZMapComponent?> entity, int offset)
    {
        // Transit map fuckery! Woo!
        if (offset != 0 && entity.Comp is null && !_zMapQuery.HasComp(entity) &&
            TryComp<CEZTransitMapComponent>(entity, out var transit))
        {
            var anchor = offset < 0 ? transit.LowerMap : transit.UpperMap;
            if (anchor is not { } anchorUid || TerminatingOrDeleted(anchorUid))
                return null;

            var remaining = offset < 0 ? offset + 1 : offset - 1;
            if (remaining == 0)
            {
                return _zMapQuery.TryComp(anchorUid, out var anchorComp)
                    ? (anchorUid, anchorComp)
                    : null;
            }

            return MapOffset(new Entity<CEZMapComponent?>(anchorUid, null), remaining);
        }

        if (!Resolve(entity, ref entity.Comp, false))
            return null;

        var target = offset switch
        {
            1 => entity.Comp.MapAbove,
            -1 => entity.Comp.MapBelow,
            _ => null,
        };

        if (target is not null && _zMapQuery.TryComp(target.Value, out var component))
            return (target.Value, component);

        if (_zNetworkQuery.TryComp(entity.Comp.NetworkUid, out var network) &&
            network.ZLevels.TryGetValue(entity.Comp.Depth + offset, out var targetId) &&
            _zMapQuery.TryComp(targetId, out var comp))
            return (targetId.Value, comp);

        if (!TryGetMapNetwork(entity.Owner, out var recoveredNetwork) ||
            !recoveredNetwork.Comp.ZLevelByEntity.TryGetValue(entity.Owner, out var recoveredDepth) ||
            !recoveredNetwork.Comp.ZLevels.TryGetValue(recoveredDepth + offset, out var recoveredTarget) ||
            !_zMapQuery.TryComp(recoveredTarget, out var recoveredComp))
            return null;

        return (recoveredTarget.Value, recoveredComp);
    }
}
