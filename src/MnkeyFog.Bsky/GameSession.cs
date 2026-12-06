// SPDX-License-Identifier: MIT

using MnkeyFog.Model;
using MnkeyFog.Model.MNKGame;
using MnkeyFog.Model.PlayerAIs;
using MnkeyFog.Model.Server;
using MnkeyFog.Model.Template;

namespace MnkeyFog.Bsky;

/// <summary>
/// Wraps a <see cref="GameState"/> with Bluesky metadata: the session's unique
/// code, the public thread where it was started, who created it, and a mapping
/// from player DIDs to player indices.
/// </summary>
public sealed class GameSession {
    #region data members
    /// <summary>The session's unique (short base32) code, e.g. "5F".</summary>
    public string Code { get; }

    /// <summary>
    /// The public-thread key (root post URI) where this game was started. Used
    /// to resolve "!join" / plain public mentions back to the game without
    /// requiring the player to know the code.
    /// </summary>
    public string UriKey { get; }

    public GameState GameState { get; }
    public string CreatorDid { get; }
    public DateTimeOffset StartedAt { get; }

    /// <summary>The interval after which a player who has not acted is timed out.</summary>
    public TurnInterval Interval { get; }

    /// <summary>
    /// When the current turn (round-robin) or round (synchronous) started
    /// awaiting. A player is timed out once this exceeds <see cref="Interval"/>.
    /// </summary>
    public DateTimeOffset TurnStartedAt { get; private set; }

    /// <summary>Maps Bluesky DIDs to player indices in the game.</summary>
    public IReadOnlyDictionary<string, int> PlayerDids => _playerByDid;
    private readonly ConcurrentDictionary<string, int> _playerByDid = new();

    /// <summary>Maps player indices to their <see cref="IPlayerAI"/> for AI-controlled slots.</summary>
    public IReadOnlyDictionary<int, IPlayerAI> AIPlayers => _aiPlayers;
    private readonly ConcurrentDictionary<int, IPlayerAI> _aiPlayers = new();
    #endregion

    public GameSession(string code, string uriKey, string creatorDid, IReadOnlyList<PlayerInfo> playerMarks, IGameTemplate template, TurnInterval interval) {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(uriKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(creatorDid);

        Code = code;
        UriKey = uriKey;
        CreatorDid = creatorDid;
        StartedAt = DateTimeOffset.UtcNow;
        Interval = interval;
        TurnStartedAt = StartedAt;
        GameState = new GameState(playerMarks.ToArray(), template, isRandomPlayerOrder: false);

        // Creator claims the first player slot. Their CommandName (their typeable
        // identity) is the handle, assigned by the message flow (HandleNewAsync)
        // after it resolves the handle from the DID.
        _playerByDid[creatorDid] = 0;
    }

    /// <summary>Restore a session from persisted state (crash recovery).</summary>
    internal GameSession(string code, string uriKey, string creatorDid, DateTimeOffset startedAt, TurnInterval interval, DateTimeOffset turnStartedAt, IReadOnlyDictionary<string, int> playerDids, GameState gameState, IReadOnlyList<PersistedAIPlayer>? aiPlayers = null) {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(uriKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(creatorDid);
        ArgumentNullException.ThrowIfNull(playerDids);
        ArgumentNullException.ThrowIfNull(gameState);

        Code = code;
        UriKey = uriKey;
        CreatorDid = creatorDid;
        StartedAt = startedAt;
        Interval = interval;
        TurnStartedAt = turnStartedAt;
        GameState = gameState;

        foreach (var (did, index) in playerDids) {
            _playerByDid[did] = index;
        }

        foreach (var (playerIndex, typeName) in aiPlayers ?? []) {
            _aiPlayers[playerIndex] = PlayerAIFactory.Create(typeName);
        }
    }

    #region player management
    /// <summary>
    /// Have the DID behind <paramref name="did"/> claim the next unclaimed player slot.
    /// </summary>
    public OneOf<Result<PlayerInfo>, CommandError> Join(string did) {
        ArgumentException.ThrowIfNullOrWhiteSpace(did);

        lock (_playerByDid) {
            if (_playerByDid.TryGetValue(did, out var existingIndex)) {
                return new Result<PlayerInfo>(GameState.PlayersState.PlayerInfos[existingIndex]);
            }

            var index = GetNextUnclaimedSlot();
            if (index < 0) {
                return new CommandError($"Game {Code} is full ({GameState.PlayersState.PlayerInfos.Count} players).");
            }

            _playerByDid[did] = index;
            return new Result<PlayerInfo>(GameState.PlayersState.PlayerInfos[index]);
        }
    }

    /// <summary>
    /// Add an <see cref="IPlayerAI"/> as a player, claiming the next unclaimed slot. The AI's
    /// <see cref="PlayerInfo.CommandName"/> is assigned from its <see cref="IPlayerAI.Description"/>
    /// (e.g. "🤖 Randy"), with a numeric suffix on collision.
    /// </summary>
    public OneOf<Result<PlayerInfo>, CommandError> AddAIPlayer(IPlayerAI ai) {
        ArgumentNullException.ThrowIfNull(ai);

        lock (_playerByDid) {
            var index = GetNextUnclaimedSlot();
            if (index < 0) {
                return new CommandError($"Game {Code} is full ({GameState.PlayersState.PlayerInfos.Count} players).");
            }

            _aiPlayers[index] = ai;
            var playerInfo = GameState.PlayersState.PlayerInfos[index];
            playerInfo.CommandName = MakeAICommandName(ai);
            return new Result<PlayerInfo>(playerInfo);
        }
    }

    /// <summary>True if the given player index is controlled by an <see cref="IPlayerAI"/>.</summary>
    public bool IsAIPlayer(int playerIndex) => _aiPlayers.ContainsKey(playerIndex);

    /// <summary>Get the <see cref="IPlayerAI"/> controlling the given player index, or null.</summary>
    public IPlayerAI? GetAIPlayer(int playerIndex)
        => _aiPlayers.TryGetValue(playerIndex, out var ai) ? ai : null;

    /// <summary>
    /// Plays all pending AI turns (the AI players take their turns automatically).
    /// Returns true if any AI turns were played.
    /// </summary>
    public bool PlayAITurns() {
        var playedAny = false;
        var guard = 0;
        // Guard against infinite loops (e.g., an AI that keeps passing in a
        // synchronous game).
        while (guard++ < 100) {
            var state = GameState;
            if (state.IsGameOver) {
                break;
            }

            var availablePlayers = state.PlayersState.PlayersAvailableForTurn.ToList();
            if (availablePlayers.Count != 1) {
                break; // not a single-player turn (synchronous game or no turn)
            }

            var player = availablePlayers[0];
            if (!IsAIPlayer(player.Index)) {
                break; // it's a human's turn
            }

            var ai = GetAIPlayer(player.Index)!;
            // A fresh view each iteration: the view is a snapshot, and the
            // move played below advances the underlying GameState.
            var view = new GameView(state, player.Index);
            ai.Attempt(view);
            playedAny = true;
        }
        return playedAny;
    }

    /// <summary>
    /// Find the next player index (0..N) not yet claimed by a DID or an AI, or -1 when the game is
    /// full. Must be called under the <see cref="_playerByDid"/> lock.
    /// </summary>
    private int GetNextUnclaimedSlot() {
        var claimedIndices = new HashSet<int>(_playerByDid.Values);
        claimedIndices.UnionWith(_aiPlayers.Keys);
        for (var i = 0; i < GameState.PlayersState.PlayerInfos.Count; i++) {
            if (!claimedIndices.Contains(i)) {
                return i;
            }
        }
        return -1;
    }

    /// <summary>
    /// Build an AI player's <see cref="PlayerInfo.CommandName"/>: "🤖 " + the first word of the
    /// AI's <see cref="IPlayerAI.Description"/>, with a numeric suffix (2, 3, …) on collision.
    /// </summary>
    private string MakeAICommandName(IPlayerAI ai) {
        var baseName = "🤖 " + GetAIName(ai);
        var taken = new HashSet<string>(
            GameState.PlayersState.PlayerInfos
                .Where(p => p.CommandName is not null)
                .Select(p => p.CommandName!));
        var name = baseName;
        for (var suffix = 2; taken.Contains(name); suffix++) {
            name = $"{baseName}{suffix}";
        }
        return name;
    }

    static string GetAIName(IPlayerAI ai) {
        var firstWord = ai.Description.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "AI";
        return firstWord.TrimEnd(',', '.', ':', '!', '?');
    }

    /// <summary>Get the player index for a Bluesky DID, or null if the DID is not playing.</summary>
    public int? GetPlayerIndex(string did) {
        return PlayerDids.TryGetValue(did, out var index) ? index : null;
    }
    #endregion

    #region game views
    /// <summary>Get the player-private (fogged) view for the given DID.</summary>
    public GameView GetViewFor(string did) {
        return GameState.GetView(GetPlayerIndex(did));
    }

    /// <summary>Get the fully-fogged spectator view (hides everything from everyone).</summary>
    public GameView GetSpectatorView() {
        return GameState.GetSpectatorView();
    }
    #endregion

    /// <summary>
    /// True if the game hides information from players (Kriegspiel fog) or
    /// plays synchronously, so moves should not be made in public threads.
    /// </summary>
    public bool IsSecret
        => GameState.GameTemplate.PlayManager is SynchronizedPlayManager
            || GameState.GameTemplate is MNKTemplate { IsKriegspiel: true };

    /// <summary>
    /// Reset the turn/round-start timer. Call when a new turn (round-robin) or
    /// round (synchronous) begins awaiting a player.
    /// </summary>
    public void MarkTurnStarted() {
        TurnStartedAt = DateTimeOffset.UtcNow;
    }

    #region commands
    /// <summary>Attempt a move for the given player. Returns the play result.</summary>
    public IPlayActionResult Attempt(int playerIndex, GameAction action) {
        var result = GameState.Attempt(action.GetPlayerAction(playerIndex));
        if (result.IsTurnDone && !GameState.IsGameOver) {
            // A turn was consumed and the game continues: the next active
            // player's turn clock starts now.
            MarkTurnStarted();
        }
        return result;
    }

    /// <summary>
    /// End the current round (synchronous mode) and start the next round's turn
    /// clock. The play managers only advance on round end, so this is where the
    /// round boundary resets the turn clock for synchronous games.
    /// </summary>
    public void EndRound() {
        GameState.EndRound(out _);
        if (!GameState.IsGameOver) {
            MarkTurnStarted();
        }
    }

    /// <summary>Resign the given player, conceding the game to the other players. Returns the resign result.</summary>
    public IPlayActionResult Resign(int playerIndex) {
        return GameState.GetView(playerIndex).ResignPlayer();
    }
    #endregion
}
