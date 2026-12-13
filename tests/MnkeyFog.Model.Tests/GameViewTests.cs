namespace MnkeyFog.Model.Tests;

public class GameViewTests {
    private GameView CreateGameView(params BoardBuilder[] builders) {
        var state = new GameState(
            (new[] { 'X', 'O' }).ToPlayersArray(),
            new MNKTemplate(builders, isSynchronousMode: false, isKriegspiel: false),
            isRandomPlayerOrder: false
        );
        return state.GetSpectatorView();
    }

    #region GetSpaceName
    [Fact]
    public void GetSpaceName_3x3TopRightSpace_AsExpected() {
        // top-right corner (row 0, col 2) in 3x3
        // board matches layout of numpad, 1 is bottom left.
        var namer = new ModelNamer();
        var code = CreateGameView(new BoardBuilder(3, 3)).GetSpaceName("", 2, 0, namer);
        code.Should().Be("9");
    }

    [Fact]
    public void GetSpaceName_4x4BottomLeftSpace_AsExpected() {
        // 4x4 board: (row 3, col 0), uses letter-number format, bottom left space
        var namer = new ModelNamer();
        var code = CreateGameView(new BoardBuilder(4, 4)).GetSpaceName("", 0, 3, namer);
        code.Should().Be("A1");
    }

    [Fact]
    public void GetSpaceName_MultiBoard_DefaultNamer_ReturnsBoardNamePrefixed() {
        // 2 boards; the default namer auto-enables board-name cell labelling for multi-board
        // games, so the space name is prefixed with the board name ("1" + "9").
        var namer = new ModelNamer { BoardModelNames = new[] { new ModelName("1", "1"), new ModelName("2", "2") } };
        var code = CreateGameView(new BoardBuilder(3, 3), new BoardBuilder(3, 3)).GetSpaceName("1", 2, 0, namer);
        code.Should().Be("19");
    }

    [Fact]
    public void GetSpaceName_MultiBoard_NoBoardNameLabelling_ReturnsNotPrefixed() {
        // doBoardNameCellLabelling: false disables the board-name prefix even for multi-board games.
        var namer = new ModelNamer { BoardModelNames = new[] { new ModelName("1", "1"), new ModelName("2", "2") }, DoBoardNameCellLabelling = false };
        var code = CreateGameView(new BoardBuilder(3, 3), new BoardBuilder(3, 3)).GetSpaceName("1", 2, 0, namer);
        code.Should().Be("9");
    }
    #endregion

    #region TryGetCoordinatesFromSpaceName
    [Fact]
    public void TryGetCoordinatesFrom3x3SpaceName_AsExpected() {
        var namer = new ModelNamer();
        var ok = CreateGameView(new BoardBuilder(3, 3, new MNKBoardRuleset()))
            .TryGetCoordinatesFromSpaceName("1", namer, out string boardName, out var col, out var row);
        ok.Should().BeTrue();
        boardName.Should().Be("1");
        col.Should().Be(0);
        row.Should().Be(2);
    }

    [Fact]
    public void TryGetCoordinatesFrom3x3SpaceName_Invalid() {
        var namer = new ModelNamer();
        var ok = CreateGameView(new BoardBuilder(3, 3, new MNKBoardRuleset())).TryGetCoordinatesFromSpaceName("99", namer, out string _, out _, out _);
        ok.Should().BeFalse();
    }

    [Fact]
    public void TryGetCoordinatesFrom4x4BottomLeftSpace_AsExpected() {
        // 4x4 board: (row 3, col 0), uses letter-number format, bottom left space
        var namer = new ModelNamer();
        var ok = CreateGameView(new BoardBuilder(4, 4, new MNKBoardRuleset())).TryGetCoordinatesFromSpaceName("A1", namer, out string boardName, out var col, out var row);
        boardName.Should().Be("1");
        ok.Should().BeTrue();
        col.Should().Be(0);
        row.Should().Be(3);
    }
    #endregion

    #region SpaceNameLength
    [Fact]
    public void SpaceNameLength_3x3Board_Returns1() {
        var namer = new ModelNamer();
        var view = CreateGameView(new BoardBuilder(3, 3, new MNKBoardRuleset()));
        var board = view.GetBoardViewByIndex(0);
        view.SpaceNameLength(board, namer).Should().Be(1);
    }

    [Fact]
    public void SpaceNameLength_26x10Board_ReturnsCorrect() {
        var namer = new ModelNamer();
        var view = CreateGameView(new BoardBuilder(26, 10, new MNKBoardRuleset()));
        var board = view.GetBoardViewByIndex(0);
        view.SpaceNameLength(board, namer).Should().Be(3); //2 digit s for 1-10, 1 digit for letter.
    }
    #endregion
}
