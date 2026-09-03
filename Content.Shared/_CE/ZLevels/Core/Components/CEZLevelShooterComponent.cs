using Content.Shared._CE.ZLevels.Core.EntitySystems;
using Robust.Shared.GameStates;

namespace Content.Shared._CE.ZLevels.Core.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(fieldDeltas: true), UnsavedComponent]
[Access(typeof(CEZLevelShootingSystem))]
public sealed partial class CEZLevelShooterComponent : Component
{
    [DataField, AutoNetworkedField]
    public bool ShootDown;
}
