using System.Numerics;
using Content.Shared._CE.ZLevels.Core.Components;
using Content.Shared._CE.ZLevels.Core.Events;
using Robust.Server.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server.Maps.Systems;

/// <summary>Maintains PVS eyes on the separate map entities visible around each player.</summary>
public sealed class CEZLevelsViewerSystem : EntitySystem
{
    private const int MaxLevelsBelow = 1;
    private const int MaxLevelsAbove = 1;

    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly TransformSystem _transform = default!;
    [Dependency] private readonly ViewSubscriberSystem _viewSubscriber = default!;

    private readonly EntProtoId _eyePrototype = "CEZLevelEye";
    private TimeSpan _nextUpdate = TimeSpan.Zero;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<PlayerAttachedEvent>(OnPlayerAttached);
        SubscribeLocalEvent<PlayerDetachedEvent>(OnPlayerDetached);
        SubscribeLocalEvent<CEZLevelViewerComponent, MapUidChangedEvent>(OnMapChanged);
        SubscribeLocalEvent<CEZLevelMapNetworkUpdatedEvent>(OnNetworkUpdated);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        if (_timing.CurTime < _nextUpdate)
            return;

        _nextUpdate = _timing.CurTime + TimeSpan.FromSeconds(1);
        var query = EntityQueryEnumerator<CEZLevelViewerComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var viewer, out var xform))
        {
            if (xform.MapUid is not { } mapUid || !TryComp<CEZMapComponent>(mapUid, out _))
            {
                RebuildViewer((uid, viewer), null);
                continue;
            }

            if (viewer.CurrentMap != mapUid || viewer.Eyes.Count == 0)
                RebuildViewer((uid, viewer), mapUid);

            var position = _transform.GetWorldPosition(xform);
            foreach (var eye in viewer.Eyes)
            {
                if (!TerminatingOrDeleted(eye))
                    _transform.SetWorldPosition(eye, position);
            }
        }
    }

    private void OnPlayerAttached(PlayerAttachedEvent ev)
    {
        var viewer = EnsureComp<CEZLevelViewerComponent>(ev.Entity);
        RebuildViewer((ev.Entity, viewer), Transform(ev.Entity).MapUid);
    }

    private void OnPlayerDetached(PlayerDetachedEvent ev)
    {
        if (TryComp<CEZLevelViewerComponent>(ev.Entity, out var viewer))
            DeleteEyes(viewer);
        RemComp<CEZLevelViewerComponent>(ev.Entity);
    }

    private void OnMapChanged(Entity<CEZLevelViewerComponent> entity, ref MapUidChangedEvent args)
    {
        RebuildViewer(entity, Transform(entity).MapUid);
    }

    private void OnNetworkUpdated(CEZLevelMapNetworkUpdatedEvent ev)
    {
        var query = EntityQueryEnumerator<CEZLevelViewerComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var viewer, out var xform))
        {
            if (xform.MapUid is { } mapUid &&
                TryComp<CEZMapComponent>(mapUid, out var zMap) &&
                zMap.NetworkUid == ev.Network)
                RebuildViewer((uid, viewer), mapUid);
        }
    }

    private void RebuildViewer(Entity<CEZLevelViewerComponent> entity, EntityUid? mapUid)
    {
        DeleteEyes(entity.Comp);
        entity.Comp.CurrentMap = mapUid;

        if (mapUid is not { } currentMap ||
            !TryComp<CEZMapComponent>(currentMap, out var zMap) ||
            !TryComp<ActorComponent>(entity, out var actor))
            return;

        var position = _transform.GetWorldPosition(entity);
        AddEyes(entity.Comp, zMap, position, actor.PlayerSession, -1, MaxLevelsBelow);
        AddEyes(entity.Comp, zMap, position, actor.PlayerSession, 1, MaxLevelsAbove);
    }

    private void AddEyes(
        CEZLevelViewerComponent viewer,
        CEZMapComponent currentMap,
        Vector2 position,
        ICommonSession session,
        int direction,
        int maximum)
    {
        var mapUid = currentMap.MapAbove;
        if (direction < 0)
            mapUid = currentMap.MapBelow;

        for (var i = 0; i < maximum && mapUid is { } target; i++)
        {
            var eye = SpawnAtPosition(_eyePrototype, new EntityCoordinates(target, position));
            Transform(eye).GridTraversal = false;
            _viewSubscriber.AddViewSubscriber(eye, session);
            viewer.Eyes.Add(eye);

            if (!TryComp<CEZMapComponent>(target, out var targetMap))
                break;

            mapUid = direction < 0 ? targetMap.MapBelow : targetMap.MapAbove;
        }
    }

    private void DeleteEyes(CEZLevelViewerComponent viewer)
    {
        foreach (var eye in viewer.Eyes)
        {
            if (!TerminatingOrDeleted(eye))
                QueueDel(eye);
        }

        viewer.Eyes.Clear();
    }
}
