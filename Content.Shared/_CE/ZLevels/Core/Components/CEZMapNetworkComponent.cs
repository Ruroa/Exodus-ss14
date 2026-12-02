using Robust.Shared.Prototypes;

namespace Content.Shared._CE.ZLevels.Core.Components;

/// <summary>Server-side index for a set of maps representing connected floors.</summary>
[RegisterComponent, UnsavedComponent]
public sealed partial class CEZMapNetworkComponent : Component
{
    [DataField(serverOnly: true)]
    public ComponentRegistry Components = new();

    public Dictionary<int, EntityUid> ZLevels = new();

    public Dictionary<EntityUid, int> ZLevelByEntity = new();

    public List<EntityUid> SortedZLevels = new();

    public int SortedMin;

    public int SortedMax;

    public EntityUid RootMap;
}
