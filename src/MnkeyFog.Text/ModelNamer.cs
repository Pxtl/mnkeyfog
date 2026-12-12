namespace MnkeyFog.Text;

using System.Text.RegularExpressions;
using OneOf;
using OneOf.Types;
using System.Globalization;

/// <summary>
/// Names model entities (players, boards, spaces) for the text interface.
/// Unconfigured for now (uses the default naming rules); long-term it will be
/// configured with platform-specific naming conventions.
/// </summary>
public class ModelNamer {
    /// <summary>
    /// The pre-provided board names. Null means the default naming: the
    /// <c>CommandName</c> and <c>DisplayName</c> of board <c>i</c> are both
    /// <c>i + 1</c> (works for any board index).
    /// </summary>
    private readonly IReadOnlyList<ModelName>? _boardModelNames;
    private readonly IReadOnlyList<ModelName>? _columnModelNames;
    private readonly IReadOnlyList<ModelName>? _rowModelNames;
    private readonly IReadOnlyList<string>? _playerMarks;
    private readonly string _impasseMark;
    private readonly IReadOnlyList<string> _numpadSpaceModelNames;
    private readonly OneOf<bool, Auto> _doSpaceNamingNumpadLayout;
    private readonly OneOf<bool, Auto> _doBoardNameCellLabelling;
    private readonly OneOf<bool, Auto> _doRowColumnLabelling;

    /// <summary>
    /// The default numpad-layout space names (the digits 1-9), used by the
    /// default (CLI) namer.
    /// </summary>
    private static readonly IReadOnlyList<string> DefaultNumpadSpaceModelNames =
        new[] { "1", "2", "3", "4", "5", "6", "7", "8", "9" };

    #region constructors
    /// <summary>
    /// The default namer: board <c>i</c> has <c>CommandName</c> and
    /// <c>DisplayName</c> of <c>i + 1</c> (the current behaviour).
    /// </summary>
    public ModelNamer() {
        _boardModelNames = null;
        _columnModelNames = null;
        _rowModelNames = null;
        _playerMarks = null;
        _impasseMark = Space.ImpasseChar.ToString();
        _numpadSpaceModelNames = DefaultNumpadSpaceModelNames;
        _doSpaceNamingNumpadLayout = OneOf<bool, Auto>.FromT1(Auto.Instance);
        _doBoardNameCellLabelling = OneOf<bool, Auto>.FromT1(Auto.Instance);
        _doRowColumnLabelling = OneOf<bool, Auto>.FromT0(false);
    }

    /// <summary>
    /// A namer with pre-provided board names. <paramref name="boardModelNames"/>
    /// must have at least as many entries as there are boards, or else
    /// rendering/selecting beyond its length throws.
    /// </summary>
    public ModelNamer(
        IEnumerable<ModelName> boardModelNames,
        IReadOnlyList<string>? numpadSpaceModelNames = null,
        OneOf<bool, Auto>? doSpaceNamingNumpadLayout = null,
        OneOf<bool, Auto>? doBoardNameCellLabelling = null,
        OneOf<bool, Auto>? doRowColumnLabelling = null
    ) {
        ArgumentNullException.ThrowIfNull(boardModelNames);
        _boardModelNames = boardModelNames.ToList();
        _columnModelNames = null;
        _rowModelNames = null;
        _playerMarks = null;
        _impasseMark = Space.ImpasseChar.ToString();
        _numpadSpaceModelNames = numpadSpaceModelNames?.ToList() ?? DefaultNumpadSpaceModelNames;
        _doSpaceNamingNumpadLayout = doSpaceNamingNumpadLayout ?? OneOf<bool, Auto>.FromT1(Auto.Instance);
        _doBoardNameCellLabelling = doBoardNameCellLabelling ?? OneOf<bool, Auto>.FromT1(Auto.Instance);
        _doRowColumnLabelling = doRowColumnLabelling ?? OneOf<bool, Auto>.FromT0(false);
    }

    /// <summary>
    /// A namer with pre-provided board, column, and row names. Each list must
    /// have at least as many entries as there are boards/columns/rows, or else
    /// rendering beyond its length throws.
    /// </summary>
    /// <param name="playerMarks">
    /// Optional pre-provided player display marks, in player-index order. Unlike
    /// the board/column/row names, player marks are nullable: when not supplied
    /// they are derived from the players' CommandNames (1-char marks) or the
    /// player index. The board/column/row lists are required because a board
    /// always has columns/rows and there is no fallback source for their names.
    /// </param>
    public ModelNamer(
        IEnumerable<ModelName> boardModelNames,
        IEnumerable<ModelName> columnModelNames,
        IEnumerable<ModelName> rowModelNames,
        IEnumerable<string>? playerMarks = null,
        string? impasseMark = null,
        IReadOnlyList<string>? numpadSpaceModelNames = null,
        OneOf<bool, Auto>? doSpaceNamingNumpadLayout = null,
        OneOf<bool, Auto>? doBoardNameCellLabelling = null,
        OneOf<bool, Auto>? doRowColumnLabelling = null
    ) {
        ArgumentNullException.ThrowIfNull(boardModelNames);
        ArgumentNullException.ThrowIfNull(columnModelNames);
        ArgumentNullException.ThrowIfNull(rowModelNames);
        _boardModelNames = boardModelNames.ToList();
        _columnModelNames = columnModelNames.ToList();
        _rowModelNames = rowModelNames.ToList();
        _playerMarks = playerMarks?.ToList();
        _impasseMark = impasseMark ?? Space.ImpasseChar.ToString();
        _numpadSpaceModelNames = numpadSpaceModelNames?.ToList() ?? DefaultNumpadSpaceModelNames;
        _doSpaceNamingNumpadLayout = doSpaceNamingNumpadLayout ?? OneOf<bool, Auto>.FromT1(Auto.Instance);
        _doBoardNameCellLabelling = doBoardNameCellLabelling ?? OneOf<bool, Auto>.FromT1(Auto.Instance);
        _doRowColumnLabelling = doRowColumnLabelling ?? OneOf<bool, Auto>.FromT0(false);
    }

    /// <summary>
    /// A namer with pre-provided column and row names; board names use the
    /// default numbering (board <c>i</c> is <c>i + 1</c>). Each list must have at
    /// least as many entries as there are columns/rows, or else rendering beyond
    /// its length throws.
    /// </summary>
    public ModelNamer(
        IEnumerable<ModelName> columnModelNames,
        IEnumerable<ModelName> rowModelNames,
        IEnumerable<string>? playerMarks = null,
        string? impasseMark = null,
        IReadOnlyList<string>? numpadSpaceModelNames = null,
        OneOf<bool, Auto>? doSpaceNamingNumpadLayout = null,
        OneOf<bool, Auto>? doBoardNameCellLabelling = null,
        OneOf<bool, Auto>? doRowColumnLabelling = null
    ) {
        ArgumentNullException.ThrowIfNull(columnModelNames);
        ArgumentNullException.ThrowIfNull(rowModelNames);
        _boardModelNames = null;
        _columnModelNames = columnModelNames.ToList();
        _rowModelNames = rowModelNames.ToList();
        _playerMarks = playerMarks?.ToList();
        _impasseMark = impasseMark ?? Space.ImpasseChar.ToString();
        _numpadSpaceModelNames = numpadSpaceModelNames?.ToList() ?? DefaultNumpadSpaceModelNames;
        _doSpaceNamingNumpadLayout = doSpaceNamingNumpadLayout ?? OneOf<bool, Auto>.FromT1(Auto.Instance);
        _doBoardNameCellLabelling = doBoardNameCellLabelling ?? OneOf<bool, Auto>.FromT1(Auto.Instance);
        _doRowColumnLabelling = doRowColumnLabelling ?? OneOf<bool, Auto>.FromT0(false);
    }

    #endregion

    /// <summary>
    /// The mark drawn in a space that is an impasse (contested by two players in
    /// the same round). In emoji mode this is a single text-element emoji so it
    /// occupies the same display width as a player mark and does not break
    /// alignment.
    /// </summary>
    public string ImpasseMark => _impasseMark;
    /// <summary>
    /// The space names used in the numpad layout (the 3x3-and-smaller layout), in
    /// numpad position order (position 1 = bottom-left ... 9 = top-right). The
    /// default is the digits 1-9; emoji mode uses number-button emojis.
    /// </summary>
    public IReadOnlyList<string> NumpadSpaceModelNames => _numpadSpaceModelNames;
    /// <summary>
    /// Whether space names use the numpad layout (1-9) or the row/column layout
    /// (column name + row name). <c>Auto</c> resolves to the numpad layout for
    /// boards with fewer than 10 spaces, forced off when
    /// <see cref="IsRowColumnLabelling"/> is on.
    /// </summary>
    public OneOf<bool, Auto> DoSpaceNamingNumpadLayout => _doSpaceNamingNumpadLayout;
    /// <summary>
    /// Whether cell labels are prefixed with the board name. <c>Auto</c> resolves
    /// to true when there is more than one board; ignored (forced off) when
    /// <see cref="IsRowColumnLabelling"/> is on.
    /// </summary>
    public OneOf<bool, Auto> DoBoardNameCellLabelling => _doBoardNameCellLabelling;
    /// <summary>
    /// Whether the board uses row/column labelling (a header row of column names
    /// and a header column of row names) or space labelling (each space is
    /// named). <c>Auto</c> resolves to true for boards with more than 9 spaces
    /// (greater than 3x3).
    /// </summary>
    public OneOf<bool, Auto> DoRowColumnLabelling => _doRowColumnLabelling;

    /// <summary>
    /// The resolved <see cref="DoRowColumnLabelling"/> for the given board: the
    /// configured value, or, when <c>Auto</c>, true if the board is greater than
    /// 3x3 (more than 9 spaces).
    /// </summary>
    public bool IsRowColumnLabelling(BoardView board) {
        if (_doRowColumnLabelling.IsT0) {
            return _doRowColumnLabelling.AsT0;
        }
        return board.SpaceCount > 9;
    }

    /// <summary>
    /// The resolved <see cref="DoSpaceNamingNumpadLayout"/> for the given board:
    /// the configured value, or, when <c>Auto</c>, true for boards with fewer
    /// than 10 spaces (3x3 and smaller) unless <see cref="IsRowColumnLabelling"/>
    /// is on (in which case false).
    /// </summary>
    public bool IsSpaceNamingNumpadLayout(BoardView board) {
        if (_doSpaceNamingNumpadLayout.IsT0) {
            return _doSpaceNamingNumpadLayout.AsT0;
        }
        if (IsRowColumnLabelling(board)) {
            return false;
        }
        return board.SpaceCount < 10;
    }

    /// <summary>
    /// The resolved <see cref="DoBoardNameCellLabelling"/> for the given board:
    /// ignored (false) when <see cref="IsRowColumnLabelling"/> is on, otherwise
    /// the configured value or, when <c>Auto</c>, true when there is more than
    /// one board.
    /// </summary>
    public bool IsBoardNameCellLabelling(GameView gameView, BoardView board) {
        if (IsRowColumnLabelling(board)) {
            return false;
        }
        if (_doBoardNameCellLabelling.IsT0) {
            return _doBoardNameCellLabelling.AsT0;
        }
        return gameView.BoardsCount > 1;
    }

    /// <summary>
    /// The space's cell label (the part of the space name after any board-name
    /// prefix): the numpad-layout name (from <see cref="NumpadSpaceModelNames"/>)
    /// when <see cref="IsSpaceNamingNumpadLayout"/> is on, otherwise the column
    /// name followed by the row name.
    /// </summary>
    public string GetSpaceName(BoardView board, sbyte col, sbyte row) {
        if (IsSpaceNamingNumpadLayout(board)) {
            return GetNumpadLayoutSpaceName(board, col, row);
        }
        return GetColumnModelName(col, board.ColumnCount).CommandName
            + GetRowModelName(row, board.RowCount).CommandName;
    }

    /// <summary>
    /// The numpad-layout name for the given space: the entry in
    /// <see cref="NumpadSpaceModelNames"/> at the space's numpad position
    /// (1 = bottom-left ... 9 = top-right).
    /// </summary>
    public string GetNumpadLayoutSpaceName(BoardView board, sbyte col, sbyte row) {
        //7 8 9
        //4 5 6
        //1 2 3
        var numpadPosition = board.RowCount * (board.ColumnCount - 1) //top-left
            + col
            - row * board.ColumnCount
            + 1; //1-based
        return _numpadSpaceModelNames[numpadPosition - 1];
    }

    /// <summary>
    /// The name (<c>CommandName</c> + <c>DisplayName</c>) of the board at
    /// <paramref name="boardIndex"/>. The default namer derives
    /// <c>(boardIndex + 1)</c> for any index; a pre-provided namer looks the
    /// index up in its list, throwing if the index is beyond the list's length.
    /// </summary>
    public ModelName GetBoardModelName(int boardIndex) {
        if (_boardModelNames is null) {
            var name = (boardIndex + 1).ToString();
            return new ModelName(name, name);
        }
        if (boardIndex < 0 || boardIndex >= _boardModelNames.Count) {
            throw new ArgumentOutOfRangeException(nameof(boardIndex), $"Board index {boardIndex} is out of range for the {_boardModelNames.Count} pre-provided board names.");
        }
        return _boardModelNames[boardIndex];
    }

    /// <summary>
    /// The name (<c>CommandName</c> + <c>DisplayName</c>) of the column at
    /// <paramref name="colIndex"/> (0-based from the left) on a board with
    /// <paramref name="columnCount"/> columns. The default namer derives the
    /// base-26 (A=0, B=1, ..., Z=25) letters of <paramref name="colIndex"/>,
    /// left-padded with <c>'A'</c> to the width needed for
    /// <paramref name="columnCount"/> columns (1 letter for up to 26 columns, 2
    /// for up to 676, and so on) — the letter analogue of the default namer's
    /// zero-padded row numbers; a pre-provided namer looks <paramref
    /// name="colIndex"/> up in its list (0-based from the left), throwing if
    /// beyond the list's length.
    /// </summary>
    public ModelName GetColumnModelName(int colIndex, int columnCount) {
        if (_columnModelNames is null) {
            var name = ToAPaddedColumnLetters(colIndex, columnCount);
            return new ModelName(name, name);
        }
        if (colIndex < 0 || colIndex >= _columnModelNames.Count) {
            throw new ArgumentOutOfRangeException(nameof(colIndex), $"Column index {colIndex} is out of range for the {_columnModelNames.Count} pre-provided column names.");
        }
        return _columnModelNames[colIndex];
    }

    /// <summary>
    /// The default (no pre-provided column names) column name for
    /// <paramref name="colIndex"/> (0-based from the left) on a board with
    /// <paramref name="columnCount"/> columns: the base-26 (A=0, B=1, ..., Z=25)
    /// letters of <paramref name="colIndex"/>, left-padded with <c>'A'</c> to the
    /// width needed for <paramref name="columnCount"/> columns.
    /// </summary>
    private static string ToAPaddedColumnLetters(int colIndex, int columnCount) {
        // Width is the number of base-26 digits of the largest column index
        // (columnCount - 1): 1 for up to 26 columns, 2 for up to 676, and so on.
        var width = 1;
        var maxIndex = columnCount - 1;
        while (maxIndex >= 26) {
            maxIndex /= 26;
            width += 1;
        }
        var chars = new char[width];
        for (var i = width - 1; i >= 0; i -= 1) {
            chars[i] = (char)('A' + (colIndex % 26));
            colIndex /= 26;
        }
        return new string(chars);
    }

    /// <summary>
    /// The name (<c>CommandName</c> + <c>DisplayName</c>) of the row at
    /// <paramref name="rowIndex"/> (0-based from the top) on a board with
    /// <paramref name="rowCount"/> rows.
    /// <para>
    /// <paramref name="rowIndex"/> is 0-based from the top (the top row is 0).
    /// For the default namer, the row's <c>CommandName</c> and <c>DisplayName</c>
    /// are the 1-based-from-bottom row number (<c>rowCount - rowIndex</c>),
    /// zero-padded to the width of <paramref name="rowCount"/>; for a
    /// pre-provided namer, <paramref name="rowIndex"/> indexes the list directly
    /// (0-based from the top), throwing if beyond the list's length.
    /// </para>
    /// </summary>
    public ModelName GetRowModelName(int rowIndex, int rowCount) {
        if (_rowModelNames is null) {
            var number = rowCount - rowIndex;
            var width = (int)Math.Log10(rowCount) + 1;
            var name = number.ToString().PadLeft(width, '0');
            return new ModelName(name, name);
        }
        if (rowIndex < 0 || rowIndex >= _rowModelNames.Count) {
            throw new ArgumentOutOfRangeException(nameof(rowIndex), $"Row index {rowIndex} is out of range for the {_rowModelNames.Count} pre-provided row names.");
        }
        return _rowModelNames[rowIndex];
    }

    /// <summary>
    /// The display Mark of the player at <paramref name="playerIndex"/>. If a
    /// pre-provided <c>PlayerMarks</c> list was given to the namer, that entry
    /// is used; otherwise the default: the player's <c>CommandName</c> when it
    /// is a single character, or the <c>playerIndex</c> otherwise. A player's
    /// <c>CommandName</c> (their typeable identity, e.g. a Bluesky handle)
    /// does not apply to the board; the Mark is what is drawn in a space the
    /// player occupies.
    /// </summary>
    public string GetPlayerMark(int playerIndex, PlayersState playersState) {
        if (_playerMarks is not null) {
            if (playerIndex < 0 || playerIndex >= _playerMarks.Count) {
                throw new ArgumentOutOfRangeException(nameof(playerIndex), $"Player index {playerIndex} is out of range for the {_playerMarks.Count} pre-provided player marks.");
            }
            return _playerMarks[playerIndex];
        }
        var commandName = playersState.PlayerInfos[playerIndex].CommandName;
        return commandName.Length == 1 ? commandName : playerIndex.ToString();
    }

    /// <summary>
    /// The combined display name of the player at <paramref name="playerIndex"/>: the Mark alone
    /// when it equals the player's <c>CommandName</c>, otherwise
    /// <c>"CommandName(Mark)"</c>.
    /// </summary>
    public string GetPlayerDisplayName(int playerIndex, PlayersState playersState) {
        var mark = GetPlayerMark(playerIndex, playersState);
        var commandName = playersState.PlayerInfos[playerIndex].CommandName;
        return commandName == mark ? mark : $"{commandName}({mark})";
    }

    /// <summary>
    /// Builds a mapping of player index to typeable command name, so that
    /// actions that require choosing a player (like choosing which player is
    /// ready in hotseat mode) can be done with keyboard commands.  If a
    /// player's CommandName is a typeable character, use that.  If not, assign
    /// an alternate unused char for the player.  Only currently used in
    /// `MnkeyFog.CommandLine`.
    /// </summary>
    public OrderedDictionary<int, string> BuildPlayerToTypeableCommandNameMap(IEnumerable<Player> availablePlayers) {
        // Build alternate key mapping for ALL players before entering loop
        // Keys are uppercase only (A-Z, 0-9)
        var usedTypeableCommandNames = availablePlayers
            .Select(p => p.Info.CommandName)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var playerIndexToTypeableCommandName = new OrderedDictionary<int, string>();

        foreach (var player in availablePlayers) {
            // Check if CommandName is typeable (ASCII letter or digit)
            bool isTypeable = (player.Info.CommandName.Length == 1)
                && Regex.IsMatch(player.Info, "[ABCDEFGHJKLMNOPSTUVWXYZ1-9]", RegexOptions.IgnoreCase); //remove I, R, 0 (zero) and Q.  I and O for confusion, R and Q for command collisions.

            if (isTypeable) {
                // Typeable CommandName - use it itself
                playerIndexToTypeableCommandName[player.Index] = player.Info.CommandName;
            } else {
                // Non-typeable CommandName (emoji, Snowman, etc.) - assign alternate typeable command name

                // Try digits first (1-9)
                // Stop if we've exhausted digits (after '9').
                // Start at 1 because "0" looks too much like "O"
                for (int numKeyIndex = 1; numKeyIndex < 10; numKeyIndex += 1) {
                    string digitTypeableCommandName = ((char)('0' + numKeyIndex)).ToString();
                    if (usedTypeableCommandNames.Contains(digitTypeableCommandName)) {
                        continue;
                    } else {
                        playerIndexToTypeableCommandName[player.Index] = digitTypeableCommandName;
                        usedTypeableCommandNames.Add(digitTypeableCommandName);
                        break;
                    }
                }

                if (!playerIndexToTypeableCommandName.ContainsKey(player.Index)) {
                    // If needed, use letters (A-Z)
                    // stop at 26 since then we've exhausted letters.
                    for (int letterKeyIndex = 0; letterKeyIndex < 26; letterKeyIndex += 1) {
                        string letterTypeableCommandName = ((char)('A' + letterKeyIndex)).ToString();
                        if (usedTypeableCommandNames.Contains(letterTypeableCommandName)) {
                            continue;
                        } else {
                            playerIndexToTypeableCommandName[player.Index] = letterTypeableCommandName;
                            usedTypeableCommandNames.Add(letterTypeableCommandName);
                            break;
                        }
                    }
                }
            }
        }

        return playerIndexToTypeableCommandName;
    }

    public bool TryGetBoardIndexByCommandName(string boardName, int boardsCount, out sbyte boardIndex) {
        if (_boardModelNames is null) {
            var boardNameAsSbyte = sbyte.Parse(boardName);
            boardIndex = (boardNameAsSbyte - 1).AsSByte;
            if (boardIndex >= 0 && boardIndex < boardsCount) {
                return true;
            }
            boardIndex = -1;
            return false;
        }
        for (sbyte i = 0; i < boardsCount && i < _boardModelNames.Count; i += 1) {
            if (string.Equals(_boardModelNames[i].CommandName, boardName, StringComparison.OrdinalIgnoreCase)) {
                boardIndex = i;
                return true;
            }
        }
        boardIndex = -1;
        return false;
    }

    public OneOf<NotFound, Result<sbyte>> GetBoardIndexByCommandName(string boardName, int boardsCount) {
        if (TryGetBoardIndexByCommandName(boardName, boardsCount, out var boardIndex)) {
            return new Result<sbyte>(boardIndex);
        } else {
            return new NotFound();
        }
    }

    /// <summary>
    /// The graphical representation of a pickable space: the space's command
    /// name (the text a player types to play the space).  This is the space
    /// name; the decision of *whether* to show it (vs. an occupying mark) is
    /// made by <see cref="GetSpaceBody"/>.
    /// </summary>
    public string SpaceCommandName(GameView gameView, sbyte boardIndex, sbyte col, sbyte row) {
        ArgumentNullException.ThrowIfNull(gameView);
        var boardView = gameView.GetBoardViewByIndex(boardIndex);
        return boardView.GetSpaceName(this, gameView, col, row);
    }

    /// <summary>
    /// The text drawn in a space's body.  When <paramref name="doShowSpaceCommandName"/>
    /// is true and the space is empty on an active board, show the space's
    /// command name (<see cref="SpaceCommandName"/>); otherwise show the
    /// occupying mark.  Fog-of-war filtering is applied upstream by the
    /// <see cref="BoardView"/> (and, once the game is over, the
    /// <see cref="BoardView"/> shows every mark), so this resolves to marks for
    /// all spaces when the game is over.
    /// </summary>
    public string GetSpaceBody(GameView gameView, sbyte boardIndex, sbyte col, sbyte row, bool doShowSpaceCommandName) {
        ArgumentNullException.ThrowIfNull(gameView);
        var boardView = gameView.GetBoardViewByIndex(boardIndex);
        var spaceView = boardView.GetSpaceView(col, row);

        if (
            doShowSpaceCommandName
            && !spaceView.MarkIndex.HasValue
            && !boardView.IsDone
        ) {
            return SpaceCommandName(gameView, boardIndex, col, row);
        } else if (spaceView.MarkIndex is null) {
            return string.Empty;
        } else if (spaceView.MarkIndex == Space.ImpasseMarkIndex) {
            return _impasseMark;
        } else {
            return GetPlayerMark(spaceView.MarkIndex.Value, gameView.PlayersState);
        }
    }

    private static readonly List<ModelName> EmojiColumnNames = BuildEmojiColumnNames();
    private static readonly List<ModelName> EmojiRowNames = BuildEmojiRowNames();
    private static readonly string[] EmojiPlayerMarks = [
        "\u274E",        // ❎
        "\u2B55",        // ⭕
        "\U0001F4A0",    // 💠
        "\u2B50",        // ⭐
        "\U0001F533",    // 🔳
        "\U0001F536",    // 🔶
        "\u2747\uFE0F",  // ❇️
        "\U0001F300",    // 🌀
        "\U0001F7E3",    // 🟣
        "\U0001FA77",    // 🩷
        "\U0001F6D1",    // 🛑
        "\U0001F7EB",    // 🟫
        "\u2734\uFE0F",  // ✴️
        "\U0001F518",    // 🔘
        "\U0001F4A7",    // 💧
        "\U0001F9FF"     // 🧿
    ];

    private static readonly string[] EmojiNumpadSpaceModelNames = BuildEmojiNumpadNames();

    /// <summary>
    /// The emoji-mode namer: column labels are keycap numbers (0–9 as keycaps,
    /// 10 as keycap-ten, 11–14 as circled numbers), row labels are fullwidth
    /// letters (Ａ–Ｏ), player marks are a fixed emoji sequence, and the numpad-layout
    /// space names are the keycap digits 1–9. Small boards (≤9 spaces) use the
    /// numpad layout; larger boards use row/column labelling; and the board name
    /// is never prefixed to a space name. Board names use the default numbering.
    /// </summary>
    public static ModelNamer Emoji { get; } = new ModelNamer(
        columnModelNames: EmojiColumnNames,
        rowModelNames: EmojiRowNames,
        playerMarks: EmojiPlayerMarks,
        impasseMark: "\u2694\uFE0F", //⚔️ crossed swords
        numpadSpaceModelNames: EmojiNumpadSpaceModelNames,
        doSpaceNamingNumpadLayout: OneOf<bool, Auto>.FromT1(Auto.Instance),
        doBoardNameCellLabelling: OneOf<bool, Auto>.FromT0(false),
        doRowColumnLabelling: OneOf<bool, Auto>.FromT1(Auto.Instance)
    );

    private static string[] BuildEmojiNumpadNames() {
        var names = new string[9];
        for (var i = 1; i <= 9; i += 1) {
            names[i - 1] = $"{(char)('0' + i)}\uFE0F\u20E3";
        }
        return names;
    }

    private static List<ModelName> BuildEmojiColumnNames() {
        var names = new List<ModelName>();
        for (var i = 0; i <= 9; i += 1) {
            names.Add(new ModelName(i.ToString(CultureInfo.InvariantCulture), $"{(char)('0' + i)}\uFE0F\u20E3"));
        }
        names.Add(new ModelName("10", "\U0001F51F"));
        for (var i = 11; i <= 14; i += 1) {
            names.Add(new ModelName(i.ToString(CultureInfo.InvariantCulture), $"{(char)(0x246A + (i - 11))}"));
        }
        return names;
    }

    private static List<ModelName> BuildEmojiRowNames() {
        var names = new List<ModelName>();
        for (var i = 0; i <= 14; i += 1) {
            var letter = (char)('A' + i);
            var fullwidth = (char)(0xFF21 + i);
            names.Add(new ModelName(letter.ToString(), $"{fullwidth}"));
        }
        return names;
    }
}
