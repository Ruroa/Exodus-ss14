using Content.Shared.Administration;
using Content.Shared.Ghost;
using Content.Shared.Maps.Components;
using Robust.Shared.Console;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;

namespace Content.Server.Administration.Commands;

[AdminCommand(AdminFlags.Admin)]
public sealed class GhostZLevelCommand : IConsoleCommand
{
    [Dependency] private readonly IEntityManager _entities = default!;

    public string Command => "ghostz";
    public string Description => "Changes an observer ghost's debug Z level.";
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

        int targetLevel;
        if (args[0].Equals("up", StringComparison.OrdinalIgnoreCase))
            targetLevel = zLevel.Level + 1;
        else if (args[0].Equals("down", StringComparison.OrdinalIgnoreCase))
            targetLevel = zLevel.Level - 1;
        else if (!int.TryParse(args[0], out targetLevel))
        {
            shell.WriteError(Help);
            return;
        }

        zLevel.Level = Math.Clamp(targetLevel, ZLevelComponent.MinimumLevel, ZLevelComponent.MaximumLevel);
        var transformSystem = _entities.System<SharedTransformSystem>();
        var currentCoordinates = transformSystem.GetMapCoordinates(entity);
        transformSystem.SetMapCoordinates(entity, new MapCoordinates(currentCoordinates.Position, currentCoordinates.MapId, zLevel.Level));
        _entities.Dirty(entity, zLevel);
        shell.WriteLine($"Debug Z level: {zLevel.Level:+#;-#;0}");
    }
}
