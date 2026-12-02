using System.Linq;
using Content.Shared._CE.ZLevels.Core.Components;
using Content.Shared._CE.ZLevels.Core.EntitySystems;
using Content.Shared._CE.ZLevels.Core.Events;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;

namespace Content.Server.Maps.Systems;

/// <summary>
/// Creates independent map entities for each floor and links them into a CrystalEdge-style
/// vertical map network. The original ground grid is used only to align empty grids on the new floors.
/// </summary>
public sealed class ZLevelMapSystem : CESharedZLevelsSystem
{
    private const int MinimumLevel = -5;
    private const int MaximumLevel = 5;

    [Dependency] private readonly IMapManager _mapManager = default!;
    [Dependency] private readonly SharedMapSystem _mapSystem = default!;
    [Dependency] private readonly SharedTransformSystem _transformSystem = default!;
    [Dependency] private readonly MetaDataSystem _metaDataSystem = default!;

    private readonly HashSet<MapId> _pendingMaps = new();
    private bool _creatingLevels;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<MapCreatedEvent>(OnMapCreated);
        SubscribeLocalEvent<CEZMapComponent, EntityTerminatingEvent>(OnZMapTerminating);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        foreach (var mapId in _pendingMaps.ToArray())
        {
            _pendingMaps.Remove(mapId);
            if (_mapManager.MapExists(mapId))
                EnsureLevels(mapId);
        }
    }

    private void OnMapCreated(MapCreatedEvent ev)
    {
        if (!_creatingLevels)
            _pendingMaps.Add(ev.MapId);
    }

    private void OnZMapTerminating(Entity<CEZMapComponent> ent, ref EntityTerminatingEvent args)
    {
        var networkUid = ent.Comp.NetworkUid;
        if (TerminatingOrDeleted(networkUid) || !TryComp<CEZMapNetworkComponent>(networkUid, out var network))
            return;

        foreach (var mapUid in network.ZLevels.Values)
        {
            if (mapUid != ent.Owner && !TerminatingOrDeleted(mapUid))
                QueueDel(mapUid);
        }

        QueueDel(networkUid);
    }

    private void EnsureLevels(MapId mapId)
    {
        var rootMap = _mapSystem.GetMap(mapId);
        if (HasComp<CEZMapComponent>(rootMap))
            return;

        var grids = _mapManager.GetAllGrids(mapId).ToArray();
        var groundCandidates = grids
            .Where(grid => _transformSystem.GetMapCoordinates(grid.Owner).Z == 0)
            .ToArray();

        if (groundCandidates.Length == 0)
            return;

        var sourceGrid = groundCandidates
            .OrderByDescending(grid => _mapSystem.GetAllTiles(grid.Owner, grid.Comp).Count())
            .First();

        var network = Spawn();
        var networkComp = EnsureComp<CEZMapNetworkComponent>(network);
        networkComp.RootMap = rootMap;

        var levels = new Dictionary<int, EntityUid>
        {
            [0] = rootMap,
        };

        _creatingLevels = true;
        try
        {
            for (var depth = MinimumLevel; depth <= MaximumLevel; depth++)
            {
                if (depth == 0)
                    continue;

                var mapUid = _mapSystem.CreateMap(out var levelMapId, runMapInit: false);
                var levelGrid = _mapManager.CreateGridEntity(levelMapId);
                var levelMap = _mapSystem.GetMap(levelMapId);

                var sourceXform = Transform(sourceGrid.Owner);
                var gridXform = Transform(levelGrid.Owner);
                _transformSystem.SetCoordinates(
                    (levelGrid.Owner, gridXform, MetaData(levelGrid.Owner)),
                    new EntityCoordinates(levelMap, sourceXform.LocalPosition),
                    rotation: sourceXform.LocalRotation,
                    unanchor: false);

                _metaDataSystem.SetEntityName(mapUid, $"{MetaData(rootMap).EntityName} [{depth:+#;-#;0}]");
                levels.Add(depth, mapUid);
                _mapSystem.InitializeMap(levelMapId);
            }
        }
        finally
        {
            _creatingLevels = false;
        }

        var mapsByEntity = levels.ToDictionary(pair => pair.Value, pair => pair.Key);
        TryAddMapsIntoNetwork(network, mapsByEntity);
    }

    /// <summary>Adds maps to a stack and keeps depth indexes and adjacent-map links in sync.</summary>
    public bool TryAddMapsIntoNetwork(EntityUid networkUid, IReadOnlyDictionary<EntityUid, int> maps)
    {
        if (!TryComp<CEZMapNetworkComponent>(networkUid, out var network))
            return false;

        var requestedDepths = new HashSet<int>();
        foreach (var (mapUid, depth) in maps)
        {
            if (!HasComp<MapComponent>(mapUid) || network.ZLevels.ContainsKey(depth) ||
                network.ZLevelByEntity.ContainsKey(mapUid) || HasComp<CEZMapComponent>(mapUid) ||
                !requestedDepths.Add(depth))
                return false;
        }

        foreach (var (mapUid, depth) in maps)
        {
            network.ZLevels.Add(depth, mapUid);
            network.ZLevelByEntity[mapUid] = depth;

            var zMap = EnsureComp<CEZMapComponent>(mapUid);
            zMap.NetworkUid = networkUid;
            zMap.Depth = depth;
            zMap.MapBelow = network.ZLevels.TryGetValue(depth - 1, out var mapBelow) ? mapBelow : null;
            zMap.MapAbove = network.ZLevels.TryGetValue(depth + 1, out var mapAbove) ? mapAbove : null;
            Dirty(mapUid, zMap);

            if (zMap.MapBelow is { } belowUid && TryComp<CEZMapComponent>(belowUid, out var below))
            {
                below.MapAbove = mapUid;
                Dirty(belowUid, below);
            }

            if (zMap.MapAbove is { } aboveUid && TryComp<CEZMapComponent>(aboveUid, out var above))
            {
                above.MapBelow = mapUid;
                Dirty(aboveUid, above);
            }

            var addedEvent = new CEMapAddedIntoZNetworkEvent(networkUid, depth);
            RaiseLocalEvent(mapUid, ref addedEvent);
        }

        RebuildSortedCache(network);
        RaiseLocalEvent(networkUid, new CEZLevelMapNetworkUpdatedEvent(networkUid));
        return true;
    }

    /// <summary>Detaches maps from a network without deleting the map entities.</summary>
    public bool TryRemoveMapsFromNetwork(EntityUid networkUid, IReadOnlyCollection<EntityUid> maps)
    {
        if (!TryComp<CEZMapNetworkComponent>(networkUid, out var network))
            return false;

        // The root owns cleanup of the generated stack when it is deleted.
        if (maps.Contains(network.RootMap))
            return false;

        var removed = new List<(EntityUid Map, int Depth)>();
        foreach (var mapUid in maps)
        {
            if (!network.ZLevelByEntity.TryGetValue(mapUid, out var depth))
                continue;

            network.ZLevels.Remove(depth);
            network.ZLevelByEntity.Remove(mapUid);
            removed.Add((mapUid, depth));
        }

        foreach (var (mapUid, depth) in removed)
        {
            if (network.ZLevels.TryGetValue(depth + 1, out var above) && TryComp<CEZMapComponent>(above, out var aboveComp))
            {
                aboveComp.MapBelow = null;
                Dirty(above, aboveComp);
            }

            if (network.ZLevels.TryGetValue(depth - 1, out var below) && TryComp<CEZMapComponent>(below, out var belowComp))
            {
                belowComp.MapAbove = null;
                Dirty(below, belowComp);
            }

            if (HasComp<CEZMapComponent>(mapUid))
            {
                RemComp<CEZMapComponent>(mapUid);
                var removedEvent = new CEMapRemovedFromZNetworkEvent(networkUid, depth);
                RaiseLocalEvent(mapUid, ref removedEvent);
            }
        }

        RebuildSortedCache(network);
        RaiseLocalEvent(networkUid, new CEZLevelMapNetworkUpdatedEvent(networkUid));
        return removed.Count == maps.Count;
    }

    private static void RebuildSortedCache(CEZMapNetworkComponent network)
    {
        network.SortedZLevels.Clear();
        if (network.ZLevels.Count == 0)
        {
            network.SortedMin = 0;
            network.SortedMax = 0;
            return;
        }

        network.SortedMin = network.ZLevels.Keys.Min();
        network.SortedMax = network.ZLevels.Keys.Max();
        for (var depth = network.SortedMin; depth <= network.SortedMax; depth++)
        {
            network.SortedZLevels.Add(network.ZLevels.TryGetValue(depth, out var mapUid)
                ? mapUid
                : EntityUid.Invalid);
        }
    }
}
