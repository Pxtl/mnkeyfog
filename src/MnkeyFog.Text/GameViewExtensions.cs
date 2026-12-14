namespace MnkeyFog.Text;

using OneOf;
using OneOf.Types;

/// <summary>
/// Text-interface-oriented extension methods on <see cref="GameView"/>.
/// </summary>
public static class GameViewExtensions {
    #region Board Names
    public static IEnumerable<string> GetAllBoardNames(this GameView gameView, ModelNamer namer) {
        for (var i = 0; i < gameView.Boards.Count; i += 1) {
            yield return namer.GetBoardModelName(i).CommandName;
        }
    }

    /// <summary>
    /// Attempts to select a board by name.
    /// </summary>
    /// <returns>
    /// A <see cref="Result{T}"/> containing the selected board if successful;
    /// an <see cref="InvalidCommand"/> if the name is invalid; or a
    /// <see cref="BoardIsDone"/> if the board is finished.
    /// </returns>
    public static OneOf<Result<BoardView>, InvalidCommand, BoardIsDone> AttemptBoard(this GameView gameView, string boardName, ModelNamer namer)
    => namer.GetBoardIndexByCommandName(boardName, gameView.Boards.Count).Match(
        notFound => new InvalidCommand(boardName),
        indexResult => gameView.AttemptBoard(indexResult.Value, namer)
    );

    public static BoardView GetBoardViewByName(this GameView gameView, string boardName, ModelNamer namer) {
        if (gameView.BoardsCount == 1) {
            return gameView.Boards.Single();
        }
        var boardIndex = namer.GetBoardIndexByCommandName(boardName, gameView.BoardsCount).Match(
            notFound => throw new ArgumentException($"That is not a valid board: '{boardName}", nameof(boardName)),
            result => result.Value
        );
        return gameView.GetBoardViewByIndex(boardIndex);
    }

    /// <summary>
    /// Attempts to select a board by index.
    /// </summary>
    /// <returns>
    /// A <see cref="Result{T}"/> containing the selected board if successful;
    /// an <see cref="InvalidCommand"/> if the index is out of range; or a
    /// <see cref="BoardIsDone"/> if the board is finished.
    /// </returns>
    public static OneOf<Result<BoardView>, InvalidCommand, BoardIsDone> AttemptBoard(this GameView gameView, sbyte boardIndex, ModelNamer namer)
    => (boardIndex >= 0 && boardIndex < gameView.BoardsCount)
        ? (
            gameView.Boards[boardIndex].IsDone
                ? OneOf<Result<BoardView>, InvalidCommand, BoardIsDone>.FromT2(new BoardIsDone())
                : new Result<BoardView>(gameView.GetBoardViewByIndex(boardIndex))
            )
        : new InvalidCommand(namer.GetBoardModelName(boardIndex).CommandName);

    #endregion

    #region Space Names
    public static IEnumerable<string> GetSpaceNames(this GameView gameView, ModelNamer namer)
    => gameView.Boards.SelectMany(b => b
        .AsSpaceViewEnumerable()
        .Select(s => gameView.GetSpaceName(b.GetBoardName(namer).CommandName, s.Col, s.Row, namer))
    ); //zero-pad.

    public static bool TryGetCoordinatesFromSpaceName(this GameView gameView, string spaceName, ModelNamer namer, out sbyte boardIndex, out sbyte resultCol, out sbyte resultRow) {
        if (gameView.TryGetCoordinatesFromSpaceName(spaceName, namer, out string boardName, out resultCol, out resultRow)) {
            if (namer.TryGetBoardIndexByCommandName(boardName, gameView.BoardsCount, out boardIndex)) {
                return true;
            } else {
                return false;
            }
        } else {
            boardIndex = -1;
            return false;
        }
    }

    /// <summary>
    /// For the given space index code, find the coordinates.  Uses a "Try"
    /// signature so that it shall return false if the given spaceindex is not
    /// on the board at all.
    /// </summary>
    public static bool TryGetCoordinatesFromSpaceName(this GameView gameView, string spaceName, ModelNamer namer, out string boardName, out sbyte resultCol, out sbyte resultRow) {
        boardName = "1";
        if (gameView.BoardsCount > 1) {
            boardName = spaceName.Substring(0, 1);
        }
        var board = gameView.GetBoardViewByName(boardName, namer);

        //brute-force search
        //todo: smarter algo
        for (sbyte col = 0; col < board.ColumnCount; col += 1) {
            for (sbyte row = 0; row < board.RowCount; row += 1) {
                if (gameView.GetSpaceName(boardName, col, row, namer).Equals(spaceName, StringComparison.OrdinalIgnoreCase)) {
                    resultCol = col;
                    resultRow = row;
                    return true;
                }
            }
        }
        // if not found
        resultCol = resultRow = -1;
        return false;
    }

    /// <summary>
    /// For the given space on the board, generate the space's name. Only used
    /// on small (3x3 or less) boards.
    /// </summary>
    private static int GetSpaceNameAsInt(BoardView board, sbyte col, sbyte row) {
        //up to basic 3x3. Supports larger but this function does not get
        //called for those.

        //7 8 9
        //4 5 6
        //1 2 3
        return board.RowCount * (board.ColumnCount - 1) //top-left
            + col
            - row * board.ColumnCount
            + 1; //1-based
    }

    private static bool IsSpaceNamingNumpadLayout(BoardView board) => board.SpaceCount < 10;

    /// <summary>
    /// For the given space on the given board, generate the space's name.
    /// </summary>
    public static string GetSpaceName(this GameView gameView, BoardView board, sbyte col, sbyte row, ModelNamer namer)
    => (gameView.BoardsCount > 1 ? board.GetBoardName(namer).CommandName : "") //board name component
        +
        (IsSpaceNamingNumpadLayout(board) //space name component
            ? GetSpaceNameAsInt(board, col, row).ToString()
            : (
                // Column component (A-padded letters by default).
                namer.GetColumnModelName(col, board.ColumnCount).CommandName
                // Row component (a number by default, zero-padded to the board's width).
                + namer.GetRowModelName(row, board.RowCount).CommandName
            )
        );

    /// <summary>
    /// For the given space on the given board, generate the space's name.
    /// </summary>
    public static string GetSpaceName(this GameView gameView, sbyte boardIndex, sbyte col, sbyte row, ModelNamer namer) {
        var board = gameView.GetBoardViewByIndex(boardIndex);
        return gameView.GetSpaceName(board, col, row, namer);
    }

    /// <summary>
    /// For the given space on the given board, generate the space's name.
    /// </summary>
    public static string GetSpaceName(this GameView gameView, string boardName, sbyte col, sbyte row, ModelNamer namer) {
        var board = gameView.GetBoardViewByName(boardName, namer);
        return gameView.GetSpaceName(board, col, row, namer);
    }

    /// <summary>
    /// Get how many chars the users will have to type in to type in a
    /// space-name.
    /// </summary>
    public static int SpaceNameLength(this GameView gameView, BoardView board)
    => IsSpaceNamingNumpadLayout(board)
        ? 1
        : (int)Math.Log10(board.RowCount) + 2; //(int)Math.Log10(RowCount) is number of digits - 1.  Add 2, 1 for digits, 1 for letter.

    #endregion

    #region Column Names

    /// <summary>
    /// The column command names for every column on every board, in board-major
    /// order. Single-board games use bare column names ("A"); multi-board games
    /// are board-prefixed ("1A"), mirroring space command naming.
    /// </summary>
    public static IEnumerable<string> GetColumnNames(this GameView gameView, ModelNamer namer)
    => gameView.Boards.SelectMany(b =>
        Enumerable.Range(0, b.ColumnCount)
            .Select(col => gameView.GetColumnName(b, (sbyte)col, namer))
    );

    /// <summary>
    /// The column command name for the given column on the given board.
    /// Single-board: bare column name ("A"). Multi-board: board-prefixed ("1A").
    /// </summary>
    public static string GetColumnName(this GameView gameView, BoardView board, sbyte col, ModelNamer namer)
    => (gameView.BoardsCount > 1 ? board.GetBoardName(namer).CommandName : "")
        + namer.GetColumnModelName(col, board.ColumnCount).CommandName;

    /// <summary>
    /// Parses a column command name into a (board, column) pair. Single-board
    /// games take the token as the column name; multi-board games take the
    /// first character as the board name and the remainder as the column name,
    /// like space command names. Returns false if the name is not a valid
    /// column on the (implied) board.
    /// </summary>
    public static bool TryGetColumnFromName(this GameView gameView, string columnName, ModelNamer namer, out sbyte boardIndex, out sbyte resultCol) {
        boardIndex = -1;
        resultCol = -1;
        BoardView board;
        string colName;
        if (gameView.BoardsCount > 1) {
            if (columnName.Length < 2) {
                return false;
            }
            var boardName = columnName.Substring(0, 1);
            if (!namer.TryGetBoardIndexByCommandName(boardName, gameView.BoardsCount, out boardIndex)) {
                return false;
            }
            board = gameView.GetBoardViewByIndex(boardIndex);
            colName = columnName.Substring(1);
        } else {
            board = gameView.Boards.Single();
            colName = columnName;
        }
        for (sbyte col = 0; col < board.ColumnCount; col += 1) {
            if (namer.GetColumnModelName(col, board.ColumnCount).CommandName.Equals(colName, StringComparison.OrdinalIgnoreCase)) {
                boardIndex = board.BoardIndex;
                resultCol = col;
                return true;
            }
        }
        return false;
    }

    #endregion
}
