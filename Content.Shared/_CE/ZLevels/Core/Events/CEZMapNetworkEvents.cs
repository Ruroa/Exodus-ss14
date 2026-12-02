using Robust.Shared.Analyzers;
using Robust.Shared.GameObjects;

namespace Content.Shared._CE.ZLevels.Core.Events;

/// <summary>Raised on a z-network when its connected maps change.</summary>
public sealed class CEZLevelMapNetworkUpdatedEvent(EntityUid network) : EntityEventArgs
{
    public EntityUid Network { get; } = network;
}

/// <summary>Raised on a map after it joins a z-network.</summary>
[ByRefEvent]
public readonly record struct CEMapAddedIntoZNetworkEvent(EntityUid Network, int Depth);

/// <summary>Raised on a map after it leaves a z-network.</summary>
[ByRefEvent]
public readonly record struct CEMapRemovedFromZNetworkEvent(EntityUid Network, int Depth);
