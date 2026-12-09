using Newtonsoft.Json;

namespace MnkeyFog.Text;

public record class BoardRendererConfiguration {
    #region constructors
    public BoardRendererConfiguration(
        int cellWidth,
        char? cellColumnSeparator, char? cellRowSeparator,
        char? topLeftCorner, char? topIntersection, char? topRightCorner,
        char? leftIntersection, char? middleIntersection, char? rightIntersection,
        char? bottomLeftCorner, char? bottomIntersection, char? bottomRightCorner,
        string emptyBoardLeader, string doneBoardLeader, Func<string, string> boardNameMappingToBoardLeader,
        bool showRowColumnLabels = false,
        char padChar = ' ',
        int? cellRowSeparatorWidth = null,
        string emptyCell = ""
    ) {
        CellWidth = cellWidth;
        CellColumnSeparatorChar = cellColumnSeparator;
        CellRowSeparatorChar = cellRowSeparator;
        TopLeftCornerChar = topLeftCorner;
        TopIntersectionChar = topIntersection;
        TopRightCornerChar = topRightCorner;
        LeftIntersectionChar = leftIntersection;
        MiddleIntersectionChar = middleIntersection;
        RightIntersectionChar = rightIntersection;
        BottomLeftCornerChar = bottomLeftCorner;
        BottomIntersectionChar = bottomIntersection;
        BottomRightCornerChar = bottomRightCorner;
        EmptyBoardLeader = emptyBoardLeader;
        DoneBoardLeader = doneBoardLeader;
        BoardNameMappingToBoardLeader = boardNameMappingToBoardLeader;
        ShowRowColumnLabels = showRowColumnLabels;
        PadChar = padChar;
        CellRowSeparatorWidth = cellRowSeparatorWidth ?? cellWidth;
        EmptyCell = emptyCell;
    }
    #endregion

    #region Data members
    public int CellWidth { get; }
    public char? CellColumnSeparatorChar { get; }
    public char? CellRowSeparatorChar { get; }
    public char? TopLeftCornerChar { get; }
    public char? TopIntersectionChar { get; }
    public char? TopRightCornerChar { get; }
    public char? LeftIntersectionChar { get; }
    public char? MiddleIntersectionChar { get; }
    public char? RightIntersectionChar { get; }
    public char? BottomLeftCornerChar { get; }
    public char? BottomIntersectionChar { get; }
    public char? BottomRightCornerChar { get; }
    public string EmptyBoardLeader { get; }
    public string DoneBoardLeader { get; }
    public Func<string, string> BoardNameMappingToBoardLeader { get; }
    public bool ShowRowColumnLabels { get; }
    /// <summary>
    /// The character used to pad cell bodies out to <see cref="CellWidth"/>.
    /// Defaults to a regular space; emoji mode uses a fullwidth space so an
    /// empty cell occupies the same display columns as a fullwidth mark.
    /// </summary>
    public char PadChar { get; }
    /// <summary>
    /// The number of separator characters in a row separator, which should equal
    /// the display column width of a single cell. Defaults to <see cref="CellWidth"/>
    /// (regular characters), but emoji mode uses fullwidth cells (2 display
    /// columns each) so it is 2.
    /// </summary>
    public int CellRowSeparatorWidth { get; }
    /// <summary>
    /// The body string drawn in an empty cell. Defaults to empty (the cell is
    /// padded with <see cref="PadChar"/>); emoji mode uses a small black square
    /// (\u25AA\uFE0F) so empty cells are visually distinct.
    /// </summary>
    public string EmptyCell { get; }
    #endregion

    private readonly string FinalFailoverString = " ";

    #region Calculated members

    [JsonIgnore]
    public string TopLeftCorner {
        get {
            if (HasLeftBorder && HasTopBorder) {
                return TopLeftCornerChar?.ToString() ?? FinalFailoverString;
            }
            return "";
        }
    }

    [JsonIgnore]
    public string TopIntersection {
        get {
            if (HasTopBorder) {
                if (HasColumnSeparators) {
                    return TopIntersectionChar?.ToString() ?? FinalFailoverString;
                } else {
                    return CellRowSeparatorChar?.ToString() ?? FinalFailoverString;
                }
            }
            return "";
        }
    }

    [JsonIgnore]
    public string TopRightCorner {
        get {
            if (HasRightBorder && HasTopBorder) {
                return TopRightCornerChar?.ToString() ?? FinalFailoverString;
            }
            return "";
        }
    }

    [JsonIgnore]
    public string LeftIntersection {
        get {
            if (HasLeftBorder) {
                if (HasRowSeparators) {
                    return LeftIntersectionChar?.ToString() ?? FinalFailoverString;
                } else {
                    return CellColumnSeparatorChar?.ToString() ?? FinalFailoverString;
                }
            }
            return "";
        }
    }

    [JsonIgnore]
    public string MiddleIntersection {
        get {
            if (HasColumnSeparators && HasRowSeparators) {
                return MiddleIntersectionChar?.ToString() ?? FinalFailoverString;
            } else if (HasRowSeparators) {
                return CellRowSeparatorChar?.ToString() ?? FinalFailoverString;
            } else if (HasColumnSeparators) {
                return CellColumnSeparatorChar?.ToString() ?? FinalFailoverString;
            }
            return "";
        }
    }

    [JsonIgnore]
    public string RightIntersection {
        get {
            if (HasRightBorder) {
                if (HasRowSeparators) {
                    return RightIntersectionChar?.ToString() ?? FinalFailoverString;
                } else {
                    return CellColumnSeparatorChar?.ToString() ?? FinalFailoverString;
                }
            }
            return "";
        }
    }


    [JsonIgnore]
    public string BottomLeftCorner {
        get {
            if (HasLeftBorder && HasBottomBorder) {
                return BottomLeftCornerChar?.ToString() ?? FinalFailoverString;
            }
            return "";
        }
    }

    [JsonIgnore]
    public string BottomIntersection {
        get {
            if (HasBottomBorder) {
                if (HasColumnSeparators) {
                    return BottomIntersectionChar?.ToString() ?? FinalFailoverString;
                } else {
                    return CellRowSeparatorChar?.ToString() ?? FinalFailoverString;
                }
            }
            return "";
        }
    }

    [JsonIgnore]
    public string BottomRightCorner {
        get {
            if (HasRightBorder && HasBottomBorder) {
                return BottomRightCornerChar?.ToString() ?? FinalFailoverString;
            }
            return "";
        }
    }

    [JsonIgnore]
    public string CellRowSeparator
    => HasRowSeparators
        ? new string(CellRowSeparatorChar ?? FinalFailoverString[0], CellRowSeparatorWidth)
        : "";

    [JsonIgnore]
    public string CellColumnSeparator
    => HasColumnSeparators
        ? (CellColumnSeparatorChar.ToString() ?? FinalFailoverString)
        : "";

    [JsonIgnore]
    public bool HasTopBorder => TopLeftCornerChar != null || TopRightCornerChar != null;

    [JsonIgnore]
    public bool HasBottomBorder => BottomLeftCornerChar != null || BottomRightCornerChar != null;

    [JsonIgnore]
    public bool HasLeftBorder => TopLeftCornerChar != null || BottomLeftCornerChar != null;

    [JsonIgnore]
    public bool HasRightBorder => TopRightCornerChar != null || BottomRightCornerChar != null;

    [JsonIgnore]
    public bool HasColumnSeparators => TopIntersectionChar != null || MiddleIntersectionChar != null || BottomIntersectionChar != null;

    [JsonIgnore]
    public bool HasRowSeparators => LeftIntersectionChar != null || MiddleIntersectionChar != null || RightIntersectionChar != null;
    #endregion

    // Factory methods for static configurations
    public static BoardRendererConfiguration FullPipes { get; } = new BoardRendererConfiguration(
        3, '│', '─',
        '┌', '┬', '┐',
        '├', '┼', '┤',
        '└', '┴', '┘',
        "  ", " ✓", boardName => boardName.PadLeft(2)
    );

    public static BoardRendererConfiguration Borderless { get; } = new BoardRendererConfiguration(
        3, null, null,
        null, null, null,
        null, null, null,
        null, null, null,
        "  ", " ✓", boardName => boardName.PadLeft(2)
    );

    public static BoardRendererConfiguration HashPipes { get; } = new BoardRendererConfiguration(
        3, '│', '─',
        null, null, null,
        null, '┼', null,
        null, null, null,
        "  ", " ✓", boardName => boardName.PadLeft(2)
    );

    /// <summary>
    /// The emoji-mode configuration: one-character fullwidth cells, no borders,
    /// and a fullwidth-space pad character so an empty cell occupies the same
    /// display columns as a mark.
    /// </summary>
    public static BoardRendererConfiguration Emoji { get; } = new BoardRendererConfiguration(
        cellWidth: 1,
        cellColumnSeparator: null, cellRowSeparator: null,
        topLeftCorner: null, topIntersection: null, topRightCorner: null,
        leftIntersection: null, middleIntersection: null, rightIntersection: null,
        bottomLeftCorner: null, bottomIntersection: null, bottomRightCorner: null,
        emptyBoardLeader: "", doneBoardLeader: "", boardName => boardName,
        showRowColumnLabels: true,
        padChar: '\u3000',
        emptyCell: "\u25AA\uFE0F"
    );
}
