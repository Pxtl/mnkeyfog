using System.Text;

namespace MnkeyFog.Text;

/// <summary>
/// Draws the full board based on the given gamestate, from the perspective of
/// the given player.
/// </summary>
public class BoardRenderer {
    private enum RowKind {
        SpaceLabeled,
        RowColumnLabeledHeader,
        RowColumnLabeledData
    }

    #region constructors
    public BoardRenderer()
    : this(new ModelNamer(), BoardRendererConfiguration.FullPipes) {
    }

    public BoardRenderer(BoardRendererConfiguration configuration)
    : this(new ModelNamer(), configuration) {
    }

    public BoardRenderer(ModelNamer modelNamer)
    : this(modelNamer, BoardRendererConfiguration.FullPipes) {
    }

    public BoardRenderer(ModelNamer modelNamer, BoardRendererConfiguration configuration) {
        ModelNamer = modelNamer;
        Configuration = configuration;
    }
    #endregion

    public ModelNamer ModelNamer { get; }

    public BoardRendererConfiguration Configuration { get; }

    public string DrawBoards(GameView gameView, bool doShowSpaceCommandName, int maxRenderWidth = int.MaxValue) {
        return Configuration.ShowRowColumnLabels
            ? DrawRowColumnLabeledBoards(gameView, maxRenderWidth)
            : DrawSpaceLabeledBoards(gameView, maxRenderWidth, doShowSpaceCommandName);
    }

    public int GetBoardRenderWidth(BoardView board) => GetBoardRenderWidth(board.ColumnCount, hasLeader: true);

    private int GetBoardRenderWidth(int boardColumnCount, bool hasLeader) {
        return boardColumnCount * Configuration.CellWidth
            + (Configuration.HasColumnSeparators ? boardColumnCount - 1 : 0)
            + (Configuration.HasLeftBorder ? 1 : 0)
            + (Configuration.HasRightBorder ? 1 : 0)
            + (hasLeader ? 2 : 0);
    }

    private string DrawSpaceLabeledBoards(GameView gameView, int maxRenderWidth, bool doShowSpaceCommandName) {
        bool doShowBoardNameForAllBoards = gameView.BoardsCount > 1;
        var maxRowCount = gameView.Boards.Max(b => b.RowCount);
        var sb = new StringBuilder();
        sbyte nextDrawnBoardIndex = 0;

        while (nextDrawnBoardIndex < gameView.BoardsCount) {
            sbyte drawBoardIndex = nextDrawnBoardIndex;
            var doShowBoardName = doShowBoardNameForAllBoards;

            if (Configuration.HasTopBorder) {
                nextDrawnBoardIndex = DrawSpaceLabeledBorderRow(
                    gameView,
                    drawBoardIndex,
                    Configuration.TopLeftCorner,
                    Configuration.TopIntersection,
                    Configuration.TopRightCorner,
                    Configuration.CellRowSeparator,
                    maxRenderWidth,
                    sb,
                    doShowBoardName: doShowBoardName
                );
                doShowBoardName = false;
            }

            for (sbyte row = 0; row < maxRowCount; row += 1) {
                if (row > 0 && Configuration.HasRowSeparators) {
                    nextDrawnBoardIndex = DrawSpaceLabeledBorderRow(
                        gameView,
                        drawBoardIndex,
                        Configuration.LeftIntersection,
                        Configuration.MiddleIntersection,
                        Configuration.RightIntersection,
                        Configuration.CellRowSeparator,
                        maxRenderWidth,
                        sb,
                        doShowBoardName: false
                    );
                }
                nextDrawnBoardIndex = DrawBoardRow(
                    gameView,
                    drawBoardIndex,
                    row,
                    maxRenderWidth,
                    sb,
                    RowKind.SpaceLabeled,
                    doShowBoardName: doShowBoardName,
                    isRowColumnMode: false,
                    doShowSpaceCommandName: doShowSpaceCommandName
                );
                doShowBoardName = false;
            }

            if (Configuration.HasBottomBorder) {
                nextDrawnBoardIndex = DrawSpaceLabeledBorderRow(
                    gameView,
                    drawBoardIndex,
                    Configuration.BottomLeftCorner,
                    Configuration.BottomIntersection,
                    Configuration.BottomRightCorner,
                    Configuration.CellRowSeparator,
                    maxRenderWidth,
                    sb,
                    doShowBoardName: false
                );
            }
        }

        sb.AppendLine();
        return sb.ToString();
    }

    private string DrawRowColumnLabeledBoards(GameView gameView, int maxRenderWidth) {
        bool doShowBoardNameForAllBoards = gameView.BoardsCount > 1;
        var maxRowCount = gameView.Boards.Max(b => b.RowCount);
        var sb = new StringBuilder();
        sbyte nextDrawnBoardIndex = 0;

        while (nextDrawnBoardIndex < gameView.BoardsCount) {
            sbyte drawBoardIndex = nextDrawnBoardIndex;
            var doShowBoardName = doShowBoardNameForAllBoards;

            if (Configuration.HasTopBorder) {
                nextDrawnBoardIndex = DrawRowColumnLabeledBorderRow(
                    gameView,
                    drawBoardIndex,
                    Configuration.TopLeftCorner,
                    Configuration.TopIntersection,
                    Configuration.TopRightCorner,
                    Configuration.CellRowSeparator,
                    maxRenderWidth,
                    sb,
                    doShowBoardName: doShowBoardName
                );
            }

            nextDrawnBoardIndex = DrawBoardRow(
                gameView,
                drawBoardIndex,
                0,
                maxRenderWidth,
                sb,
                RowKind.RowColumnLabeledHeader,
                doShowBoardName: doShowBoardName,
                isRowColumnMode: true,
                doShowSpaceCommandName: false
            );
            doShowBoardName = false;

            for (sbyte row = 0; row < maxRowCount; row += 1) {
                if (Configuration.HasRowSeparators) {
                    nextDrawnBoardIndex = DrawRowColumnLabeledBorderRow(
                        gameView,
                        drawBoardIndex,
                        Configuration.LeftIntersection,
                        Configuration.MiddleIntersection,
                        Configuration.RightIntersection,
                        Configuration.CellRowSeparator,
                        maxRenderWidth,
                        sb,
                        doShowBoardName: false
                    );
                }
                nextDrawnBoardIndex = DrawBoardRow(
                    gameView,
                    drawBoardIndex,
                    row,
                    maxRenderWidth,
                    sb,
                    RowKind.RowColumnLabeledData,
                    doShowBoardName: false,
                    isRowColumnMode: true,
                    doShowSpaceCommandName: false
                );
            }

            if (Configuration.HasBottomBorder) {
                nextDrawnBoardIndex = DrawRowColumnLabeledBorderRow(
                    gameView,
                    drawBoardIndex,
                    Configuration.BottomLeftCorner,
                    Configuration.BottomIntersection,
                    Configuration.BottomRightCorner,
                    Configuration.CellRowSeparator,
                    maxRenderWidth,
                    sb,
                    doShowBoardName: false
                );
            }
        }

        sb.AppendLine();
        return sb.ToString();
    }

    private sbyte DrawBoardBorderRow(
        GameView gameView,
        sbyte startBoardIndex,
        string cellStartString,
        string cellIntersectionString,
        string cellEndString,
        string cellSpanString,
        int maxRenderWidth,
        StringBuilder sb,
        int boardColumnCount,
        bool doShowBoardName,
        bool hasLeader
    ) {
        var boardIndex = startBoardIndex;
        for (; boardIndex < gameView.BoardsCount; boardIndex += 1) {
            var board = gameView.GetBoardViewByIndex(boardIndex);
            var cursorX = GetCursorX(sb);
            var boardWidth = GetBoardRenderWidth(boardColumnCount, hasLeader);
            if (cursorX > 0 && (cursorX + boardWidth > maxRenderWidth)) {
                break;
            }
            if (hasLeader) {
                DrawBoardLeader(sb, boardIndex, board, doShowBoardName: doShowBoardName);
            }
            sb.Append($"{cellStartString}{cellSpanString}");
            for (int col = 0; col < boardColumnCount - 1; col += 1) {
                sb.Append($"{cellIntersectionString}{cellSpanString}");
            }
            sb.Append(cellEndString);
        }
        sb.AppendLine();
        return boardIndex;
    }

    private sbyte DrawSpaceLabeledBorderRow(
        GameView gameView,
        sbyte startBoardIndex,
        string cellStartString,
        string cellIntersectionString,
        string cellEndString,
        string cellSpanString,
        int maxRenderWidth,
        StringBuilder sb,
        bool doShowBoardName
    ) {
        var board = gameView.GetBoardViewByIndex(startBoardIndex);
        return DrawBoardBorderRow(
            gameView,
            startBoardIndex,
            cellStartString,
            cellIntersectionString,
            cellEndString,
            cellSpanString,
            maxRenderWidth,
            sb,
            board.ColumnCount,
            doShowBoardName: doShowBoardName,
            hasLeader: true
        );
    }

    private sbyte DrawRowColumnLabeledBorderRow(
        GameView gameView,
        sbyte startBoardIndex,
        string cellStartString,
        string cellIntersectionString,
        string cellEndString,
        string cellSpanString,
        int maxRenderWidth,
        StringBuilder sb,
        bool doShowBoardName
    ) {
        var board = gameView.GetBoardViewByIndex(startBoardIndex);
        return DrawBoardBorderRow(
            gameView,
            startBoardIndex,
            cellStartString,
            cellIntersectionString,
            cellEndString,
            cellSpanString,
            maxRenderWidth,
            sb,
            board.ColumnCount + 1,
            doShowBoardName: doShowBoardName,
            hasLeader: false
        );
    }

    private sbyte DrawBoardRow(
        GameView gameView,
        sbyte startBoardIndex,
        sbyte rowIndex,
        int maxRenderWidth,
        StringBuilder sb,
        RowKind rowKind,
        bool doShowBoardName,
        bool isRowColumnMode,
        bool doShowSpaceCommandName
    ) {
        var boardIndex = startBoardIndex;
        for (; boardIndex < gameView.BoardsCount; boardIndex += 1) {
            var board = gameView.GetBoardViewByIndex(boardIndex);
            var cursorX = GetCursorX(sb);
            var boardColumnCount = board.ColumnCount + (isRowColumnMode ? 1 : 0);
            var hasLeader = !isRowColumnMode;
            var boardWidth = GetBoardRenderWidth(boardColumnCount, hasLeader);
            if (cursorX > 0 && (cursorX + boardWidth > maxRenderWidth)) {
                break;
            }
            if (hasLeader) {
                DrawBoardLeader(sb, boardIndex, board, doShowBoardName: doShowBoardName);
            }
            if (Configuration.HasLeftBorder) {
                sb.Append(Configuration.CellColumnSeparator);
            }
            for (int cell = 0; cell < boardColumnCount; cell += 1) {
                if (cell > 0 && Configuration.HasColumnSeparators) {
                    sb.Append(Configuration.CellColumnSeparator);
                }
                var body = GetCellBody(
                    gameView,
                    boardIndex,
                    (sbyte)cell,
                    rowIndex,
                    rowKind,
                    doShowSpaceCommandName: doShowSpaceCommandName,
                    doShowBoardName: doShowBoardName
                );
                DrawSpaceBody(body, Configuration.CellWidth, sb);
            }
            if (Configuration.HasRightBorder) {
                sb.Append(Configuration.CellColumnSeparator);
            }
        }
        sb.AppendLine();
        return boardIndex;
    }

    private string GetCellBody(
        GameView gameView,
        sbyte boardIndex,
        sbyte cellIndex,
        sbyte rowIndex,
        RowKind rowKind,
        bool doShowSpaceCommandName,
        bool doShowBoardName
    ) {
        var board = gameView.GetBoardViewByIndex(boardIndex);
        return rowKind switch {
            RowKind.SpaceLabeled => ModelNamer.GetSpaceBody(gameView, boardIndex, cellIndex, rowIndex, doShowSpaceCommandName),
            RowKind.RowColumnLabeledHeader => cellIndex == 0
                ? (doShowBoardName ? ModelNamer.GetBoardModelName(boardIndex).DisplayName : string.Empty)
                : ModelNamer.GetColumnModelName((sbyte)(cellIndex - 1), board.ColumnCount).DisplayName,
            RowKind.RowColumnLabeledData => cellIndex == 0
                ? ModelNamer.GetRowModelName(rowIndex, board.RowCount).DisplayName
                : ModelNamer.GetSpaceBody(gameView, boardIndex, (sbyte)(cellIndex - 1), rowIndex, doShowSpaceCommandName: false),
            _ => throw new ArgumentOutOfRangeException(nameof(rowKind))
        };
    }

    private void DrawBoardLeader(StringBuilder sb, sbyte boardIndex, BoardView board, bool doShowBoardName) {
        sb.Append(doShowBoardName
            ? (board.IsDone
                ? Configuration.DoneBoardLeader
                : Configuration.BoardNameMappingToBoardLeader(ModelNamer.GetBoardModelName(boardIndex).DisplayName)
            ) : Configuration.EmptyBoardLeader
        );
    }

    private static void DrawSpaceBody(string body, int cellWidth, StringBuilder sb) {
        body = body.PadLeft(cellWidth / 2 + 1);
        body = body.PadRight(cellWidth);
        sb.Append(body);
    }

    public static int GetCursorX(StringBuilder sb) {
        int charsSinceLineBreak = 0;

        for (int i = sb.Length - 1; i >= 0; i--) {
            if (sb[i] == '\n') {
                break;
            }
            charsSinceLineBreak++;
        }
        return charsSinceLineBreak;
    }
}
