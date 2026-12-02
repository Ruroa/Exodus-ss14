using Robust.Shared.GameStates;

namespace Content.Shared._CE.ZLevels.Core.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, UnsavedComponent]
public sealed partial class CEZLevelViewerComponent : Component
{
    [AutoNetworkedField]
    public bool LookUp;

    /// <summary>Server-side PVS eyes used to receive the adjacent map levels.</summary>
    public HashSet<EntityUid> Eyes = new();

    public EntityUid? CurrentMap;
}
