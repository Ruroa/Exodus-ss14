/*
 * This file is sublicensed under MIT License
 * https://github.com/space-wizards/space-station-14/blob/master/LICENSE.TXT
 */

using System.Linq;
using Content.Server._CE.ZLevels.PVS;
using Content.Shared._CE.ZLevels.Core.Components;
using JetBrains.Annotations;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;

namespace Content.Server._CE.ZLevels.Core;

public sealed partial class CEZLevelsSystem
{
    /// <summary>
    /// Creates a new zLevel Map Network entity
    /// </summary>
    [PublicAPI]
    public Entity<CEZMapNetworkComponent> CreateMapNetwork(ComponentRegistry? components = null)
    {
        var ent = Spawn();
        try
        {
            var zLevel = EnsureComp<CEZMapNetworkComponent>(ent);
            EnsureComp<CEPvsOverrideComponent>(ent);
            zLevel.Components = components ?? new ComponentRegistry();
            return (ent, zLevel);
        }
        catch
        {
            QueueDel(ent);
            throw;
        }
    }

    /// <summary>
    /// Attempts to add the specified maps to the zNetwork network at the specified depths
    /// </summary>
    [PublicAPI]
    public bool TryAddMapsIntoNetwork(Entity<CEZMapNetworkComponent> network, Dictionary<EntityUid, int> maps)
    {
        if (!CanAddMapsIntoNetwork(network, maps))
            return false;

        foreach (var (mapUid, depth) in maps)
        {
            network.Comp.ZLevels[depth] = mapUid;
            network.Comp.ZLevelByEntity[mapUid] = depth;
            var levelMapComponent = EnsureComp<CEZMapComponent>(mapUid);
            levelMapComponent.Depth = depth;
            levelMapComponent.NetworkUid = network;
        }

        // Resolve every neighbour only after the complete batch has been added. This avoids
        // order-dependent one-way links when multiple maps are attached together.
        foreach (var (mapUid, depth) in maps)
        {
            var levelMapComponent = Comp<CEZMapComponent>(mapUid);
            levelMapComponent.MapAbove = network.Comp.ZLevels.GetValueOrDefault(depth + 1);
            levelMapComponent.MapBelow = network.Comp.ZLevels.GetValueOrDefault(depth - 1);
            Dirty(mapUid, levelMapComponent);
        }

        RebuildSortedCache(network);
        Dirty(network);

        foreach (var (mapUid, depth) in maps)
        {
            var ev = new CEMapAddedIntoZNetworkEvent(network, depth);
            RaiseLocalEvent(mapUid, ref ev);
        }

        RaiseLocalEvent(network, new CEZLevelMapNetworkUpdatedEvent());
        RefreshViewersForNetwork(network);

        return true;
    }

    private bool CanAddMapsIntoNetwork(Entity<CEZMapNetworkComponent> network, Dictionary<EntityUid, int> maps)
    {
        var seenMaps = new HashSet<EntityUid>();
        var seenDepths = new HashSet<int>();

        foreach (var (mapUid, depth) in maps)
        {
            if (!seenMaps.Add(mapUid) || !seenDepths.Add(depth))
            {
                Log.Error($"Failed to add maps to ZLevelNetwork {network}: duplicate map or depth in the request.");
                return false;
            }

            if (!TryComp<MapComponent>(mapUid, out _))
            {
                Log.Error($"Failed to add map {mapUid} to ZLevelNetwork {network}: entity is not a map.");
                return false;
            }

            if (network.Comp.ZLevels.ContainsKey(depth) || network.Comp.ZLevelByEntity.ContainsKey(mapUid))
            {
                Log.Error($"Failed to add map {mapUid} at depth {depth} to ZLevelNetwork {network}: map or depth is already present.");
                return false;
            }

            if (TryGetMapNetwork(mapUid, out var otherNetwork))
            {
                Log.Error($"Failed to add map {mapUid} to ZLevelNetwork {network}: map already belongs to {otherNetwork}.");
                return false;
            }
        }

        return true;
    }

    private void OnMapRemoved(MapRemovedEvent args)
    {
        var query = EntityQueryEnumerator<CEZMapNetworkComponent>();
        while (query.MoveNext(out var networkUid, out var network))
        {
            if (!network.ZLevelByEntity.Remove(args.Uid, out var depth))
                continue;

            network.ZLevels.Remove(depth);
            if (network.ZLevels.TryGetValue(depth + 1, out var above) &&
                above is { } aboveUid &&
                TryComp<CEZMapComponent>(aboveUid, out var aboveComp))
            {
                aboveComp.MapBelow = null;
                Dirty(aboveUid, aboveComp);
            }

            if (network.ZLevels.TryGetValue(depth - 1, out var below) &&
                below is { } belowUid &&
                TryComp<CEZMapComponent>(belowUid, out var belowComp))
            {
                belowComp.MapAbove = null;
                Dirty(belowUid, belowComp);
            }

            var networkEnt = new Entity<CEZMapNetworkComponent>(networkUid, network);
            if (network.ZLevels.Count == 0)
            {
                QueueDel(networkUid);
                continue;
            }

            RebuildSortedCache(networkEnt);
            Dirty(networkEnt);
            RaiseLocalEvent(networkUid, new CEZLevelMapNetworkUpdatedEvent());
            RefreshViewersForNetwork(networkEnt);
        }
    }

    /// <summary>
    /// Deletes a map z-network: queues deletion of all maps in the network, then the network entity itself.
    /// </summary>
    [PublicAPI]
    public void DeleteMapNetwork(EntityUid networkUid)
    {
        if (!TryComp<CEZMapNetworkComponent>(networkUid, out var zNet))
        {
            Log.Error($"CEZLevelsSystem: entity {networkUid} does not have CEZLevelsNetworkComponent.");
            return;
        }

        foreach (var (_, mapUid) in zNet.ZLevels)
        {
            if (mapUid != null)
                QueueDel(mapUid.Value);
        }

        QueueDel(networkUid);
    }

    private void RebuildSortedCache(Entity<CEZMapNetworkComponent> network)
    {
        var levels = network.Comp.ZLevels;
        network.Comp.SortedZLevels.Clear();
        if (levels.Count == 0)
        {
            network.Comp.SortedMin = 0;
            network.Comp.SortedMax = 0;
            return;
        }

        network.Comp.SortedMin = levels.Keys.Min();
        network.Comp.SortedMax = levels.Keys.Max();
        for (var depth = network.Comp.SortedMin; depth <= network.Comp.SortedMax; depth++)
            network.Comp.SortedZLevels.Add(levels.GetValueOrDefault(depth) ?? EntityUid.Invalid);
    }
}

/// <summary>
/// Called on ZLevel Network Entity, when maps added or removed from network
/// </summary>
public sealed class CEZLevelMapNetworkUpdatedEvent : EntityEventArgs;

/// <summary>
/// Called on map, when it added to ZNetwork
/// </summary>
[ByRefEvent]
public readonly struct CEMapAddedIntoZNetworkEvent(Entity<CEZMapNetworkComponent> network, int depth)
{
    public readonly Entity<CEZMapNetworkComponent> Network = network;
    public readonly int Depth = depth;
}
