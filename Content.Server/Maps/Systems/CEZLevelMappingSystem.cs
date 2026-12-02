using Content.Shared._CE.ZLevels.Core.Components;
using Content.Shared._CE.ZLevels.Core.Events;
using Robust.Shared.GameObjects;
using Robust.Shared.Map.Components;

namespace Content.Server.Maps.Systems;

/// <summary>Applies network-wide map components when a map joins or initializes.</summary>
public sealed class CEZLevelMappingSystem : EntitySystem
{
    [Dependency] private readonly SharedMapSystem _maps = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<CEZMapComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<CEZMapComponent, CEMapAddedIntoZNetworkEvent>(OnMapAddedToNetwork);
    }

    private void OnMapInit(Entity<CEZMapComponent> ent, ref MapInitEvent args)
    {
        if (TryComp<CEZMapNetworkComponent>(ent.Comp.NetworkUid, out var network))
            EntityManager.AddComponents(ent.Owner, network.Components);
    }

    private void OnMapAddedToNetwork(Entity<CEZMapComponent> ent, ref CEMapAddedIntoZNetworkEvent args)
    {
        if (!TryComp<CEZMapNetworkComponent>(args.Network, out var network))
            return;

        if (_maps.IsInitialized((EntityUid?) ent.Owner))
        {
            EntityManager.AddComponents(ent.Owner, network.Components);
            return;
        }

        foreach (var mapUid in network.ZLevels.Values)
        {
            if (mapUid != ent.Owner && _maps.IsInitialized((EntityUid?) mapUid))
            {
                _maps.InitializeMap(Comp<MapComponent>(ent.Owner).MapId);
                break;
            }
        }
    }
}
