using Content.Shared._CE.ZLevels.Core.Components;
using Content.Shared.Buckle.Components;

namespace Content.Shared._CE.ZLevels.Core.EntitySystems;

public abstract partial class CESharedZLevelsSystem
{
    private void InitializeBuckle()
    {
        SubscribeLocalEvent<CEZPhysicsComponent, BuckledEvent>(OnZPhysicsBuckled);
        SubscribeLocalEvent<CEZPhysicsComponent, UnbuckledEvent>(OnZPhysicsUnbuckled);
    }

    private void OnZPhysicsBuckled(Entity<CEZPhysicsComponent> ent, ref BuckledEvent args)
    {
        if (!TrySyncZPhysicsWithStrap(ent, args.Strap.Owner))
            return;

        SleepBody((ent.Owner, ent.Comp));
    }

    private void OnZPhysicsUnbuckled(Entity<CEZPhysicsComponent> ent, ref UnbuckledEvent args)
    {
        TrySyncZPhysicsWithStrap(ent, args.Strap.Owner);
        WakeBody((ent.Owner, ent.Comp));
    }

    private bool TrySyncZPhysicsWithStrap(Entity<CEZPhysicsComponent> ent, EntityUid strap)
    {
        if (!TryComp<CEZPhysicsComponent>(strap, out var strapZPhysics))
            return false;

        if (ent.Comp.Velocity == strapZPhysics.Velocity &&
            ent.Comp.LocalPosition == strapZPhysics.LocalPosition &&
            ent.Comp.CurrentZLevel == strapZPhysics.CurrentZLevel)
            return true;

        ent.Comp.Velocity = strapZPhysics.Velocity;
        ent.Comp.LocalPosition = strapZPhysics.LocalPosition;
        ent.Comp.CurrentZLevel = strapZPhysics.CurrentZLevel;
        Dirty(ent);
        return true;
    }
}
