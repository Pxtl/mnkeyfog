using MnkeyFog.Model.Template;
using MnkeyFog.Model.MNKGame;

namespace MnkeyFog.Model;

public static partial class GameTemplates {
    /// <summary>
    /// Classic round-robin 2-player Drop4 on a 7×6 board.
    /// </summary>
    public static GameTemplate BasicDrop4 { get; } = new DropMNKTemplate(
        "basic-drop4",
        "Classic Drop4 (Connect 4): 2 players, 7×6 board, first to 4 in a row wins.",
        [2],
        [
            new BoardBuilder(7, 6, new MNKBoardRuleset(ScoringLength: 4, IsBoardDoneWhenScored: true))
        ],
        isKriegspiel: false,
        isSynchronousMode: false
    );

    /// <summary>
    /// Synchronous Drop4 for up to 4 players on a 7×6 board.
    /// </summary>
    public static GameTemplate SynchroDrop4 { get; } = new DropMNKTemplate(
        "synchro-drop4",
        "Synchronous Drop4: up to 4 players, 7×6 board, first to 4 in a row wins.",
        [2, 3, 4],
        [
            new BoardBuilder(7, 6, new MNKBoardRuleset(ScoringLength: 4, IsBoardDoneWhenScored: true))
        ],
        isKriegspiel: false,
        isSynchronousMode: true
    );

    /// <summary>
    /// Synchronous Drop4 for up to 8 players on an 11×10 board.
    /// </summary>
    public static GameTemplate SynchroDrop4Large { get; } = new DropMNKTemplate(
        "synchro-drop4-large",
        "Synchronous Drop4 (large): up to 8 players, 11×10 board, first to 4 in a row wins.",
        [2, 3, 4, 5, 6, 7, 8],
        [
            new BoardBuilder(11, 10, new MNKBoardRuleset(ScoringLength: 4, IsBoardDoneWhenScored: true))
        ],
        isKriegspiel: false,
        isSynchronousMode: true
    );

    /// <summary>
    /// Kriegspiel + synchronous Drop4 for up to 4 players on a 7×6 board.
    /// </summary>
    public static GameTemplate FogDrop4 { get; } = new DropMNKTemplate(
        "fog-drop4",
        "Fog Drop4: up to 4 players, 7×6 board, kriegspiel, first to 4 in a row wins.",
        [2, 3, 4],
        [
            new BoardBuilder(7, 6, new MNKBoardRuleset(ScoringLength: 4, IsBoardDoneWhenScored: true))
        ],
        isKriegspiel: true,
        isSynchronousMode: true
    );

    /// <summary>
    /// Kriegspiel + synchronous Drop4 for up to 8 players on an 11×10 board.
    /// </summary>
    public static GameTemplate FogDrop4Large { get; } = new DropMNKTemplate(
        "fog-drop4-large",
        "Fog Drop4 (large): up to 8 players, 11×10 board, kriegspiel, first to 4 in a row wins.",
        [2, 3, 4, 5, 6, 7, 8],
        [
            new BoardBuilder(11, 10, new MNKBoardRuleset(ScoringLength: 4, IsBoardDoneWhenScored: true))
        ],
        isKriegspiel: true,
        isSynchronousMode: true
    );
}
