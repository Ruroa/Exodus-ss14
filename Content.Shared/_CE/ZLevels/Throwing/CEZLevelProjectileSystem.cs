/*
 * This file is sublicensed under MIT License
 * https://github.com/space-wizards/space-station-14/blob/master/LICENSE.TXT
 */

using Content.Shared._CE.ZLevels.Core.Components;
using Content.Shared.Projectiles;
using Content.Shared.Weapons.Ranged.Events;

namespace Content.Shared._CE.ZLevels.Throwing;

/// <summary>
/// Keeps z-physics out of the way of a shot physical projectile (arrows, bolts).
/// The gun system launches projectiles with BodyStatus.InAir so tile friction doesn't apply,
/// but z-physics would sync BodyStatus back to OnGround (the projectile is at ground height),
/// making it slide to a stop after a few tiles. Z-physics is resumed once the projectile embeds.
/// </summary>
public sealed partial class CEZLevelProjectileSystem : EntitySystem
{

    private void OnAmmoShot(AmmoShotEvent args)
    {
        foreach (var projectile in args.FiredProjectiles)
        {
            if (!TryComp<CEZPhysicsComponent>(projectile, out var zPhysics))
                continue;

            zPhysics.Disabled = true;
            DirtyField(projectile, zPhysics, nameof(CEZPhysicsComponent.Disabled));
        }
    }

    private void OnEmbed(Entity<CEZPhysicsComponent> ent, ref EmbedEvent args)
    {
        ent.Comp.Disabled = false;
        DirtyField(ent, ent.Comp, nameof(CEZPhysicsComponent.Disabled));
    }
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<AmmoShotEvent>(OnAmmoShot);
        SubscribeLocalEvent<CEZPhysicsComponent, EmbedEvent>(OnEmbed);
    }

}
