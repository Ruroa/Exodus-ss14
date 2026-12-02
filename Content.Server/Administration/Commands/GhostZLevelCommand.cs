using Content.Shared.Administration;
using Content.Shared.Ghost;
using Content.Shared._CE.ZLevels.Core.Components;
using Content.Shared.Maps.Components;
using Content.Server.Maps.Systems;
using Robust.Shared.Console;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;

namespace Content.Server.Administration.Commands;

[AdminCommand(AdminFlags.Admin)]
public sealed class GhostZLevelCommand : IConsoleCommand
{
    [Dependency] private readonly IEntityManager _entities = default!;

    public string Command => "ghostz";
    public string Description => "Moves an observer ghost between connected map levels.";
    public string Help => "ghostz <up|down|-5..5>";

    public void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (shell.Player?.AttachedEntity is not { Valid: true } entity)
        {
            shell.WriteError("You must be in-game to use this command.");
            return;
        }

        if (!_entities.HasComponent<GhostComponent>(entity) ||
            !_entities.TryGetComponent<ZLevelComponent>(entity, out var zLevel))
        {
            shell.WriteError("You must be controlling an observer ghost.");
            return;
        }

        if (args.Length != 1)
        {
            shell.WriteError(Help);
            return;
        }

        var transformSystem = _entities.System<SharedTransformSystem>();
        var mapUid = transformSystem.GetMapCoordinates(entity).MapId;
        var mapEntity = _entities.System<SharedMapSystem>().GetMap(mapUid);

        if (!_entities.TryGetComponent<CEZMapComponent>(mapEntity, out var zMap))
        {
            shell.WriteError("This map is not part of a Z-level network.");
            return;
        }

        int targetLevel;
        if (args[0].Equals("up", StringComparison.OrdinalIgnoreCase))
            targetLevel = zMap.Depth + 1;
        else if (args[0].Equals("down", StringComparison.OrdinalIgnoreCase))
            targetLevel = zMap.Depth - 1;
        else if (!int.TryParse(args[0], out targetLevel))
        {
            shell.WriteError(Help);
            return;
        }

        if (!_entities.System<ZLevelMapSystem>().TryMoveEntityToDepth(entity, targetLevel))
        {
            shell.WriteError($"There is no connected map at level {targetLevel}.");
            return;
        }

        zLevel.Level = targetLevel;
        _entities.Dirty(entity, zLevel);
        shell.WriteLine($"Debug map level: {zLevel.Level:+#;-#;0}");
    }
}
