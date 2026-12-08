// SPDX-License-Identifier: MIT

using MnkeyFog.Model;
using MnkeyFog.Model.MNKGame;
using MnkeyFog.Model.PlayerAIs;
using MnkeyFog.Model.Template;

namespace MnkeyFog.Bsky.Tests;

public class BskyGameServiceTests {
    private static List<PlayerInfo> TwoPlayers() => new() { new("X"), new("O") };

    private static MNKTemplate KriegspielTemplate() {
        var b = MNKBoardRuleset.CreateBoardBuilder(3, 3);
        return new MNKTemplate([b], isSynchronousMode: false, isKriegspiel: true);
    }

    private static MNKTemplate PlainTemplate() {
        var b = MNKBoardRuleset.CreateBoardBuilder(3, 3);
        return new MNKTemplate("mnk", "Plain 3x3", [1, 2, 3], [b], isKriegspiel: false, isSynchronousMode: false);
    }

    private static GameSession CreateGame(TestableGameService svc, string creator, IGameTemplate template, int players = 2) {
        var result = svc.Store.CreateGame($"at://did:plc:root/{Guid.NewGuid():N}", creator, players, template, TurnInterval.Default);
        return result.Match(
            created => created.Session,
            error => throw new Exception($"CreateGame failed: {error.Message}"));
    }

    [Fact]
    public void IsSecret_Kriegspiel_IsTrue() {
        var s = new GameSession("A", "at://u", "creator", TwoPlayers(), KriegspielTemplate(), TurnInterval.Default);
        s.IsSecret.Should().BeTrue();
    }

    [Fact]
    public void IsSecret_Plain_IsFalse() {
        var s = new GameSession("B", "at://u", "creator", TwoPlayers(), PlainTemplate(), TurnInterval.Default);
        s.IsSecret.Should().BeFalse();
    }

    [Fact]
    public async Task RenderPublic_Kriegspiel_ReturnsBoardHidden() {
        var svc = new TestableGameService();
        var s = new GameSession("C", "at://u", "creator", TwoPlayers(), KriegspielTemplate(), TurnInterval.Default);
        s.Join("d2");
        (await svc.RenderPublicBoardAsync(s, TestContext.Current.CancellationToken)).IsT1.Should().BeTrue();
    }

    [Fact]
    public async Task RenderPublic_Plain_ReturnsBoardView() {
        var svc = new TestableGameService();
        var s = new GameSession("D", "at://u", "creator", TwoPlayers(), PlainTemplate(), TurnInterval.Default);
        s.Join("d2");
        (await svc.RenderPublicBoardAsync(s, TestContext.Current.CancellationToken)).IsT0.Should().BeTrue();
    }

    [Fact]
    public void IsViewChanged_EnqueuedTrue_IsTrue() =>
        Assert.True(new Enqueued(true).IsViewChanged);

    [Fact]
    public void IsViewChanged_EnqueuedFalse_IsFalse() =>
        Assert.False(new Enqueued(false).IsViewChanged);

    [Fact]
    public void IsViewChanged_NewlyLearned_IsTrue() =>
        Assert.True(new NewlyLearned(1).IsViewChanged);

    [Fact]
    public void IsViewChanged_Resigned_IsTrue() =>
        Assert.True(new Resigned(0).IsViewChanged);

    [Fact]
    public void IsViewChanged_PositionAlreadyPlayed_IsFalse() =>
        Assert.False(new PositionAlreadyPlayed(0).IsViewChanged);

    [Fact]
    public void IsViewChanged_CannotTakeTurn_IsFalse() =>
        Assert.False(new CannotTakeTurn(0).IsViewChanged);

    [Fact]
    public void IsViewChanged_Quitting_IsTrue() =>
        Assert.True(new Quitting().IsViewChanged);

    [Fact]
    public async Task SendDmToPlayer_CapturesDm() {
        var svc = new TestableGameService();
        await svc.SendDmToPlayerAsync("did:plc:p1", "hello", TestContext.Current.CancellationToken);
        svc.DmLog.Should().HaveCount(1);
        svc.DmLog[0].Did.Should().Be("did:plc:p1");
        svc.DmLog[0].Text.Should().Be("hello");
    }

    [Fact]
    public void BoardView_HoldsText() =>
        Assert.Equal("  . . .", new BoardView("  . . .").Text);

    [Fact]
    public void BoardHidden_IsUnit() =>
        Assert.NotNull(new BoardHidden());

    // ── !list tests ──

    [Fact]
    public async Task List_NoGames_DmOnlyMessage() {
        var svc = new TestableGameService();
        await svc.TestHandleMessageAsync("did:plc:p1", "!list", TestContext.Current.CancellationToken);
        svc.TestedResponses.Single().Should().Contain("not in any games");
    }

    [Fact]
    public async Task List_PublicThread_Refused() {
        var svc = new TestableGameService();
        await svc.TestHandleMentionAsync("at://u", "did:plc:p1", "!list", TestContext.Current.CancellationToken);
        svc.TestedResponses.Single().Should().Contain("DM-only");
    }

    [Fact]
    public async Task List_OneGame_ShowsCodeTemplateAndTurn() {
        var svc = new TestableGameService();
        var template = PlainTemplate();
        var session = CreateGame(svc, "did:plc:p1", template);
        session.Join("did:plc:p2");
        svc.Store.JoinGame(session.Code, "did:plc:p2");
        // Simulate a resolved handle for the joiner (their CommandName).
        session.GameState.PlayersState.PlayerInfos[1].CommandName = "p2.bsky.social";

        await svc.TestHandleMessageAsync("did:plc:p2", "!list", TestContext.Current.CancellationToken);
        var response = svc.TestedResponses.Single();
        // Multi-char CommandName → default Mark is the player index (1), so the
        // display name is "CommandName(Mark)".
        response.Should().Contain($"[{session.Code}]").And.Contain(template.CommandName).And.Contain("p2.bsky.social(1)");
    }

    [Fact]
    public async Task List_YourTurn_ShowsTurnIndicator() {
        var svc = new TestableGameService();
        var template = PlainTemplate();
        var session = CreateGame(svc, "did:plc:p1", template);
        session.Join("did:plc:p2");
        svc.Store.JoinGame(session.Code, "did:plc:p2");

        // p1 (player X) has already played, so p2 (player O) is next.
        var moves = new ActionParser(new ModelNamer()).ParsePlay(session.GetViewFor("did:plc:p1"), ["5"]);
        // OneOf: T0 = IReadOnlyList<GameAction> (moves), T1 = CommandError (error).
        foreach (var move in moves.AsT0) {
            session.Attempt(0, move);
            session.GameState.ExecutePendingActions();
        }
        if (session.GameState.PlayersState.IsRoundOver) {
            session.GameState.EndRound(out _);
        }

        await svc.TestHandleMessageAsync("did:plc:p2", "!list", TestContext.Current.CancellationToken);
        svc.TestedResponses.Single().Should().Contain("your turn");
    }

    [Fact]
    public async Task List_MultipleGames_ShowsAllInOrder() {
        var svc = new TestableGameService();
        var template = PlainTemplate();
        var s1 = CreateGame(svc, "did:plc:p1", template);
        var s2 = CreateGame(svc, "did:plc:p1", template);
        s1.Join("did:plc:p2");
        s2.Join("did:plc:p2");
        svc.Store.JoinGame(s1.Code, "did:plc:p2");
        svc.Store.JoinGame(s2.Code, "did:plc:p2");

        await svc.TestHandleMessageAsync("did:plc:p2", "!list", TestContext.Current.CancellationToken);
        var response = svc.TestedResponses.Single();
        response.Should().Contain($"[{s1.Code}]").And.Contain($"[{s2.Code}]");
    }

    [Fact]
    public async Task List_StartedJustNow_ShowsJustNow() {
        var svc = new TestableGameService();
        var session = CreateGame(svc, "did:plc:p1", PlainTemplate());
        session.Join("did:plc:p2");
        svc.Store.JoinGame(session.Code, "did:plc:p2");

        await svc.TestHandleMessageAsync("did:plc:p2", "!list", TestContext.Current.CancellationToken);
        svc.TestedResponses.Single().Should().Contain("just now");
    }

    [Fact]
    public void FormatGameLine_MultipleGames_IsConsistent() {
        var template = PlainTemplate();
        var s1 = new GameSession("E1", "at://u1", "did:plc:p1", TwoPlayers(), template, TurnInterval.Default);
        s1.Join("did:plc:p2");
        s1.GameState.PlayersState.PlayerInfos[1].CommandName = "p2.bsky.social";
        var line = BskyGameService.FormatGameLine(s1, "did:plc:p2", new ModelNamer());
        // The joiner's CommandName is a handle (multi-char), so its default Mark
        // is the player index (1), and the display is "CommandName(Mark)".
        line.Should().Contain("[E1]").And.Contain(template.CommandName).And.Contain("p2.bsky.social(1)");
    }

    [Fact]
    public void FormatGameLine_ActiveGame_ShowsTurnElapsedAndInterval() {
        var template = PlainTemplate();
        var interval = new TurnInterval(TimeSpan.FromHours(1));
        var s1 = new GameSession("E1", "at://u1", "did:plc:p1", TwoPlayers(), template, interval);
        s1.Join("did:plc:p2");
        // Advance 'now' 5 minutes past the turn start so the awaiting elapsed is
        // deterministic, and pass it explicitly so the line is time-deterministic.
        var now = s1.TurnStartedAt.AddMinutes(5);
        var line = BskyGameService.FormatGameLine(s1, "did:plc:p2", new ModelNamer(), now: now);
        line.Should().Contain("turn 5m / 1h");
    }

    [Fact]
    public void FormatGameLine_EndedGame_HidesTurnInfo() {
        var template = PlainTemplate();
        var s1 = new GameSession("E1", "at://u1", "did:plc:p1", TwoPlayers(), template, TurnInterval.Default);
        s1.Join("did:plc:p2");
        s1.Resign(0); // resigning one of two players ends the game
        var line = BskyGameService.FormatGameLine(s1, "did:plc:p2", new ModelNamer());
        line.Should().Contain("ended").And.NotContain(" / ");
    }

    // ── !new player-count validation ──

    [Fact]
    public async Task New_InvalidPlayerCount_RejectedWithLegalCounts() {
        var svc = new TestableGameService();
        // basic-tictactoe only supports 2 players; 3 must be rejected, not silently re-defaulted.
        await svc.TestHandleMentionAsync("at://u", "did:plc:p1", "!new basic-tictactoe 3", TestContext.Current.CancellationToken);
        svc.TestedResponses.Single().Should().Contain("supports player-counts");
    }

    [Fact]
    public async Task New_NonNumericPlayerCount_Rejected() {
        var svc = new TestableGameService();
        await svc.TestHandleMentionAsync("at://u", "did:plc:p1", "!new basic-tictactoe abc", TestContext.Current.CancellationToken);
        svc.TestedResponses.Single().Should().Contain("not a valid player count");
    }

    [Fact]
    public async Task New_WithInterval_SetsSessionInterval() {
        var svc = new TestableGameService();
        await svc.TestHandleMentionAsync("at://u", "did:plc:p1", "!new basic-tictactoe 2 1h", TestContext.Current.CancellationToken);
        var session = svc.Store.GetActiveSessions().Single();
        session.Interval.Value.Should().Be(TimeSpan.FromHours(1));
    }

    [Fact]
    public async Task New_DefaultInterval_IsTwentyMinutes() {
        var svc = new TestableGameService();
        await svc.TestHandleMentionAsync("at://u", "did:plc:p1", "!new basic-tictactoe", TestContext.Current.CancellationToken);
        var session = svc.Store.GetActiveSessions().Single();
        session.Interval.Value.Should().Be(TimeSpan.FromMinutes(20));
    }

    [Fact]
    public async Task New_InvalidInterval_Rejected() {
        var svc = new TestableGameService();
        await svc.TestHandleMentionAsync("at://u", "did:plc:p1", "!new basic-tictactoe 2 99x", TestContext.Current.CancellationToken);
        svc.TestedResponses.Single().Should().Contain("not a valid turn interval");
    }

    // ── !resign tests ──

    [Fact]
    public async Task Resign_TwoPlayerGame_ConcedesToOtherPlayer() {
        var svc = new TestableGameService();
        var session = CreateGame(svc, "did:plc:p1", PlainTemplate());
        session.Join("did:plc:p2");
        svc.Store.JoinGame(session.Code, "did:plc:p2");

        await svc.TestHandleMessageAsync("did:plc:p2", "!resign", TestContext.Current.CancellationToken);
        var response = svc.TestedResponses.Single();
        response.Should().Contain("resigning");
        // p2 resigned, so p1 (player 0) is the only active player → game over.
        session.GameState.IsGameOver.Should().BeTrue();
        session.GameState.Winners.Single().CommandName.Should().Be("X");
    }

    [Fact]
    public async Task Resign_GameAlreadyOver_Errors() {
        var svc = new TestableGameService();
        var session = CreateGame(svc, "did:plc:p1", PlainTemplate());
        session.Join("did:plc:p2");
        svc.Store.JoinGame(session.Code, "did:plc:p2");

        // p2 resigns → game over (p1 is the only active player).
        await svc.TestHandleMessageAsync("did:plc:p2", "!resign", TestContext.Current.CancellationToken);
        // p2 tries again → the game is already over.
        await svc.TestHandleMessageAsync("did:plc:p2", "!resign", TestContext.Current.CancellationToken);
        svc.TestedResponses[1].Should().Contain("already over");
    }

    [Fact]
    public async Task Quit_IsNoLongerACommand() {
        var svc = new TestableGameService();
        var session = CreateGame(svc, "did:plc:p1", PlainTemplate());
        session.Join("did:plc:p2");
        svc.Store.JoinGame(session.Code, "did:plc:p2");

        await svc.TestHandleMessageAsync("did:plc:p2", "!quit", TestContext.Current.CancellationToken);
        svc.TestedResponses.Single().Should().Contain("Unknown command");
        // The game must still be running (a stray !quit must not end it for everyone).
        session.GameState.IsGameOver.Should().BeFalse();
    }

    [Fact]
    public async Task AddAIPlayer_AddsAIByDifficulty() {
        var svc = new TestableGameService();
        var session = CreateGame(svc, "did:plc:p1", PlainTemplate());

        await svc.TestHandleMessageAsync("did:plc:p1", "!addaiplayer 1", TestContext.Current.CancellationToken);

        svc.TestedResponses.Should().Contain(r => r.Contains("Added AI player"));
        session.AIPlayers.Count.Should().Be(1);
        // The AI claims the next unclaimed slot (slot 1, after the creator at 0).
        session.AIPlayers.Should().ContainKey(1);
        // Difficulty 1 is Randy (RandomAI).
        session.GetAIPlayer(1).Should().BeOfType<RandomAI>();
    }

    [Fact]
    public async Task AddAIPlayer_HigherDifficulty_CreatesThatLevel() {
        var svc = new TestableGameService();
        var session = CreateGame(svc, "did:plc:p1", PlainTemplate());

        await svc.TestHandleMessageAsync("did:plc:p1", "!addaiplayer 6", TestContext.Current.CancellationToken);

        session.AIPlayers.Should().ContainKey(1);
        // Difficulty 6 is Carla.
        session.GetAIPlayer(1).Should().BeOfType<CarlaAI>();
    }

    [Fact]
    public async Task AddAIPlayer_NoDifficulty_ReturnsError() {
        var svc = new TestableGameService();
        var session = CreateGame(svc, "did:plc:p1", PlainTemplate());

        await svc.TestHandleMessageAsync("did:plc:p1", "!addaiplayer", TestContext.Current.CancellationToken);

        svc.TestedResponses.Should().Contain(r => r.Contains("difficulty number"));
        session.AIPlayers.Count.Should().Be(0);
    }

    [Fact]
    public async Task AddAIPlayer_InvalidDifficulty_ReturnsError() {
        var svc = new TestableGameService();
        var session = CreateGame(svc, "did:plc:p1", PlainTemplate());

        await svc.TestHandleMessageAsync("did:plc:p1", "!addaiplayer 99", TestContext.Current.CancellationToken);

        svc.TestedResponses.Should().Contain(r => r.Contains("difficulty number"));
        session.AIPlayers.Count.Should().Be(0);
    }

    [Fact]
    public async Task AddAIPlayer_GameFull_ReturnsError() {
        var svc = new TestableGameService();
        var session = CreateGame(svc, "did:plc:p1", PlainTemplate());
        session.Join("did:plc:p2");
        svc.Store.JoinGame(session.Code, "did:plc:p2");
        // Now full (creator + p2).

        await svc.TestHandleMessageAsync("did:plc:p1", "!addaiplayer 1", TestContext.Current.CancellationToken);

        svc.TestedResponses.Should().Contain(r => r.Contains("full"));
        session.AIPlayers.Count.Should().Be(0);
    }
}
