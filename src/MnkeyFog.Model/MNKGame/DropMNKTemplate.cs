using System.ComponentModel;
using MnkeyFog.Model.Template;

namespace MnkeyFog.Model.MNKGame;

/// <summary>
/// A Drop4 (Connect-4-style) game template: players drop marks into columns
/// rather than placing them at specific spaces.
/// </summary>
[ModelSerializable]
[ImmutableObject(true)]
public record DropMNKTemplate
: MNKTemplate {
    public DropMNKTemplate(
        string commandName,
        string description,
        IEnumerable<int> legalPlayerCounts,
        IReadOnlyList<BoardBuilder> boardBuilders,
        bool isKriegspiel,
        bool isSynchronousMode
    ) : base(commandName, description, legalPlayerCounts, boardBuilders, isKriegspiel, isSynchronousMode) {
    }

    /// <summary>
    /// The default action for a Drop4 game is a column drop.
    /// </summary>
    public override string DefaultActionCommandName => "drop";

    public override IEnumerable<GameActionFactory> GetAvailableActions(GameState gameState, int playerIndex)
        => gameState.PlayersState.CanTakeTurn(playerIndex)
            ? [new DropActionFactory()]
            : [];
}
