using System.Linq;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;

namespace Content.Server.Maps.Systems;

/// <summary>
/// Ensures each server map has an aligned tile grid for every supported Z level.
/// Missing levels start with a copy of the ground grid's tile layout when one exists.
/// </summary>
public sealed class ZLevelMapSystem : EntitySystem
{
    private const int MinimumLevel = -5;
    private const int MaximumLevel = 5;

    [Dependency] private readonly IMapManager _mapManager = default!;
    [Dependency] private readonly SharedMapSystem _mapSystem = default!;
    [Dependency] private readonly SharedTransformSystem _transformSystem = default!;

    private readonly HashSet<MapId> _pendingMaps = new();

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<MapCreatedEvent>(OnMapCreated);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_pendingMaps.Count == 0)
            return;

        foreach (var mapId in _pendingMaps.ToArray())
        {
            _pendingMaps.Remove(mapId);
            if (_mapManager.MapExists(mapId))
                EnsureLevels(mapId);
        }
    }

    private void OnMapCreated(MapCreatedEvent ev)
    {
        _pendingMaps.Add(ev.MapId);
    }

    private void EnsureLevels(MapId mapId)
    {
        var grids = _mapManager.GetAllGrids(mapId).ToArray();
        var existingLevels = grids
            .Select(grid => _transformSystem.GetMapCoordinates(grid.Owner).Z)
            .ToHashSet();

        var groundCandidates = grids
            .Where(grid => _transformSystem.GetMapCoordinates(grid.Owner).Z == 0)
            .ToArray();

        var hasSourceGrid = groundCandidates.Length > 0;
        var sourceGrid = hasSourceGrid
            ? groundCandidates.OrderByDescending(grid => _mapSystem.GetAllTiles(grid.Owner, grid.Comp).Count()).First()
            : default;

        var sourceTiles = hasSourceGrid
            ? _mapSystem.GetAllTiles(sourceGrid.Owner, sourceGrid.Comp)
                .Select(tile => (tile.GridIndices, tile.Tile))
                .ToList()
            : new List<(Robust.Shared.Maths.Vector2i GridIndices, Tile Tile)>();

        var mapEntity = _mapSystem.GetMap(mapId);
        for (var level = MinimumLevel; level <= MaximumLevel; level++)
        {
            if (existingLevels.Contains(level))
                continue;

            var floor = _mapManager.CreateGridEntity(mapId);
            var xform = Transform(floor.Owner);
            var floorEntity = (floor.Owner, xform, MetaData(floor.Owner));

            if (hasSourceGrid)
            {
                var sourceXform = Transform(sourceGrid.Owner);
                _transformSystem.SetCoordinates(
                    floorEntity,
                    new EntityCoordinates(mapEntity, sourceXform.LocalPosition, level),
                    rotation: sourceXform.LocalRotation,
                    unanchor: false);
            }
            else
            {
                _transformSystem.SetCoordinates(
                    floorEntity,
                    new EntityCoordinates(mapEntity, xform.LocalPosition, level),
                    unanchor: false);
            }

            if (sourceTiles.Count > 0)
                _mapSystem.SetTiles(floor, sourceTiles);
        }
    }
}
