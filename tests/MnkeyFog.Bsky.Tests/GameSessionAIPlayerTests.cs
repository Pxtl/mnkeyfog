// SPDX-License-Identifier: MIT

using MnkeyFog.Model;
using MnkeyFog.Model.MNKGame;
using MnkeyFog.Model.PlayerAIs;

namespace MnkeyFog.Bsky.Tests;

public class GameSessionAIPlayerTests {
    private static MNKTemplate PlainTemplate() {
        var b = MNKBoardRuleset.CreateBoardBuilder(3, 3);
        return new MNKTemplate("mnk", "Plain 3x3", [1, 2, 3], [b], isKriegspiel: false, isSynchronousMode: false);
    }

    private static GameSession MakeSession(int players) {
        var marks = new List<PlayerInfo>();
        for (var i = 0; i < players; i++) {
            marks.Add(new PlayerInfo(((char)('A' + i)).ToString()));
        }
        return new GameSession("G", "at://u", "creator", marks, PlainTemplate(), TurnInterval.Default);
    }

    [Fact]
    public void AddAIPlayer_ClaimsNextSlot_SetsCommandName() {
        var s = MakeSession(players: 2);

        var result = s.AddAIPlayer(new RandomAI());

        result.IsT0.Should().BeTrue();
        result.AsT0.Value.CommandName.Should().Be("🤖 Randy");
        s.AIPlayers.Count.Should().Be(1);
        s.AIPlayers.Should().ContainKey(1); // creator is 0; the AI claims the next free slot
    }

    [Fact]
    public void IsAIPlayer_AfterAdd_IsTrue() {
        var s = MakeSession(players: 2);
        s.AddAIPlayer(new RandomAI());

        s.IsAIPlayer(1).Should().BeTrue();
        s.IsAIPlayer(0).Should().BeFalse();
    }

    [Fact]
    public void GetAIPlayer_AfterAdd_ReturnsAI() {
        var s = MakeSession(players: 2);
        var ai = new RandomAI();
        s.AddAIPlayer(ai);

        s.GetAIPlayer(1).Should().BeSameAs(ai);
        s.GetAIPlayer(0).Should().BeNull();
    }

    [Fact]
    public void AddAIPlayer_Collision_SuffixesName() {
        var s = MakeSession(players: 3);
        s.AddAIPlayer(new RandomAI());
        var second = s.AddAIPlayer(new RandomAI());

        second.IsT0.Should().BeTrue();
        second.AsT0.Value.CommandName.Should().Be("🤖 Randy2");
    }

    [Fact]
    public void AddAIPlayer_AfterHumanJoin_ClaimsNextSlot() {
        var s = MakeSession(players: 3);
        s.Join("d2"); // claims slot 1

        s.AddAIPlayer(new RandomAI());

        s.AIPlayers.Should().ContainKey(2); // the AI claims slot 2 (after the human)
        s.AIPlayers.Should().NotContainKey(1);
    }

    [Fact]
    public void AddAIPlayer_GameFull_ReturnsError() {
        var s = MakeSession(players: 2);
        s.Join("d2"); // now full (creator + d2)

        var result = s.AddAIPlayer(new RandomAI());

        result.IsT1.Should().BeTrue();
    }

    [Fact]
    public void PlayAITurns_NotAITurn_ReturnsFalse() {
        var s = MakeSession(players: 2);
        s.AddAIPlayer(new RandomAI());

        // It's the creator's turn (player 0), not the AI's turn.
        s.PlayAITurns().Should().BeFalse();
    }

    [Fact]
    public void PlayAITurns_PlaysAIMove() {
        var s = MakeSession(players: 2);
        s.AddAIPlayer(new RandomAI());

        // The creator (player 0) makes a move, consuming their turn.
        s.Attempt(0, new MNKAction(0, 0, 0));
        s.GameState.ExecutePendingActions();

        // Now it's the AI's turn (player 1).
        s.PlayAITurns().Should().BeTrue();

        // The AI (mark B, index 1) should have made a move.
        s.GameState.Boards[0].AsSpaceEnumerable()
            .Any(sp => sp.Space.MarkIndex == 1).Should().BeTrue();
    }

    [Fact]
    public void PlayerAIFactory_CreateRandomAI() {
        var ai = PlayerAIFactory.Create("RandomAI");
        ai.Should().BeOfType<RandomAI>();
    }

    [Fact]
    public void PlayerAIFactory_CreateAllLevels() {
        PlayerAIFactory.Create("ClodAI").Should().BeOfType<ClodAI>();
        PlayerAIFactory.Create("AsterAI").Should().BeOfType<AsterAI>();
        PlayerAIFactory.Create("EagerAI").Should().BeOfType<EagerAI>();
        PlayerAIFactory.Create("MontyAI").Should().BeOfType<MontyAI>();
        PlayerAIFactory.Create("CarlaAI").Should().BeOfType<CarlaAI>();
    }

    [Fact]
    public void PlayerAIFactory_UnknownName_FallsBackToRandomAI() {
        var ai = PlayerAIFactory.Create("UnknownAI");
        ai.Should().BeOfType<RandomAI>();
    }

    [Fact]
    public void PlayerAIFactory_CreateByDifficulty_AllLevels() {
        PlayerAIFactory.CreateByDifficulty(1).Should().BeOfType<RandomAI>();
        PlayerAIFactory.CreateByDifficulty(2).Should().BeOfType<ClodAI>();
        PlayerAIFactory.CreateByDifficulty(3).Should().BeOfType<AsterAI>();
        PlayerAIFactory.CreateByDifficulty(4).Should().BeOfType<EagerAI>();
        PlayerAIFactory.CreateByDifficulty(5).Should().BeOfType<MontyAI>();
        PlayerAIFactory.CreateByDifficulty(6).Should().BeOfType<CarlaAI>();
    }

    [Fact]
    public void PlayerAIFactory_CreateByDifficulty_Invalid_Throws() {
        Assert.Throws<ArgumentOutOfRangeException>(() => PlayerAIFactory.CreateByDifficulty(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => PlayerAIFactory.CreateByDifficulty(7));
    }
}
