using System.Text.RegularExpressions;
using idunno.AtProto;
using idunno.Bluesky;
using Microsoft.Extensions.Logging;
using MnkeyFog.Model.MNKGame;
using MnkeyFog.Model.PlayerAIs;

namespace MnkeyFog.Bsky;

/// <summary>
/// Hosts MnkeyFog games on Bluesky with a strict public/DM split.
///</summary>
/// <remarks>
/// A game is <i>started</i> in a public thread (an @mention of the bot with
/// <c>!new</c>); this is the only place a session is created, and the public
/// post carries the short <see cref="SessionCodes"/> code and a spectator
/// board. Players then <i>join</i> in that same public thread with <c>!join</c>.
/// All actual <i>moves</i> happen in a private DM to the bot so that fogged
/// (hidden) information is never leaked to other players.
///
/// A DM thread cannot carry a code distinct from the list of participants, so
/// the bot resolves a session two ways: (a) an explicit <c>g=<code></c> (or
/// <c>game=</c> / <c>gamecode=</c>) argument selects a specific session by its
/// short code, or (b) if the sender is in exactly one active session it is
/// used implicitly. If the sender is in several, the bot DMs the list of codes
/// and asks which one. Public <c>!play</c> attempts on a secret game are
/// refused with a warning pointing the player to DMs.
///</remarks>
public class BskyGameService : BskyBotService {
    private const int MaxMentionsPerPost = 10;
    private static readonly Regex GameCodeAssignmentRegex =
        new(@"^g(?:a(m?e)?code)?\s*=\s*[A-Za-z0-9]+$", RegexOptions.IgnoreCase);

    private const string HelpText =
        "Commands:\n"
        + "  !new [game] [players]  — start a new game (public threads only)\n"
        + "  !join                  — join the game in this thread (public threads)\n"
        + "  !play <action> <args>  — play a move (DMs); actions: space (!play space 5), pass (!play pass)\n"
        + "  !board                 — show the board\n"
        + "  !list                  — list the games you are in (DMs)\n"
        + "  !help                  — show this help\n"
        + "  !resign                — resign the game (concede to the other players)\n"
        + "  !addaiplayer <1-6>     — add an AI player (difficulty 1-6: 1=Randy, 2=Clod, 3=Aster, 4=Eager, 5=Monty, 6=Carla) to the next open slot\n"
        + "Use g=<code> on any command to target a specific game (DMs): !play space 5 g=5F\n"
        + "In DMs the ! prefix is optional — just send '5' to play space 5 (your only game).";

    private const string SecretGamePlaceholder =
        "This game is played in DMs to keep moves private. Check your DMs for the board.";

    private readonly ActionParser _actionParser;
    private readonly GameRenderer _gameRenderer;

    public BskyGameService(ILogger logger, ActionParser actionParser, GameRenderer gameRenderer)
        : base(logger) {
        _actionParser = actionParser;
        _gameRenderer = gameRenderer;
    }

    /// <summary>
    /// Create a logged-in, polling <see cref="BskyGameService"/>.
    /// </summary>
    /// <param name="logger">A logger.</param>
    /// <param name="options">The bot options.</param>
    /// <param name="store">The session store for persistence.</param>
    /// <param name="actionParser">The action parser for incoming bot messages.</param>
    /// <param name="gameRenderer">The game renderer for board views.</param>
    /// <param name="cancellationToken">A token to observe while waiting for the login and polling to start, or <see cref="CancellationToken.None" /> to cancel never.</param>
    /// <returns>The started service.</returns>
    /// <exception cref="InvalidOperationException">Thrown if login fails.</exception>
    public static async Task<BskyGameService> CreateAsync(
        ILogger logger,
        BskyBotOptions options,
        IGameSessionStore store,
        ActionParser actionParser,
        GameRenderer gameRenderer,
        CancellationToken cancellationToken = default) {
        var service = new BskyGameService(logger, actionParser, gameRenderer);
        await service.StartAsync(options, store, cancellationToken);
        return service;
    }

    #region overrides
    protected internal override Task OnDirectMessageAsync(
        string conversationId,
        string senderDid,
        string message,
        CancellationToken cancellationToken
    ) {
        var channel = new MessageChannel(
            RespondAsync: text => SendDirectMessageAsync(conversationId, text, cancellationToken),
            RenderBoardForAsync: (session, ct) => RenderBoardForDmAsync(senderDid, session, ct),
            IsPublic: false
        );
        return HandleMessageAsync(senderDid, message, channel, cancellationToken, isPrefixOptional: true);
    }

    protected internal override Task OnMentionAsync(
        AtUri postUri,
        string authorDid,
        string message,
        CancellationToken cancellationToken
    ) {
        var channel = new MessageChannel(
            RespondAsync: text => PostAsync(text, cancellationToken),
            RenderBoardForAsync: (session, ct) => RenderPublicBoardAsync(session, cancellationToken),
            IsPublic: true
        );
        return HandleMessageAsync(authorDid, message, channel, cancellationToken, isPrefixOptional: false, uriKey: postUri.ToString());
    }
    #endregion

    #region rendering
    private Task<OneOf<BoardView, BoardHidden>> RenderBoardForDmAsync(string senderDid, GameSession session, CancellationToken _) {
        if (session.IsSecret && session.GetPlayerIndex(senderDid) is null) {
            return Task.FromResult<OneOf<BoardView, BoardHidden>>(new BoardHidden());
        }
        var view = session.GetPlayerIndex(senderDid) is int idx
            ? session.GetViewFor(senderDid)
            : session.GetSpectatorView();
        return Task.FromResult<OneOf<BoardView, BoardHidden>>(new BoardView(_gameRenderer.Render(view)));
    }

    internal Task<OneOf<BoardView, BoardHidden>> RenderPublicBoardAsync(GameSession session, CancellationToken _) {
        if (session.IsSecret) {
            return Task.FromResult<OneOf<BoardView, BoardHidden>>(new BoardHidden());
        }
        var board = _gameRenderer.Render(session.GetSpectatorView());
        var dids = session.PlayerDids.Keys.Take(MaxMentionsPerPost).ToList();
        var mentions = string.Join(" ", dids.Select(did => $"@{did}"));
        return Task.FromResult<OneOf<BoardView, BoardHidden>>(new BoardView(mentions.Length == 0 ? board : $"{board}\n{mentions}"));
    }
    #endregion

    #region dispatch
    /// <summary>
    /// Test-only entry point: parses <paramref name="message"/> as a bot command
    /// (DM semantics: '!' prefix optional) and dispatches it, capturing
    /// responses into <see cref="TestedResponses"/>.
    /// </summary>
    protected internal Task TestHandleMessageAsync(
        string senderDid,
        string message,
        CancellationToken cancellationToken
    ) => HandleMessageAsync(senderDid, message, new MessageChannel(
        RespondAsync: text => { TestedResponses.Add(text); return Task.CompletedTask; },
        RenderBoardForAsync: (_, _) => Task.FromResult<OneOf<BoardView, BoardHidden>>(new BoardHidden()),
        IsPublic: false
    ), cancellationToken, isPrefixOptional: true);

    /// <summary>
    /// Test-only entry point: simulates a public-thread mention, capturing
    /// responses into <see cref="TestedResponses"/>.
    /// </summary>
    protected internal Task TestHandleMentionAsync(
        string postUri,
        string authorDid,
        string message,
        CancellationToken cancellationToken
    ) => HandleMessageAsync(authorDid, message, new MessageChannel(
        RespondAsync: text => { TestedResponses.Add(text); return Task.CompletedTask; },
        RenderBoardForAsync: (_, _) => Task.FromResult<OneOf<BoardView, BoardHidden>>(new BoardHidden()),
        IsPublic: true
    ), cancellationToken, isPrefixOptional: false, uriKey: postUri);

    /// <summary>Responses captured by the test-only channels.</summary>
    internal List<string> TestedResponses { get; } = new();

    private Task HandleMessageAsync(
        string senderDid,
        string message,
        MessageChannel channel,
        CancellationToken cancellationToken,
        bool isPrefixOptional,
        string? uriKey = null
    ) => _actionParser.ParseCommand(message, isPrefixOptional).Match(
        command => HandleCommandAsync(senderDid, command, channel, cancellationToken, uriKey),
        _ => isPrefixOptional
            ? PlayPlainMovesAsync(senderDid, message, channel, cancellationToken)
            : Task.CompletedTask
    );

    private async Task HandleCommandAsync(
        string senderDid,
        CommandToken command,
        MessageChannel channel,
        CancellationToken cancellationToken,
        string? uriKey
    ) {
        var (explicitSessionCode, remaining) = ExtractGameCode(command.Arg);

        switch (command.Command) {
            case "new":
                await HandleNewAsync(senderDid, remaining, channel, cancellationToken, uriKey);
                break;
            case "join":
                await HandleJoinAsync(senderDid, explicitSessionCode, channel, cancellationToken, uriKey);
                break;
            case "play":
                await HandlePlayAsync(senderDid, remaining, explicitSessionCode, channel, cancellationToken, uriKey);
                break;
            case "board":
                await HandleBoardAsync(senderDid, explicitSessionCode, channel, cancellationToken, uriKey);
                break;
            case "list":
                await HandleListAsync(senderDid, channel, cancellationToken);
                break;
            case "help":
                await channel.RespondAsync(HelpText);
                break;
            case "resign":
                await HandleResignAsync(senderDid, explicitSessionCode, channel, cancellationToken, uriKey);
                break;
            case "addaiplayer":
                await HandleAddAIPlayerAsync(senderDid, explicitSessionCode, remaining, channel, cancellationToken, uriKey);
                break;
            default:
                await channel.RespondAsync($"Unknown command '!{command.Command}'. See !help.");
                break;
        }
    }
    #endregion

    #region commands
    private async Task HandleNewAsync(
        string senderDid,
        IReadOnlyList<string> commandArgs,
        MessageChannel channel,
        CancellationToken cancellationToken,
        string? uriKey
    ) {
        if (uriKey is null) {
            await channel.RespondAsync(
                "!new works only in *public* threads (reply to the post where you mentioned me). " +
                "You cannot start a game in a DM.");
            return;
        }

        var templateName = commandArgs.Count > 0 ? commandArgs[0].ToLowerInvariant() : "tictactoe";
        var gameTemplate = GameTemplates.GetBuiltInGameTemplates()
            .FirstOrDefault(t => string.Equals(t.CommandName, templateName, StringComparison.OrdinalIgnoreCase));

        if (gameTemplate is null) {
            var known = string.Join(", ", GameTemplates.GetBuiltInGameTemplates().Select(t => t.CommandName));
            await channel.RespondAsync($"Unknown game '{templateName}'. Known: {known}");
            return;
        }

        var legalPlayerCounts = gameTemplate.LegalPlayerCounts;
        int playerCount;
        if (commandArgs.Count > 1) {
            if (!int.TryParse(commandArgs[1], out playerCount)) {
                await channel.RespondAsync($"'{commandArgs[1]}' is not a valid player count. Usage: !new [game] [players] [interval]");
                return;
            }
        } else {
            playerCount = legalPlayerCounts.Min();
        }

        TurnInterval interval = TurnInterval.Default;
        if (commandArgs.Count > 2) {
            if (!TurnInterval.TryParse(commandArgs[2], out interval)) {
                await channel.RespondAsync($"'{commandArgs[2]}' is not a valid turn interval. Usage: !new [game] [players] [interval]");
                return;
            }
        }

        var result = GameStore.CreateGame(uriKey, senderDid, playerCount, gameTemplate, interval);
        await result.Match(
            async created => {
                // The creator's CommandName is their handle (typeable identity),
                // resolved from their DID. Set before the response so the board
                // shows it.
                var handle = await GetHandleAsync(senderDid, cancellationToken);
                if (handle is not null) {
                    created.Session.GameState.PlayersState.PlayerInfos[0].CommandName = handle;
                    GameStore.Save(created.Code);
                }
                await channel.RespondAsync(
                    $"Started {gameTemplate.CommandName} ({playerCount}p) — code: [{created.Code}]\n"
                    + ((await channel.RenderBoardForAsync(created.Session, cancellationToken)).Match(
                        b => b.Text, _ => SecretGamePlaceholder))
                    + "\nJoin in this thread with !join, then play in DMs: !play <space> (use g=[code] if you have several games)."
                );
            },
            error => channel.RespondAsync(error.Message)
        );
    }

    private async Task HandleJoinAsync(
        string senderDid,
        string? explicitSessionCode,
        MessageChannel channel,
        CancellationToken cancellationToken,
        string? uriKey
    ) {
        var session = await ResolveSessionAsync(senderDid, explicitSessionCode, channel, cancellationToken, uriKey);
        if (session is null) {
            return;
        }

        var result = session.Join(senderDid);
        await result.Match(
            async player => {
                GameStore.JoinGame(session.Code, senderDid);
                // The joiner's CommandName is their handle (typeable identity),
                // resolved from their DID. Set before saving so it persists.
                var handle = await GetHandleAsync(senderDid, cancellationToken);
                if (handle is not null) {
                    player.Value.CommandName = handle;
                }
                GameStore.Save(session.Code);
                // The joiner just joined, so they are in the game; a null index
                // here would be a bug.
                if (session.GetPlayerIndex(senderDid) is not int joinedPlayerIndex) {
                    throw new InvalidOperationException($"Joiner {senderDid} not found in game after join.");
                }
                var displayName = _actionParser.Namer.GetPlayerDisplayName(joinedPlayerIndex, session.GameState.PlayersState);
                await channel.RespondAsync(
                    $"You joined [{session.Code}] as '{displayName}'\n"
                    + await channel.RenderBoardForAsync(session, cancellationToken)
                    + "\nPlay in DMs: !play <space> (bare space tokens also work if this is your only game).");
            },
            error => channel.RespondAsync(error.Message)
        );
    }

    private async Task HandlePlayAsync(
        string senderDid,
        IReadOnlyList<string> commandArgs,
        string? explicitSessionCode,
        MessageChannel channel,
        CancellationToken cancellationToken,
        string? uriKey
    ) {
        var session = await ResolveSessionAsync(senderDid, explicitSessionCode, channel, cancellationToken, uriKey);
        if (session is null) {
            return;
        }

        if (channel.IsPublic) {
            await channel.RespondAsync(
                $"WARNING: game [{session.Code}] is played in DMs to keep moves private. "
                + "Do not play in this public thread — post to the bot in a DM instead (include g=[code] if you have several games).");
            return;
        }

        var playerIndex = session.GetPlayerIndex(senderDid);
        if (playerIndex is null) {
            await channel.RespondAsync($"You are not in game [{session.Code}]. Join it in the thread where it was started with !join.");
            return;
        }

        await ExecuteMovesAsync(senderDid, commandArgs, session, playerIndex.Value, channel, cancellationToken);
    }

    private async Task HandleBoardAsync(
        string senderDid,
        string? explicitSessionCode,
        MessageChannel channel,
        CancellationToken cancellationToken,
        string? uriKey
    ) {
        var session = await ResolveSessionAsync(senderDid, explicitSessionCode, channel, cancellationToken, uriKey);
        if (session is null) {
            await channel.RespondAsync(
                "No game to show. In DMs: !board g=<code> (or just !board if you have one game). "
                + "In public threads use !board in the thread where the game was started.");
            return;
        }
        var boardResult = await channel.RenderBoardForAsync(session, cancellationToken);
        if (boardResult.TryPickT0(out var board, out _)) {
            await channel.RespondAsync(board.Text);
        } else {
            await channel.RespondAsync(SecretGamePlaceholder);
        }
    }

    private async Task HandleListAsync(
        string senderDid,
        MessageChannel channel,
        CancellationToken cancellationToken
    ) {
        if (channel.IsPublic) {
            await channel.RespondAsync("!list is a DM-only command. Send me a direct message with !list.");
            return;
        }

        var sessions = GameStore.GetSessionsForDid(senderDid);
        if (sessions.Count == 0) {
            await channel.RespondAsync(
                "You are not in any games. See me in a public thread to start one: !new [game] [players]");
            return;
        }

        var lines = sessions.Select(s => FormatGameLine(s, senderDid, _actionParser.Namer));
        await channel.RespondAsync(string.Join("\n", lines));
    }

    private async Task HandleResignAsync(
        string senderDid,
        string? explicitSessionCode,
        MessageChannel channel,
        CancellationToken cancellationToken,
        string? uriKey
    ) {
        var session = await ResolveSessionAsync(senderDid, explicitSessionCode, channel, cancellationToken, uriKey);
        if (session is null) {
            await channel.RespondAsync("No game to resign. Use !resign in the thread where the game was started, or in a DM with g=<code>.");
            return;
        }

        var playerIndex = session.GetPlayerIndex(senderDid);
        if (playerIndex is null) {
            await channel.RespondAsync($"You are not in game [{session.Code}]. Join it in the thread where it was started with !join.");
            return;
        }

        if (session.GameState.IsGameOver) {
            await channel.RespondAsync($"Game [{session.Code}] is already over.");
            return;
        }

        var result = session.Resign(playerIndex.Value);
        var resultText = result.GetResultText(session.GameState.PlayersState);

        if (session.GameState.PlayersState.IsRoundOver) {
            session.EndRound();
        }

        if (session.GameState.IsGameOver) {
            GameStore.CompleteGame(session.Code);
        } else {
            GameStore.Save(session.Code);
        }

        await channel.RespondAsync(
            $"Game [{session.Code}]\n"
            + resultText
            + "\n"
            + (await channel.RenderBoardForAsync(session, cancellationToken)).Match(
                b => b.Text, _ => SecretGamePlaceholder));
    }

    private async Task HandleAddAIPlayerAsync(
        string senderDid,
        string? explicitSessionCode,
        IReadOnlyList<string> remaining,
        MessageChannel channel,
        CancellationToken cancellationToken,
        string? uriKey
    ) {
        var session = await ResolveSessionAsync(senderDid, explicitSessionCode, channel, cancellationToken, uriKey);
        if (session is null) {
            await channel.RespondAsync("No game to add an AI to. Use !addaiplayer in the thread where the game was started, or in a DM with g=<code>.");
            return;
        }

        // The difficulty number (1–6) is the first remaining argument. It selects
        // which AI level to add (1=Randy/Random ... 6=Carla).
        if (remaining.Count == 0 || !int.TryParse(remaining[0], out var difficulty)
            || difficulty is < PlayerAIFactory.MinDifficulty or > PlayerAIFactory.MaxDifficulty) {
            await channel.RespondAsync(
                $"Game [{session.Code}]\n" +
                $"!addaiplayer takes a difficulty number {PlayerAIFactory.MinDifficulty}-{PlayerAIFactory.MaxDifficulty} " +
                "(1=Randy, 2=Clod, 3=Aster, 4=Eager, 5=Monty, 6=Carla).");
            return;
        }

        // Add the requested AI level to the next unclaimed slot.
        var result = session.AddAIPlayer(PlayerAIFactory.CreateByDifficulty(difficulty));
        if (result.IsT1) {
            await channel.RespondAsync($"Game [{session.Code}]\n{result.AsT1.Message}");
            return;
        }

        // Play the AI's turn (if it's their turn).
        if (session.PlayAITurns()) {
            session.GameState.ExecutePendingActions();
            if (session.GameState.PlayersState.IsRoundOver) {
                session.GameState.EndRound(out _);
            }
        }

        if (session.GameState.IsGameOver) {
            GameStore.CompleteGame(session.Code);
        } else {
            GameStore.Save(session.Code);
        }

        await channel.RespondAsync(
            $"Game [{session.Code}]\n"
            + $"Added AI player '{result.AsT0.Value.CommandName}'.\n"
            + (await channel.RenderBoardForAsync(session, cancellationToken)).Match(
                b => b.Text, _ => SecretGamePlaceholder));
    }

    private async Task PlayPlainMovesAsync(
        string senderDid,
        string message,
        MessageChannel channel,
        CancellationToken cancellationToken
    ) {
        var session = GameStore.GetSingleSessionForDid(senderDid);
        if (session is null) {
            return;
        }

        var playerIndex = session.GetPlayerIndex(senderDid);
        if (playerIndex is null) {
            return;
        }

        var playerView = session.GetViewFor(senderDid);
        var playResult = _actionParser.ParsePlay(playerView, _actionParser.Tokenize(message));
        await playResult.Match(
            async moves => {
                if (moves.Count == 0) {
                    return;
                }
                await ExecuteMovesAsync(senderDid, _actionParser.Tokenize(message), session, playerIndex.Value, channel, cancellationToken);
            },
            error => channel.RespondAsync($"Game [{session.Code}]\n{error.Message}")
        );
    }

    private async Task ExecuteMovesAsync(
        string senderDid,
        IReadOnlyList<string> tokens,
        GameSession session,
        int playerIndex,
        MessageChannel channel,
        CancellationToken cancellationToken
    ) {
        var playerView = session.GetViewFor(senderDid);
        var playResult = _actionParser.ParsePlay(playerView, tokens);
        // OneOf: T0 = IReadOnlyList<GameAction> (moves), T1 = CommandError (error).
        if (playResult.IsT1) {
            await channel.RespondAsync($"Game [{session.Code}]\n{playResult.AsT1.Message}");
            return;
        }
        var moves = playResult.AsT0;
        if (moves.Count == 0) {
            await channel.RespondAsync(
                $"No valid spaces mentioned for game [{session.Code}]. Usage: !play <action> <args> — e.g. !play space 5 or !play space 1A 2B; or !play pass.");
            return;
        }

        var resultTexts = new List<string>();
        var anyViewChanged = false;
        foreach (var move in moves) {
            var result = session.Attempt(playerIndex, move);
            resultTexts.Add(result.GetResultText(session.GameState.PlayersState));
            session.GameState.ExecutePendingActions();
            if (result.IsViewChanged) {
                anyViewChanged = true;
            }
        }

        if (session.GameState.PlayersState.IsRoundOver) {
            session.EndRound();
        }

        // Play AI turns (the AI players take their turns automatically).
        if (session.PlayAITurns()) {
            session.GameState.ExecutePendingActions();
            if (session.GameState.PlayersState.IsRoundOver) {
                session.GameState.EndRound(out _);
            }
            anyViewChanged = true; // the AI's moves changed the view
        }

        // Public/DM channel response — for secret games this posts the
        // SecretGamePlaceholder instead of a render.
        await channel.RespondAsync(
            $"Game [{session.Code}]\n"
            + string.Join("\n", resultTexts)
            + "\n"
            + (await channel.RenderBoardForAsync(session, cancellationToken)).Match(
                b => b.Text, _ => SecretGamePlaceholder));

        // Secret game: DM each player their own fogged view whenever the
        // board state has changed, so every player sees the updated fog.
        if (anyViewChanged && session.IsSecret) {
            foreach (var (playerDid, _) in session.PlayerDids) {
                var view = session.GetViewFor(playerDid);
                var boardText = _gameRenderer.Render(view, maxChars: 500);
                await SendDmToPlayerAsync(
                    playerDid, $"Game [{session.Code}] board update:\n{boardText}", cancellationToken);
            }
        }

        if (session.GameState.IsGameOver) {
            GameStore.CompleteGame(session.Code);
        } else {
            GameStore.Save(session.Code);
        }
    }
    #endregion

    #region turn timeouts
    /// <inheritdoc/>
    protected override async Task PollTimeoutsAsync(TimeSpan interval, CancellationToken cancellationToken) {
        while (!cancellationToken.IsCancellationRequested) {
            try {
                await CheckAndApplyTurnTimeoutsAsync(cancellationToken: cancellationToken);
            } catch (OperationCanceledException) {
                throw;
            } catch (Exception ex) {
                Logger.LogWarning(ex, "Turn timeout check failed; will retry.");
            }

            await WaitForIntervalAsync(interval, cancellationToken);
        }
    }

    /// <summary>
    /// Applies the template's timeout action to every active game whose current
    /// turn has exceeded its interval, then DMs the timed-out player(s) and
    /// persists. <paramref name="now"/> defaults to <see cref="DateTimeOffset.UtcNow"/>
    /// so tests can supply a fixed value.
    /// </summary>
    protected internal async Task CheckAndApplyTurnTimeoutsAsync(DateTimeOffset? now = null, CancellationToken cancellationToken = default) {
        now ??= DateTimeOffset.UtcNow;
        foreach (var session in GameStore.GetActiveSessions()) {
            if (session.GameState.IsGameOver) {
                continue;
            }
            if (now - session.TurnStartedAt < session.Interval.Value) {
                continue;
            }

            await ApplyTurnTimeoutAsync(session, cancellationToken);
        }
    }

    private async Task ApplyTurnTimeoutAsync(GameSession session, CancellationToken cancellationToken) {
        var available = session.GameState.PlayersState.PlayersAvailableForTurn.ToList();
        if (available.Count == 0) {
            return;
        }

        var timeoutActionName = session.GameState.GameTemplate.TimeoutActionCommandName;
        foreach (var player in available) {
            if (timeoutActionName is null) {
                session.Resign(player.Index);
                continue;
            }

            var action = CreateTimeoutAction(session, player.Index, timeoutActionName);
            if (action is not null) {
                session.Attempt(player.Index, action);
            }
        }

        if (!session.GameState.IsGameOver) {
            session.MarkTurnStarted();
        }

        foreach (var player in available) {
            var did = GetDidByIndex(session, player.Index);
            if (did is null) {
                continue;
            }

            var text = timeoutActionName is null
                ? $"Your turn timed out in game {session.Code}. Resigning you from the game."
                : $"Your turn timed out in game {session.Code}. Doing timeout action: {timeoutActionName}.";
            await SendDmToPlayerAsync(did, text, cancellationToken);
        }

        GameStore.Save(session.Code);
    }

    /// <summary>
    /// Creates the timeout action by finding the available simple action
    /// factory whose <see cref="ModelName.CommandName"/> matches the template's
    /// <c>TimeoutActionCommandName</c>. Returns null if no matching factory is
    /// available.
    /// </summary>
    private static GameAction? CreateTimeoutAction(GameSession session, int playerIndex, string timeoutActionName)
        => session.GameState.GameTemplate
            .GetAvailableActions(session.GameState, playerIndex)
            .OfType<GameActionFactoryForSimple>()
            .SingleOrDefault(f => f.Name.CommandName == timeoutActionName)
            ?.Create();

    private static string? GetDidByIndex(GameSession session, int playerIndex) {
        foreach (var (did, index) in session.PlayerDids) {
            if (index == playerIndex) {
                return did;
            }
        }

        return null;
    }
    #endregion

    #region helpers
    /// <summary>
    /// Resolve the session for <paramref name="senderDid"/> — an explicit <c>g=<code></c>
    /// argument first, then the public-thread key (mentions), then the DID index
    /// (exactly one active game). When the DID index has several games the sender
    /// is told which game to re-target with <c>g=<code></c>. Returns null when
    /// the sender has no resolvable session.
    /// </summary>
    private async Task<GameSession?> ResolveSessionAsync(
        string senderDid,
        string? explicitSessionCode,
        MessageChannel channel,
        CancellationToken cancellationToken,
        string? uriKey
    ) {
        if (explicitSessionCode is not null) {
            if (GameStore.TryGetByCode(explicitSessionCode, out var fromCode)) {
                return fromCode;
            }
            await channel.RespondAsync($"No game with code {explicitSessionCode}. Check the code in the post where it was started.");
            return null;
        }

        if (uriKey is not null && GameStore.TryGetByUri(uriKey, out var fromUri)) {
            return fromUri;
        }

        var single = GameStore.GetSingleSessionForDid(senderDid);
        if (single is not null) {
            return single;
        }

        var all = GameStore.GetSessionsForDid(senderDid);
        if (all.Count > 1) {
            var listing = string.Join("\n", all.Select(s => $"  [{s.Code}] — {s.GameState.GameTemplate.CommandName}"));
            await channel.RespondAsync(
                $"You are in {all.Count} games. Which one?\n{listing}\n" +
                $"Re-send with the code, e.g. !play 5 g=5F.");
        }
        return null;
    }

    private static (string? Code, IReadOnlyList<string> RemainingArgs) ExtractGameCode(IReadOnlyList<string> tokens) {
        for (var i = 0; i < tokens.Count; i++) {
            if (GameCodeAssignmentRegex.IsMatch(tokens[i])) {
                var code = tokens[i].Split('=', 2)[1].ToUpperInvariant();
                return (code, tokens.Where((_, index) => index != i).ToList());
            }
        }
        return (null, tokens);
    }

    internal static string FormatGameLine(GameSession session, string did, ModelNamer namer, DateTimeOffset? now = null) {
        var players = session.GameState.PlayersState;
        var playerIndex = session.GetPlayerIndex(did);
        var playerDisplay = playerIndex is not null
            ? $" player {namer.GetPlayerDisplayName(playerIndex.Value, players)}"
            : "";
        var stateText = session.GameState.IsGameOver
            ? "ended"
            : playerIndex is not null && players.CanTakeTurn(playerIndex)
                ? $"your turn (round {players.RoundIndex + 1}, move {playerIndex.Value + 1})"
                : "in progress";
        var nowResolved = now ?? DateTimeOffset.UtcNow;
        var elapsed = FormatElapsed(nowResolved - session.StartedAt);
        var turnInfo = session.GameState.IsGameOver
            ? ""
            : $", turn {TurnInterval.Format(nowResolved - session.TurnStartedAt)} / {session.Interval}";
        return $"[{session.Code}] {session.GameState.GameTemplate.CommandName} — {stateText}{playerDisplay}{turnInfo}, started {elapsed}";
    }

    private static string FormatElapsed(TimeSpan span) {
        if (span.TotalDays >= 30) {
            return $"{(int)(span.TotalDays / 30)}mo ago";
        }
        if (span.TotalDays >= 1) {
            return $"{(int)span.TotalDays}d ago";
        }
        if (span.TotalHours >= 1) {
            return $"{(int)span.TotalHours}h {span.Minutes}m ago";
        }
        if (span.TotalMinutes >= 1) {
            return $"{span.Minutes}m ago";
        }
        return "just now";
    }

    /// <summary>
    /// Resolve a player's Bluesky handle (their typeable identity, used as their
    /// CommandName) from their DID. Returns null if the lookup fails.
    /// The returned handle is the bare handle (e.g. <c>p2.bsky.social</c>) and
    /// does NOT include a leading <c>@</c>.
    /// </summary>
    private async Task<string?> GetHandleAsync(string did, CancellationToken cancellationToken) {
        try {
            var result = await Agent.GetProfiles([did], cancellationToken: cancellationToken);
            if (result.Succeeded && result.Result is { Count: > 0 } profiles) {
                return profiles.First().Handle.ToString();
            }
        } catch (Exception ex) {
            Logger.LogWarning(ex, "Failed to resolve handle for {did}.", did);
        }
        return null;
    }
    #endregion
}
