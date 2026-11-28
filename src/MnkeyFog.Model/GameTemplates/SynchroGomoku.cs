using MnkeyFog.Model.Template;
using MnkeyFog.Model.MNKGame;

namespace MnkeyFog.Model;

public static partial class GameTemplates {
    public static GameTemplate SynchroGomoku { get; } = new CasualMNKTemplate(
        "synchro-gomoku",
        "Freestyle gomoku but with synchroneous play. Any line of 5 on a 13x13 board wins.",
        [2, 3, 4, 5, 6], //playercount.
        [
            new BoardBuilder(13, 13, new MNKBoardRuleset(ScoringLength: 5, IsBoardDoneWhenScored: true))
        ],
        isKriegspiel: false,
        isSynchronousMode: true
    );
}
