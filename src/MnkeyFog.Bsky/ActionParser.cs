using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;
using MnkeyFog.Model.Template;

namespace MnkeyFog.Bsky;

/// <summary>
/// Parses bot-directed text messages into commands and game actions.
///
/// Commands are the first whitespace token of a message, prefixed with '!' in
/// public chats (where the prefix is required). In DMs the prefix is optional.
/// Remaining tokens are the command's arguments; tokens naming a valid space
/// (e.g. "5", "1A", "2B") are moves.
///
/// A "g=<code>" (or "game=" / "gamecode=") argument on any command names the
/// session code it applies to — used when a player is in more than one game.
/// </summary>
public partial class ActionParser {
    /// <summary>Command names the bot recognizes (without the '!' prefix).</summary>
    public static readonly IReadOnlyList<string> KnownCommands = ["new", "join", "play", "board", "list", "help", "resign"];

    /// <summary>
    /// Action names a player can name in a <c>!play</c> argument. A token that
    /// names one of these but is not available on the current game is an
    /// invalid action (not a space name).
    /// </summary>
    public static readonly IReadOnlyList<string> KnownActionCommandNames = ["space", "pass", "drop"];

    private readonly ModelNamer _namer;

    /// <summary>The ModelNamer used by this parser (for display formatting).</summary>
    public ModelNamer Namer => _namer;

    public ActionParser(ModelNamer namer) {
        _namer = namer;
    }

    [GeneratedRegex(@"^space\s*[=:]\s*", RegexOptions.IgnoreCase)]
    private static partial Regex SpaceAssignmentPrefixRegex();

    [GeneratedRegex(@"^g(?:a(m?e)?code)?\s*=\s*[A-Za-z0-9]+$", RegexOptions.IgnoreCase)]
    private static partial Regex GameCodeAssignmentPrefixRegex();

    /// <summary>
    /// Parse a command token. Returns a <see cref="CommandToken"/> with the
    /// lowercased command name (without the '!') and the whitespace-split
    /// argument tokens, or <see cref="None"/> if the message is not a command.
    /// In public chats the message must start with '!'. When
    /// <paramref name="isPrefixOptional"/> is true (DMs), the '!' prefix is
    /// optional: a message whose first token names a known command counts as a
    /// command even without the prefix.
    /// </summary>
    public OneOf<CommandToken, None> ParseCommand(string message, bool isPrefixOptional = false) {
        var trimmed = message.Trim();

        // In a public post the bot is @-mentioned before the command
        // ("@bot !new 3x3 2"); skip any leading @mention tokens so the
        // command that follows them is still recognized.
        while (trimmed.Length > 0 && trimmed[0] == '@') {
            var mentionEnd = trimmed.IndexOf(' ');
            if (mentionEnd < 0) {
                return new None(); // mentions only, no command
            }
            trimmed = trimmed[(mentionEnd + 1)..].TrimStart();
        }

        var hasPrefix = trimmed.StartsWith('!');
        if (hasPrefix) {
            trimmed = trimmed[1..];
        } else if (!isPrefixOptional) {
            return new None();
        }

        var spaceIndex = trimmed.IndexOf(' ');
        var command = (spaceIndex < 0 ? trimmed : trimmed[..spaceIndex]).ToLowerInvariant();
        if (!hasPrefix && !KnownCommands.Contains(command)) {
            return new None();
        }

        var arg = spaceIndex < 0
            ? (IReadOnlyList<string>)[]
            : [.. trimmed[(spaceIndex + 1)..].Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)];
        return new CommandToken(command, arg);
    }

    /// <summary>Whitespace-tokenize a message into argument/move tokens.</summary>
    public IReadOnlyList<string> Tokenize(string text)
        => [.. text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)];

    /// <summary>
    /// Extract the game selector from a command's arguments, if present. A
    /// "g=<code>" (or "game=" / "gamecode=") argument names the game code for
    /// this command; it is case-insensitive and is removed from the argument
    /// list. Returns (null, tokens) if no game-code argument appears.
    /// </summary>
    public (string? Code, IReadOnlyList<string> RemainingArgs) ExtractGameCode(IReadOnlyList<string> tokens) {
        var codeRegex = GameCodeAssignmentPrefixRegex();
        for (var i = 0; i < tokens.Count; i++) {
            if (codeRegex.IsMatch(tokens[i])) {
                var code = tokens[i].Split('=', 2)[1].ToUpperInvariant();
                var remaining = tokens.Where((_, index) => index != i).ToList();
                return (code, remaining);
            }
        }
        return (null, tokens);
    }

    /// <summary>
    /// Parse move tokens (as accepted by the <c>!play</c> command, e.g. "5",
    /// "1A 2B", "space=NN") into game actions. The player's view is used to
    /// resolve space names (board prefixes etc.); fog is not a factor — fogged
    /// spaces remain playable, per Kriegspiel rules.
    /// </summary>
    public OneOf<IReadOnlyList<GameAction>, CommandError> ParsePlay(GameView playerView, IReadOnlyList<string> tokens) {
        var moves = new List<GameAction>();
        if (tokens.Count == 0) {
            return moves;
        }

        // The first token may name an action ('space' / 'pass'); if so it selects
        // the factory and the rest of the tokens are its arguments. Otherwise
        // the default (first space) action takes all the tokens — this keeps
        // bare space-token moves working in DMs.
        var firstToken = tokens[0].ToLowerInvariant();
        var namedFactory = playerView.AvailableActions
            .FirstOrDefault(f => f.Name.CommandName.Equals(firstToken, StringComparison.OrdinalIgnoreCase));
        if (namedFactory is null && KnownActionCommandNames.Contains(firstToken)) {
            var available = string.Join(", ", playerView.AvailableActions.Select(f => f.Name.CommandName));
            return new CommandError($"Invalid action '{firstToken}'. Valid actions: {available}.");
        }
        var argTokens = namedFactory is not null ? tokens.Skip(1) : tokens;
        var factory = namedFactory ?? playerView.AvailableActions
            .FirstOrDefault(f => f is GameActionFactoryForSpace or GameActionFactoryForColumn);

        if (factory is GameActionFactoryForSpace spaceFactory) {
            foreach (var rawToken in argTokens) {
                var token = SpaceAssignmentPrefixRegex().Replace(rawToken, "");
                if (TryCreateMove(spaceFactory, playerView, token, out var move)) {
                    moves.Add(move);
                }
            }
        } else if (factory is GameActionFactoryForSimple simpleFactory) {
            moves.Add(simpleFactory.Create());
        } else if (factory is GameActionFactoryForColumn columnFactory) {
            foreach (var rawToken in argTokens) {
                if (TryCreateDropMove(columnFactory, playerView, rawToken, out var move)) {
                    moves.Add(move);
                }
            }
        } else {
            throw new NotSupportedException($"Unsupported action factory type: {factory?.GetType().Name ?? "none"}.");
        }

        return moves;
    }

    /// <summary>
    /// Resolve a space name to a move action. Returns false if the token is not
    /// a valid space name. Whether the move is allowed is decided by the model
    /// at attempt time (e.g. Known-occupied spaces return PositionAlreadyPlayed).
    /// The model's lookup throws on invalid board-name prefixes (multi-board
    /// games), so this is guarded.
    /// </summary>
    private bool TryCreateMove(
        GameActionFactoryForSpace factory,
        GameView playerView,
        string token,
        [NotNullWhen(true)] out GameAction? move
    ) {
        move = null;
        try {
            if (!playerView.TryGetCoordinatesFromSpaceName(token, _namer, out sbyte boardIndex, out sbyte col, out sbyte row)) {
                return false;
            }
            move = factory.Create(boardIndex, col, row);
            return true;
        } catch (ArgumentException) {
            return false;
        }
    }

    /// <summary>
    /// Resolve a column name to a drop move on the (single) board. Returns
    /// false if the token is not a valid column name. The column name is the
    /// namer's display name for that column (e.g. "A", "B", ... by default).
    /// </summary>
    private bool TryCreateDropMove(
        GameActionFactoryForColumn factory,
        GameView playerView,
        string token,
        [NotNullWhen(true)] out GameAction? move
    ) {
        move = null;
        var board = playerView.Boards.Single();
        for (sbyte col = 0; col < board.ColumnCount; col += 1) {
            if (_namer.GetColumnModelName(col, board.ColumnCount).CommandName.Equals(token, StringComparison.OrdinalIgnoreCase)) {
                move = factory.Create(board.BoardIndex, col);
                return true;
            }
        }
        return false;
    }
}

/// <summary>
/// A parsed bot command: the lowercased command name (without the '!') and the
/// whitespace-split argument tokens following it.
/// </summary>
public sealed record CommandToken(string Command, IReadOnlyList<string> Arg);

