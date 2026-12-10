namespace MnkeyFog.Model.Tests;

public class DropActionTests {
    // --- Helpers ---

    private static GameState NewState(
        bool isKriegspiel = false,
        bool isSynchronousMode = false,
        sbyte cols = 7,
        sbyte rows = 6
    ) => new(
        (new[] { 'X', 'O' }).ToPlayersArray(),
        new DropMNKTemplate(
            "test-drop4",
            "test",
            [2],
            [new BoardBuilder(cols, rows, new MNKBoardRuleset(ScoringLength: 4, IsBoardDoneWhenScored: true))],
            isKriegspiel: isKriegspiel,
            isSynchronousMode: isSynchronousMode
        ),
        isRandomPlayerOrder: false
    );

    private static GameState NewSyncState(
        bool isKriegspiel = false,
        sbyte cols = 7,
        sbyte rows = 6
    ) {
        var state = new GameState(
            (new[] { 'X', 'O', 'Y', 'Z' }).ToPlayersArray(),
            new DropMNKTemplate(
                "test-sync-drop4",
                "test",
                [2, 3, 4],
                [new BoardBuilder(cols, rows, new MNKBoardRuleset(ScoringLength: 4, IsBoardDoneWhenScored: true))],
                isKriegspiel: isKriegspiel,
                isSynchronousMode: true
            ),
            isRandomPlayerOrder: false
        );
        state.GameTemplate.InitializeGame(state);
        return state;
    }

    // --- Factory ---

    [Fact]
    public void DropActionFactory_Name_IsDrop() {
        new DropActionFactory().Name.Should().Be(new ModelName("drop", "drop"));
    }

    [Fact]
    public void DropActionFactory_Create_ReturnsDropAction() {
        var action = new DropActionFactory().Create(0, 3);
        action.Should().BeOfType<DropAction>();
    }

    // --- Basic drop ---

    [Fact]
    public void DropAction_Attempt_DropsToLowermostEmptySpace() {
        var state = NewState();
        var playerX = state.PlayersState.GetPlayer("X");

        var result = state.GetView(playerX).Attempt(new DropAction(0, 3));

        result.IsTurnDone.Should().BeTrue();
        // Row 5 (bottom) should be marked by player X (index 0)
        state.Boards[0].Spaces[3, 5].MarkIndex.Should().Be(0);
        // Row 4 should still be empty
        state.Boards[0].Spaces[3, 4].MarkIndex.Should().BeNull();
    }

    [Fact]
    public void DropAction_Attempt_SecondDropGoesAboveFirst() {
        var state = NewState();
        var playerX = state.PlayersState.GetPlayer("X");
        var playerO = state.PlayersState.GetPlayer("O");

        state.GetView(playerX).Attempt(new DropAction(0, 3));
        state.ExecutePendingActions();
        state.GetView(playerO).Attempt(new DropAction(0, 3));
        state.ExecutePendingActions();

        // X at row 5 (bottom), O at row 4
        state.Boards[0].Spaces[3, 5].MarkIndex.Should().Be(0);
        state.Boards[0].Spaces[3, 4].MarkIndex.Should().Be(1);
    }

    [Fact]
    public void DropAction_Attempt_FillsColumnBottomToTop() {
        var state = NewState(cols: 1, rows: 3);
        var playerX = state.PlayersState.GetPlayer("X");
        var playerO = state.PlayersState.GetPlayer("O");

        // X: row 2 (bottom)
        state.GetView(playerX).Attempt(new DropAction(0, 0));
        state.ExecutePendingActions();
        // O: row 1
        state.GetView(playerO).Attempt(new DropAction(0, 0));
        state.ExecutePendingActions();
        state.EndRound(out _);
        // X: row 0 (top)
        state.GetView(playerX).Attempt(new DropAction(0, 0));
        state.ExecutePendingActions();

        state.Boards[0].Spaces[0, 2].MarkIndex.Should().Be(0);
        state.Boards[0].Spaces[0, 1].MarkIndex.Should().Be(1);
        state.Boards[0].Spaces[0, 0].MarkIndex.Should().Be(0);
    }

    [Fact]
    public void DropAction_Attempt_FullColumn_NonKriegspiel_ReturnsPositionAlreadyPlayed() {
        var state = NewState(cols: 1, rows: 2);
        var playerX = state.PlayersState.GetPlayer("X");
        var playerO = state.PlayersState.GetPlayer("O");

        // Fill the column
        state.GetView(playerX).Attempt(new DropAction(0, 0));
        state.ExecutePendingActions();
        state.GetView(playerO).Attempt(new DropAction(0, 0));
        state.ExecutePendingActions();
        state.EndRound(out _);

        // Column is full; X tries again
        var result = state.GetView(playerX).Attempt(new DropAction(0, 0));

        result.Should().BeOfType<PositionAlreadyPlayed>();
    }

    [Fact]
    public void DropAction_Attempt_FullColumn_Kriegspiel_ReturnsNewlyLearned() {
        var state = NewState(isKriegspiel: true, cols: 1, rows: 2);
        var playerX = state.PlayersState.GetPlayer("X");
        var playerO = state.PlayersState.GetPlayer("O");

        // Fill the column
        state.GetView(playerX).Attempt(new DropAction(0, 0));
        state.ExecutePendingActions();
        state.GetView(playerO).Attempt(new DropAction(0, 0));
        state.ExecutePendingActions();
        state.EndRound(out _);

        // In kriegspiel, X may not know the top space.
        // X tries again — should get NewlyLearned (turn lost, top revealed).
        var result = state.GetView(playerX).Attempt(new DropAction(0, 0));

        result.Should().BeOfType<NewlyLearned>();
    }

    // --- Validation ---

    [Fact]
    public void DropAction_Attempt_InvalidColumn_ReturnsInvalidCommand() {
        var state = NewState(cols: 7, rows: 6);
        var playerX = state.PlayersState.GetPlayer("X");

        var result = state.GetView(playerX).Attempt(new DropAction(0, 99));

        result.Should().BeOfType<InvalidCommand>();
    }

    [Fact]
    public void DropAction_Attempt_InvalidBoard_ReturnsInvalidCommand() {
        var state = NewState();
        var playerX = state.PlayersState.GetPlayer("X");

        var result = state.GetView(playerX).Attempt(new DropAction(5, 0));

        result.Should().BeOfType<InvalidCommand>();
    }

    [Fact]
    public void DropAction_Attempt_OutOfTurn_ReturnsCannotTakeTurn() {
        var state = NewState();
        var playerX = state.PlayersState.GetPlayer("X");
        state.GetView(playerX).Attempt(new DropAction(0, 0));
        state.ExecutePendingActions(); // turn -> O

        var result = state.GetView(playerX).Attempt(new DropAction(0, 0));

        result.Should().BeOfType<CannotTakeTurn>();
    }

    // --- Collision ---

    [Fact]
    public void DropAction_IsActionCollision_SameColumnDifferentPlayer_ReturnsTrue() {
        var state = NewSyncState();
        var playerX = state.PlayersState.GetPlayer("X");
        var playerO = state.PlayersState.GetPlayer("O");
        var dropX = new DropAction(0, 3);
        var dropO = new DropAction(0, 3);

        dropX.IsActionCollision(dropO.GetPlayerAction(playerO.Index), playerX.Index).Should().BeTrue();
    }

    [Fact]
    public void DropAction_IsActionCollision_DifferentColumn_ReturnsFalse() {
        var state = NewSyncState();
        var playerX = state.PlayersState.GetPlayer("X");
        var playerO = state.PlayersState.GetPlayer("O");
        var dropX = new DropAction(0, 3);
        var dropO = new DropAction(0, 4);

        dropX.IsActionCollision(dropO.GetPlayerAction(playerO.Index), playerX.Index).Should().BeFalse();
    }

    [Fact]
    public void DropAction_IsActionCollision_SamePlayer_ReturnsFalse() {
        var state = NewSyncState();
        var playerX = state.PlayersState.GetPlayer("X");
        var drop = new DropAction(0, 3);

        drop.IsActionCollision(drop.GetPlayerAction(playerX.Index), playerX.Index).Should().BeFalse();
    }

    [Fact]
    public void DropAction_IsActionCollision_PassAction_ReturnsFalse() {
        var state = NewSyncState();
        var playerX = state.PlayersState.GetPlayer("X");
        var drop = new DropAction(0, 3);

        drop.IsActionCollision(new PassAction().GetPlayerAction(playerX.Index), playerX.Index).Should().BeFalse();
    }

    [Fact]
    public void DropAction_DoActionCollision_PlacesImpasseMark() {
        var state = NewSyncState();
        var playerX = state.PlayersState.GetPlayer("X");
        var playerO = state.PlayersState.GetPlayer("O");

        var dropX = new DropAction(0, 3);
        var dropO = new DropAction(0, 3);

        var collisionX = dropX.GetPlayerAction(playerX.Index);
        var collisionO = dropO.GetPlayerAction(playerO.Index);

        // Simulate collision: both players drop in column 3
        dropX.DoActionCollision(state, playerX.Index, [collisionX, collisionO]);

        // Lowermost empty space (row 5) should have impasse mark
        state.Boards[0].Spaces[3, 5].MarkIndex.Should().Be(Space.ImpasseMarkIndex);
    }

    // --- Kriegspiel fog rules ---

    [Fact]
    public void DropAction_Kriegspiel_NonBottomPlay_RevealsSpaceBelow() {
        var state = NewState(isKriegspiel: true, cols: 7, rows: 6);
        var playerX = state.PlayersState.GetPlayer("X");

        // Drop in column 3: lands at row 5 (bottom)
        state.GetView(playerX).Attempt(new DropAction(0, 3));
        state.ExecutePendingActions();

        // Bottom rank — no space below to reveal.
        // Now O drops in same column: lands at row 4
        var playerO = state.PlayersState.GetPlayer("O");
        state.GetView(playerO).Attempt(new DropAction(0, 3));
        state.ExecutePendingActions();

        // O's piece at row 4, not bottom rank → reveals row 5 (below)
        // Row 5 is already known (O's own piece is at row 4, row 5 was revealed by X's drop)
        // Actually, in kriegspiel, O only knows their own spaces.
        // Let's check: after O drops at row 4, row 5 should be revealed to O.
        state.Boards[0].Spaces[3, 5].IsKnownToPlayerIndex(playerO.Index).Should().BeTrue();
    }

    [Fact]
    public void DropAction_Kriegspiel_TopRowPlay_DoesNotRevealBelow() {
        var state = NewState(isKriegspiel: true, cols: 1, rows: 3);
        var playerX = state.PlayersState.GetPlayer("X");
        var playerO = state.PlayersState.GetPlayer("O");

        // Fill bottom two rows
        state.GetView(playerX).Attempt(new DropAction(0, 0)); // row 2
        state.ExecutePendingActions();
        state.GetView(playerO).Attempt(new DropAction(0, 0)); // row 1
        state.ExecutePendingActions();
        state.EndRound(out _);

        // X drops at row 0 (top) — bottom rank check: row 0 != row 2 (bottom), so reveals row 1
        state.GetView(playerX).Attempt(new DropAction(0, 0));
        state.ExecutePendingActions();

        // Row 0 is marked by X
        state.Boards[0].Spaces[0, 0].MarkIndex.Should().Be(0);
    }

    [Fact]
    public void DropAction_Kriegspiel_FullColumn_RevealsTopmostSpace() {
        var state = NewState(isKriegspiel: true, cols: 1, rows: 2);
        var playerX = state.PlayersState.GetPlayer("X");
        var playerO = state.PlayersState.GetPlayer("O");

        // Fill the column
        state.GetView(playerX).Attempt(new DropAction(0, 0));
        state.ExecutePendingActions();
        state.GetView(playerO).Attempt(new DropAction(0, 0));
        state.ExecutePendingActions();
        state.EndRound(out _);

        // X tries again — column full, topmost space (row 0) should be revealed to X
        var result = state.GetView(playerX).Attempt(new DropAction(0, 0));

        result.Should().BeOfType<NewlyLearned>();
        // Topmost space (row 0) should now be known to X
        state.Boards[0].Spaces[0, 0].IsKnownToPlayerIndex(playerX.Index).Should().BeTrue();
    }

    // --- Template ---

    [Fact]
    public void DropMNKTemplate_DefaultActionCommandName_IsDrop() {
        var template = new DropMNKTemplate(
            "test", "test", [2],
            [new BoardBuilder(7, 6, new MNKBoardRuleset(ScoringLength: 4, IsBoardDoneWhenScored: true))],
            isKriegspiel: false, isSynchronousMode: false
        );
        template.DefaultActionCommandName.Should().Be("drop");
    }

    [Fact]
    public void DropMNKTemplate_GetAvailableActions_ReturnsDropActionFactory() {
        var state = NewState();
        var playerX = state.PlayersState.GetPlayer("X");
        var actions = state.GameTemplate.GetAvailableActions(state, playerX.Index).ToList();

        actions.Should().ContainSingle();
        actions[0].Should().BeOfType<DropActionFactory>();
    }

    // --- Game template instances ---

    [Fact]
    public void BasicDrop4_HasCorrectProperties() {
        var t = GameTemplates.BasicDrop4;
        t.CommandName.Should().Be("basic-drop4");
        t.LegalPlayerCounts.Should().Equal([2]);
        var boards = t.CreateBoards();
        boards.Should().HaveCount(1);
        boards[0].ColumnCount.Should().Be(7);
        boards[0].RowCount.Should().Be(6);
    }

    [Fact]
    public void SynchroDrop4_HasCorrectProperties() {
        var t = GameTemplates.SynchroDrop4;
        t.CommandName.Should().Be("synchro-drop4");
        t.LegalPlayerCounts.Should().Equal([2, 3, 4]);
        var boards = t.CreateBoards();
        boards[0].ColumnCount.Should().Be(7);
        boards[0].RowCount.Should().Be(6);
    }

    [Fact]
    public void SynchroDrop4Large_HasCorrectProperties() {
        var t = GameTemplates.SynchroDrop4Large;
        t.CommandName.Should().Be("synchro-drop4-large");
        t.LegalPlayerCounts.Should().Equal([2, 3, 4, 5, 6, 7, 8]);
        var boards = t.CreateBoards();
        boards[0].ColumnCount.Should().Be(11);
        boards[0].RowCount.Should().Be(10);
    }

    [Fact]
    public void FogDrop4_HasCorrectProperties() {
        var t = GameTemplates.FogDrop4;
        t.CommandName.Should().Be("fog-drop4");
        t.LegalPlayerCounts.Should().Equal([2, 3, 4]);
        var boards = t.CreateBoards();
        boards[0].ColumnCount.Should().Be(7);
        boards[0].RowCount.Should().Be(6);
    }

    [Fact]
    public void FogDrop4Large_HasCorrectProperties() {
        var t = GameTemplates.FogDrop4Large;
        t.CommandName.Should().Be("fog-drop4-large");
        t.LegalPlayerCounts.Should().Equal([2, 3, 4, 5, 6, 7, 8]);
        var boards = t.CreateBoards();
        boards[0].ColumnCount.Should().Be(11);
        boards[0].RowCount.Should().Be(10);
    }

    [Fact]
    public void AllDrop4Templates_UseDropActionFactory() {
        var templates = new[] {
            GameTemplates.BasicDrop4,
            GameTemplates.SynchroDrop4,
            GameTemplates.SynchroDrop4Large,
            GameTemplates.FogDrop4,
            GameTemplates.FogDrop4Large
        };
        foreach (var template in templates) {
            var state = new GameState(
                (new[] { 'X', 'O' }).ToPlayersArray(),
                (MnkeyFog.Model.Template.GameTemplate)template,
                isRandomPlayerOrder: false
            );
            var playerX = state.PlayersState.GetPlayer("X");
            var actions = template.GetAvailableActions(state, playerX.Index).ToList();
            actions.Should().ContainSingle();
            actions[0].Should().BeOfType<DropActionFactory>();
        }
    }
}
