using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using MnkeyFog.Model.Template;
using MnkeyFog.Model.Server;
using PxtlCa.Collections;

namespace MnkeyFog.Bsky;

/// <summary>
/// Thread-safe in-memory store of game sessions keyed by short session code.
///
/// Each game is created in a public mention thread (its URI key is the public
/// anchor); players then locate it from DMs by their own DID (when they are in
/// exactly one active game) or by the explicit code ("g=<code>" argument) when
/// they are in several.
///
/// Codes are assigned from the highest current session code value: the base32
/// of (highest + 1) while that is two characters or fewer and free, otherwise
/// a recycled code from an already-completed session, otherwise the longer
/// natural (highest + 1) code.
///
/// When a session store is configured, every change is mirrored to it and
/// reloaded on construction for crash recovery. Completed-but-not-disposed
/// sessions are kept in memory (so their codes can be recycled) but are not
/// persisted.
/// </summary>
public sealed class GameStore {
    /// <summary>CompletedAt is null while the session is active; set once it has finished.</summary>
    private sealed record ActiveSession(string Code, GameSession Session, DateTimeOffset? CompletedAt);

    /// <summary>All sessions (active and completed-but-not-disposed), keyed by code. Codes are unique in this map.</summary>
    private readonly ConcurrentDictionary<string, ActiveSession> _sessions = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>DID to the set of codes of games that DID plays in.</summary>
    private readonly ConcurrentDictionary<string, ConcurrentHashSet<string>> _byDid = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Public thread URI key to code (set when the game is created in that thread).</summary>
    private readonly ConcurrentDictionary<string, string> _byUri = new(StringComparer.OrdinalIgnoreCase);

    private readonly IGameSessionStore _store;

    private readonly ILogger _logger;

    private readonly object _allocationLock = new();

    /// <summary>Default marks used for players when starting a game.</summary>
    public static readonly string[] DefaultMarks = ["X", "O", "A", "B", "C", "D", "E", "F", "G", "H", "I", "J", "K", "L", "M", "N"];

    /// <summary>A successfully created game: its code and the session.</summary>
    public sealed record CreatedGame(string Code, GameSession Session);

    #region constructors
    /// <summary>
    /// Create a store. <paramref name="store"/> is the backend for persisted games
    /// (loaded on construction, saved on every change); when not provided, a no-op
    /// store is used (no persistence).
    /// </summary>
    public GameStore(IGameSessionStore? store = null, ILogger? logger = null) {
        _store = store ?? new NoOpGameSessionStore();
        _logger = logger ?? NullLogger.Instance;
        LoadPersisted();
    }
    #endregion

    #region commands
    /// <summary>
    /// Create a new game anchored to the public thread <paramref name="uriKey"/>.
    /// Returns a <see cref="CommandError"/> if a session is already anchored to that
    /// thread or the template does not allow the requested player count.
    /// </summary>
    public OneOf<CreatedGame, CommandError> CreateGame(string uriKey, string creatorDid, int playerCount, IGameTemplate template, TurnInterval interval) {
        if (!template.LegalPlayerCounts.Contains(playerCount)) {
            return new CommandError(
                $"Game '{template.CommandName}' supports player-counts: {string.Join(", ", template.LegalPlayerCounts)}."
            );
        }

        if (_byUri.ContainsKey(uriKey)) {
            return new CommandError("A game is already running in this thread.");
        }

        var players = DefaultMarks
            .Take(playerCount)
            .Select(mark => new PlayerInfo(mark))
            .ToArray();

        var code = AllocateCode();

        GameSession session;
        try {
            session = new GameSession(code, uriKey, creatorDid, players, template, interval);
        } catch (ApplicationException ex) {
            return new CommandError(ex.Message);
        }

        if (!_sessions.TryAdd(code, new ActiveSession(code, session, null))) {
            // Lost a race for the code (cannot happen via AllocateCode, but be safe).
            return new CommandError($"A game with code {code} already exists. Try again.");
        }

        IndexDid(creatorDid, code);
        _byUri[uriKey] = code;
        PersistSession(session);
        return new CreatedGame(code, session);
    }

    /// <summary>All currently active sessions (not completed).</summary>
    public IReadOnlyList<GameSession> GetActiveSessions() {
        return _sessions.Values
            .Where(s => s.CompletedAt is null)
            .Select(s => s.Session)
            .ToList();
    }

    /// <summary>Try to retrieve a session by code (case-insensitive).</summary>
    public bool TryGetByCode(string code, [NotNullWhen(true)] out GameSession? session) {
        if (_sessions.TryGetValue(code, out var active)) {
            session = active.Session;
            return active.Session is not null;
        }
        session = null;
        return false;
    }

    /// <summary>Try to retrieve a session by the public thread URI it was created in (case-insensitive).</summary>
    public bool TryGetByUri(string uriKey, [NotNullWhen(true)] out GameSession? session) {
        if (_byUri.TryGetValue(uriKey, out var code)
            && _sessions.TryGetValue(code, out var active)) {
            session = active.Session;
            return session is not null;
        }
        session = null;
        return false;
    }

    /// <summary>Session of <paramref name="did"/> if it plays in exactly one, null otherwise (0 or >1).</summary>
    public GameSession? GetSingleSessionForDid(string did) {
        if (!_byDid.TryGetValue(did, out var codes) || codes.Count != 1) {
            return null;
        }

        var code = codes.Single();
        return _sessions.TryGetValue(code, out var active) ? active.Session : null;
    }

    /// <summary>All sessions (active or completed-but-not-disposed) that <paramref name="did"/> plays in, oldest first.</summary>
    public IReadOnlyList<GameSession> GetSessionsForDid(string did) {
        if (!_byDid.TryGetValue(did, out var codes)) {
            return [];
        }

        return _sessions.Values
            .Where(s => codes.Contains(s.Code))
            .OrderBy(s => s.Session.StartedAt)
            .Select(s => s.Session)
            .ToList();
    }

    /// <summary>Index <paramref name="did"/> as playing in the session with the given code.</summary>
    public void JoinGame(string code, string did) {
        IndexDid(did, code);
    }

    /// <summary>
    /// Mark the session with the given code as naturally completed. It stays in
    /// memory (its code is now recyclable) but is removed from disk. Use
    /// <see cref="DisposeGame"/> to remove it from memory entirely.
    /// </summary>
    public void CompleteGame(string code) {
        if (!_sessions.TryGetValue(code, out var active) || active.CompletedAt is not null) {
            return;
        }

        _sessions[code] = active with { CompletedAt = DateTimeOffset.UtcNow };
        DeletePersisted(code);
    }

    /// <summary>Dispose a session from the store entirely (e.g. after it completed and was recycled).</summary>
    public bool DisposeGame(string code) {
        if (!_sessions.TryRemove(code, out var active)) {
            return false;
        }

        foreach (var did in active.Session.PlayerDids.Keys) {
            _byDid.TryGetValue(did, out var set);
            set?.Remove(active.Code);
        }

        // Unanchor from the public thread if it still points here.
        if (_byUri.TryGetValue(active.Session.UriKey, out var stored) && stored.Equals(code, StringComparison.OrdinalIgnoreCase)) {
            _byUri.TryRemove(active.Session.UriKey, out _);
        }

        DeletePersisted(code);
        return true;
    }

    /// <summary>Persist the current state of an active session. No-op if completed or unknown.</summary>
    public void Save(string code) {
        if (!_sessions.TryGetValue(code, out var active) || active.CompletedAt is not null) {
            return;
        }

        PersistSession(active.Session);
    }
    #endregion

    #region code allocation
    /// <summary>
    /// Allocate a code for a new game: the base32 of (highest current session
    /// code value + 1) while it is two characters long and still free; otherwise
    /// the code of the oldest-started completed short-code session, provided that
    /// code has not already been re-issued to a different session; otherwise the
    /// longer (highest + 1) code.
    /// </summary>
    private string AllocateCode() {
        lock (_allocationLock) {
            var next = HighestSessionCodeValue() + 1;

            // Rule 1: natural short code, if the slot is free. The slot (base32 of
            // next) is not free when a current session — active or
            // completed-but-not-disposed — still holds that code. Defensive: never
            // re-issue a code a live session still holds.
            if (next <= SessionCodes.MaxShortCodeValue) {
                var natural = SessionCodes.ToBase32((int)next);
                if (!_sessions.ContainsKey(natural)) {
                    return natural;
                }
            }

            // Rule 2: recycle the oldest completed short-code session's code, but
            // only if that code still belongs to that completed session (after a
            // recycle the old code's session could have already been re-issued).
            var oldest = _sessions.Values
                .Where(s => s.CompletedAt is not null)
                .Where(s => s.Session.Code.Length <= 2)
                .Where(s => ReferenceEquals(_sessions[s.Code], s))
                .OrderBy(s => s.Session.StartedAt)
                .FirstOrDefault();
            if (oldest is not null) {
                _sessions.TryRemove(oldest.Code, out _); // re-issue the code
                return oldest.Code;
            }

            // Rule 3: fall back to the natural (highest + 1) code (three or more
            // characters past the short range). Unique because next is above every
            // current session code value.
            return SessionCodes.ToBase32((int)next);
        }
    }

    /// <summary>
    /// Highest code value among all current sessions (active or
    /// completed-but-not-disposed); 0 if there are none. Called from
    /// <see cref="AllocateCode"/> under the allocation lock, so it is a
    /// consistent snapshot of the codes currently in use.
    /// </summary>
    private int HighestSessionCodeValue() {
        var highest = 0;
        foreach (var code in _sessions.Keys) {
            if (SessionCodes.FromBase32(code) is { } value && value > highest) {
                highest = value;
            }
        }
        return highest;
    }
    #endregion

    #region persistence
    // Persistence is delegated to an <see cref="IGameSessionStore"/> (configured at
    // construction; a no-op store is used when none is provided). An alternative
    // backend (e.g. blob storage) can be injected.
    private void LoadPersisted() {
        foreach (var persisted in _store.LoadAll()) {
            try {
                var interval = persisted.Interval ?? TurnInterval.Default.Value;
                var turnStartedAt = persisted.TurnStartedAt ?? persisted.StartedAt;
                var session = new GameSession(
                    persisted.Code,
                    persisted.ThreadKey,
                    persisted.CreatorId,
                    persisted.StartedAt,
                    new TurnInterval(interval),
                    turnStartedAt,
                    persisted.Players.ToDictionary(p => p.Id, p => p.PlayerIndex, StringComparer.OrdinalIgnoreCase),
                    persisted.GameState,
                    persisted.AIPlayers
                );
                if (!_sessions.TryAdd(session.Code, new ActiveSession(session.Code, session, null))) {
                    continue; // code already loaded: keep the first
                }
                foreach (var playerDid in session.PlayerDids.Keys) {
                    IndexDid(playerDid, session.Code);
                }
                _byUri[persisted.ThreadKey] = session.Code;
            } catch (Exception ex) {
                // Undecodable session: skip it so the rest of the store still loads, but log so an
                // operator knows a session was dropped at startup (the store entry stays on disk
                // for manual inspection).
                _logger.LogError(ex, "Could not reconstruct persisted session {Code} at startup; skipped (the store entry stays on disk for manual inspection).", persisted.Code);
                continue;
            }
        }
    }

    private void PersistSession(GameSession session) {
        try {
            var persisted = new PersistedGameSession(
                session.Code,
                session.UriKey,
                session.CreatorDid,
                session.StartedAt,
                [.. session.PlayerDids.Select(kvp => new PersistedPlayer(kvp.Key, kvp.Value))],
                session.GameState,
                Interval: session.Interval.Value,
                TurnStartedAt: session.TurnStartedAt,
                [.. session.AIPlayers.Select(kvp => new PersistedAIPlayer(kvp.Key, kvp.Value.GetType().Name))]
            );
            _store.Save(persisted);
        } catch (IOException ex) {
            // Best-effort persistence: a failed save must not break gameplay, but the
            // operator should know persistence is degrading (risk of data loss on crash).
            _logger.LogWarning(ex, "Failed to persist session {Code}; gameplay continues but this session is not durable.", session.Code);
        }
    }

    private void DeletePersisted(string code) {
        try {
            _store.Delete(code);
        } catch (IOException ex) {
            // Best-effort persistence: a failed delete leaves the old file behind.
            _logger.LogWarning(ex, "Failed to delete persisted session {Code}; the old file remains on disk.", code);
        }
    }
    #endregion

    private void IndexDid(string did, string code) {
        _byDid
            .GetOrAdd(did, _ => new ConcurrentHashSet<string>(StringComparer.OrdinalIgnoreCase))
            .Add(code);
    }
}
