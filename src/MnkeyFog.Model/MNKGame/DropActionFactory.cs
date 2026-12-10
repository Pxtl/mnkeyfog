using MnkeyFog.Model.Template;

namespace MnkeyFog.Model.MNKGame;

/// <summary>
/// Factory for <see cref="DropAction"/> — a column-based drop move for
/// Drop4 (Connect-4-style) games.
/// </summary>
[ModelSerializable]
public record DropActionFactory
: GameActionFactoryForColumn {
    public override ModelName Name => new("drop", "drop");

    public override GameAction Create(sbyte boardIndex, sbyte col)
        => new DropAction(boardIndex, col);
}
