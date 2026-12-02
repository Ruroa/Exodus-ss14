using Robust.Shared.GameStates;

namespace Content.Shared.Maps.Components;

/// <summary>
/// Discrete floor index selected by an observer ghost for Z-level debugging.
/// </summary>
[RegisterComponent, NetworkedComponent]
[AutoGenerateComponentState(true)]
public sealed partial class ZLevelComponent : Component
{
    public const int MinimumLevel = -5;
    public const int MaximumLevel = 5;

    [DataField, AutoNetworkedField]
    public int Level = 0;
}
