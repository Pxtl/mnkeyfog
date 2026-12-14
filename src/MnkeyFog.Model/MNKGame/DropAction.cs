using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using MnkeyFog.Model.Views;

namespace MnkeyFog.Model.MNKGame;

/// <summary>
/// A drop action for a Drop4 (Connect-4-style) game: the player picks a column
/// and a mark drops vertically to the lowermost empty space in that column.
/// </summary>
[ModelSerializable]
[ImmutableObject(true)]
public record DropAction
: GameAction {
    [Obsolete("Default constructor is only used for deserialization.")]
#pragma warning disable CS8618 // Non-nullable field must contain a non-null value when exiting constructor. Consider adding the 'required' modifier or declaring as nullable.
    public DropAction() : base() { }
#pragma warning restore CS8618

    public DropAction(
        sbyte boardIndex,
        sbyte col
    ) : base() {
        BoardIndex = boardIndex;
        Col = col;
    }

    [Required]
    public sbyte BoardIndex { get; init; }
    [Required]
    public sbyte Col { get; init; }

    private Board GetBoard(GameState gameState)
        => gameState.Boards[BoardIndex];

    /// <summary>
    /// Finds the lowermost (highest row index) empty space in the given column,
    /// or null if the column is full.
    /// </summary>
    private static (sbyte Col, sbyte Row)? FindLowermostEmptySpace(Board board, sbyte col) {
        for (sbyte row = (sbyte)(board.RowCount - 1); row >= 0; row--) {
            if (board.Spaces[col, row].MarkIndex == null) {
                return (col, row);
            }
        }
        return null;
    }

    /// <summary>
    /// Doable if the column exists and is not known full. A column is known
    /// full only if every space in it is known occupied in
    /// <paramref name="boardView"/>; if any space is empty or not visible
    /// (hidden), the column is not known full and the player is free to play
    /// it and learn the outcome (Kriegspiel / hidden-info games).
    /// </summary>
    public override bool IsDoable(BoardView boardView) {
        if (Col < 0 || Col >= boardView.ColumnCount) {
            return false;
        }
        for (sbyte row = 0; row < boardView.RowCount; row += 1) {
            if (boardView.SpaceDTOs[Col, row].MarkIndex is null) {
                return true;
            }
        }
        return false;
    }

    public override IPlayActionResult Attempt(GameState gameState, int actionPlayerIndex) {
        if (!gameState.PlayersState.CanTakeTurn(actionPlayerIndex)) {
            return new CannotTakeTurn(actionPlayerIndex);
        }
        if (BoardIndex < 0 || BoardIndex >= gameState.Boards.Count) {
            return new InvalidCommand(BoardIndex.ToString());
        }
        var board = gameState.Boards[BoardIndex];
        if (Col < 0 || Col >= board.ColumnCount) {
            return new InvalidCommand(Col.ToString());
        }

        var emptySpace = FindLowermostEmptySpace(board, Col);
        if (emptySpace.HasValue) {
            var (_, row) = emptySpace.Value;
            ref var space = ref board.Spaces[Col, row];
            space.MakeKnownToPlayerIndex(actionPlayerIndex);

            // Kriegspiel fog rule: if the piece is not in the bottom rank,
            // reveal the space below it.
            if (row < board.RowCount - 1) {
                board.Spaces[Col, (sbyte)(row + 1)].MakeKnownToPlayerIndex(actionPlayerIndex);
            }

            gameState.ActionQueue.Add(GetPlayerAction(actionPlayerIndex));
            gameState.EndTurn(actionPlayerIndex, out var hasStateChanged);
            return new Enqueued(hasStateChanged);
        } else {
            // Column is full: kriegspiel rule — reveal the topmost space.
            ref var topSpace = ref board.Spaces[Col, 0];
            if (topSpace.IsKnownToPlayerIndex(actionPlayerIndex)) {
                return new PositionAlreadyPlayed(actionPlayerIndex);
            } else {
                topSpace.MakeKnownToPlayerIndex(actionPlayerIndex);
                gameState.EndTurn(actionPlayerIndex, out _);
                return new NewlyLearned(topSpace.MarkIndex ?? Space.ImpasseMarkIndex);
            }
        }
    }

    public override void DoAction(GameState gameState, int actionPlayerIndex) {
        if (GetBoard(gameState).IsDone) {
            return;
        }
        var board = GetBoard(gameState);
        var emptySpace = FindLowermostEmptySpace(board, Col);
        if (emptySpace.HasValue) {
            var (_, row) = emptySpace.Value;
            ref var space = ref board.Spaces[Col, row];
            space.MarkIndex = actionPlayerIndex;
            space.MakeKnownToPlayerIndex(actionPlayerIndex);
        }
    }

    public override bool IsActionCollision(PlayerAction otherAction, int actionPlayerIndex)
        => otherAction.GameAction switch {
            DropAction otherDropAction
                => BoardIndex == otherDropAction.BoardIndex
                    && Col == otherDropAction.Col
                    && actionPlayerIndex != otherAction.PlayerIndex,
            PassAction => false,
            _ => throw new InvalidOperationException("Cannot compare these action types.")
        };

    public override void DoActionCollision(GameState gameState, int actionPlayerIndex, IReadOnlyList<PlayerAction> collisions) {
        if (GetBoard(gameState).IsDone) {
            return;
        }
        var board = GetBoard(gameState);
        var emptySpace = FindLowermostEmptySpace(board, Col);
        if (emptySpace.HasValue) {
            var (_, row) = emptySpace.Value;
            ref var space = ref board.Spaces[Col, row];
            space.MarkIndex = Space.ImpasseMarkIndex;
            foreach (var playerIndex in collisions.Select(c => c.PlayerIndex)) {
                var player = gameState.PlayersState.GetPlayer(playerIndex);
                space.MakeKnownToPlayerIndex(player.Index);
            }
        }
    }
}
