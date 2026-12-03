using Meitou.Simulation;

namespace Meitou.CharacterInspector;

/// <summary>
/// Asks for the protection view of a character; taken while paused too.
/// </summary>
sealed record InspectRequest(CharacterId Character) : SimCommand, IPausedCommand;

/// <summary>
/// The latest view, written by the simulation and read by the window on the host's thread.
/// </summary>
sealed class InspectorState
{
    /// <summary>
    /// The view last built, or null.
    /// </summary>
    volatile CharacterView? _view;

    /// <summary>
    /// The view last built, or null.
    /// </summary>
    public CharacterView? View
    {
        get => _view;
        set => _view = value;
    }
}

/// <summary>
/// Answers <see cref="InspectRequest"/>s in the serial input phase (while paused too): reads the character's anatomy, worn armour and
/// environmental protection and publishes the view. Changes nothing in the world.
/// </summary>
sealed class InspectSystem(InspectorState state) : IPausedCommandHandler
{
    /// <summary>
    /// Builds the view of each requested character.
    /// </summary>
    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        foreach (var command in commands)
        {
            if (command is InspectRequest request)
            {
                bool found = world.Characters.TryResolveNext(request.Character, out int slot);
                state.View = ProtectionModel.Build(request.Character, found ? world.Characters.Cold(slot) : null);
            }
        }
    }
}
