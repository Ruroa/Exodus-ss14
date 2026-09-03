namespace Content.Shared.Movement.Events;

/// <summary>
/// Raised while selecting tile movement properties so a non-tile surface can identify itself as ground.
/// </summary>
[ByRefEvent]
public record struct IsVirtualGroundForMovementEvent
{
    public bool Grounded;
}
