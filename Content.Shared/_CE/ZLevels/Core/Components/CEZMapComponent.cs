using Robust.Shared.GameStates;

namespace Content.Shared._CE.ZLevels.Core.Components;

/// <summary>Links a separate map entity into a vertical map stack.</summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, UnsavedComponent]
public sealed partial class CEZMapComponent : Component
{
    // Server-only lookup. Clients traverse the network through MapAbove/MapBelow instead.
    public EntityUid NetworkUid;

    [AutoNetworkedField]
    public EntityUid? MapAbove;

    [AutoNetworkedField]
    public EntityUid? MapBelow;

    [AutoNetworkedField]
    public int Depth;
}
