using System.Numerics;
using Content.Shared._CE.ZLevels.Core.Components;
using Content.Shared._CE.ZLevels.Core.Events;
using Content.Shared.Input;
using Content.Shared.Popups;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Systems;
using Content.Shared.Wieldable;
using Content.Shared.Wieldable.Components;
using Robust.Shared.Input.Binding;
using Robust.Shared.Map;

namespace Content.Shared._CE.ZLevels.Core.EntitySystems;

public sealed class CEZLevelShootingSystem : EntitySystem
{
    private const float CrossZShotRange = 4f;
    private const float OpeningSourceEdgeRangeTiles = 2f;
    private const float OpeningSourceNudge = 0.30f;

    [Dependency] private CESharedZLevelsSystem _zLevels = default!;
    [Dependency] private SharedGunSystem _gun = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<GunComponent, ItemUnwieldedEvent>(OnGunUnwielded);
        SubscribeLocalEvent<CEZLevelViewerComponent, CEZLevelLookUpEnabledEvent>(OnLookUpEnabled);

        CommandBinds.Builder
            .Bind(ContentKeyFunctions.ToggleShootDownZLevel,
                InputCmdHandler.FromDelegate(session =>
                {
                    if (session?.AttachedEntity is { } user)
                        ToggleShootDown(user);
                }, handle: false))
            .Register<CEZLevelShootingSystem>();
    }

    public override void Shutdown()
    {
        base.Shutdown();
        CommandBinds.Unregister<CEZLevelShootingSystem>();
    }

    private void OnLookUpEnabled(Entity<CEZLevelViewerComponent> ent, ref CEZLevelLookUpEnabledEvent args)
    {
        TryDisableShootDown(ent);
    }

    private void OnGunUnwielded(Entity<GunComponent> ent, ref ItemUnwieldedEvent args)
    {
        if (TryDisableShootDown(args.User) && !args.Force)
            PopupSelf(args.User, "ce-zlevel-shoot-down-disabled-unwield");
    }

    private void ToggleShootDown(EntityUid user)
    {
        if (!TryGetReadyGun(user))
            return;

        var enabled = !IsShootDownEnabled(user);
        SetShootDown(user, enabled);
        PopupSelf(user, enabled ? "ce-zlevel-shoot-down-enabled" : "ce-zlevel-shoot-down-disabled");
    }

    private bool TryGetReadyGun(EntityUid user)
    {
        if (!_gun.TryGetGun(user, out var gunUid, out _))
        {
            PopupSelf(user, "ce-zlevel-shoot-down-no-gun");
            return false;
        }

        if (TryComp<WieldableComponent>(gunUid, out var wieldable) && !wieldable.Wielded)
        {
            PopupSelf(user, "ce-zlevel-shoot-down-requires-wield");
            return false;
        }

        return true;
    }

    private bool HasReadyGun(EntityUid user)
    {
        return _gun.TryGetGun(user, out var gunUid, out _) &&
               (!TryComp<WieldableComponent>(gunUid, out var wieldable) || wieldable.Wielded);
    }

    private bool TryDisableShootDown(EntityUid user)
    {
        if (!IsShootDownEnabled(user))
            return false;

        SetShootDown(user, false);
        return true;
    }

    public bool IsShootDownEnabled(EntityUid user)
    {
        return TryComp<CEZLevelShooterComponent>(user, out var shooter) && shooter.ShootDown;
    }

    public void SetShootDown(EntityUid user, bool enabled)
    {
        if (!TryComp<CEZLevelShooterComponent>(user, out var shooter))
        {
            if (!enabled)
                return;
            shooter = EnsureComp<CEZLevelShooterComponent>(user);
        }

        if (shooter.ShootDown == enabled)
            return;

        shooter.ShootDown = enabled;
        DirtyField(user, shooter, nameof(CEZLevelShooterComponent.ShootDown));
        if (enabled)
            _zLevels.TryDisableLookUp(user);
    }

    public bool TryAdjustShotCoordinates(
        EntityUid shooter,
        EntityCoordinates fromCoordinates,
        EntityCoordinates toCoordinates,
        out EntityCoordinates adjustedFrom,
        out EntityCoordinates adjustedTo)
    {
        adjustedFrom = fromCoordinates;
        adjustedTo = toCoordinates;

        var offset = GetRequestedShotOffset(shooter);
        if (offset == 0)
            return true;

        var shooterMap = Transform(shooter).MapUid;
        if (shooterMap is null ||
            !_zLevels.TryMapOffset(shooterMap.Value, offset, out var targetMap, out var targetMapComp))
        {
            PopupSelf(shooter, offset > 0 ? "ce-zlevel-shoot-up-no-level" : "ce-zlevel-shoot-down-no-level");
            return false;
        }

        var fromMap = _transform.ToMapCoordinates(fromCoordinates);
        var toMap = _transform.ToMapCoordinates(toCoordinates);
        var clampedTo = ClampTarget(fromMap.Position, toMap.Position);
        if (!_zLevels.TryFindZShotOpening(
                shooterMap.Value,
                targetMap.Owner,
                offset,
                fromMap.Position,
                clampedTo,
                out var opening,
                preferOpeningAwayFromSource: true,
                maxSourceDistanceFromOpeningEdgeTiles: OpeningSourceEdgeRangeTiles))
        {
            PopupSelf(shooter, offset > 0 ? "ce-zlevel-shoot-up-blocked-floor" : "ce-zlevel-shoot-down-blocked-floor");
            return false;
        }

        var projectileFrom = NudgeOpeningTowardSource(opening, fromMap.Position);
        var direction = toMap.Position - fromMap.Position;
        if (direction.LengthSquared() <= 0.001f)
            direction = clampedTo - projectileFrom;
        var projectileTo = direction.LengthSquared() <= 0.001f
            ? clampedTo
            : projectileFrom + Vector2.Normalize(direction) * Math.Max(1f, Vector2.Distance(projectileFrom, clampedTo));

        adjustedFrom = _transform.ToCoordinates(new MapCoordinates(projectileFrom, targetMapComp.MapId));
        adjustedTo = _transform.ToCoordinates(new MapCoordinates(projectileTo, targetMapComp.MapId));
        return true;
    }

    private int GetRequestedShotOffset(EntityUid shooter)
    {
        if (TryComp<CEZLevelShooterComponent>(shooter, out var shooterComp) && shooterComp.ShootDown)
            return -1;

        return TryComp<CEZLevelViewerComponent>(shooter, out var viewer) && viewer.LookUp && HasReadyGun(shooter)
            ? 1
            : 0;
    }

    private static Vector2 ClampTarget(Vector2 from, Vector2 to)
    {
        var delta = to - from;
        var distance = delta.Length();
        return distance <= CrossZShotRange || distance <= 0.001f
            ? to
            : from + delta / distance * CrossZShotRange;
    }

    private static Vector2 NudgeOpeningTowardSource(Vector2 opening, Vector2 source)
    {
        var direction = source - opening;
        return direction.LengthSquared() <= 0.001f
            ? opening
            : opening + Vector2.Normalize(direction) * OpeningSourceNudge;
    }

    private void PopupSelf(EntityUid user, string message)
    {
        _popup.PopupClient(Loc.GetString(message), user, user, PopupType.SmallCaution);
    }
}
