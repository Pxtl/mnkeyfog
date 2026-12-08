namespace MnkeyFog.Model.PlayerAIs;

/// <summary>
/// Creates <see cref="IPlayerAI"/> instances. Two entry points:
/// <see cref="CreateByDifficulty(int)"/> (the difficulty number the user picks
/// with <c>!addaiplayer &lt;difficulty&gt;</c>) and
/// <see cref="Create(string)"/> (reconstructs an AI from its persisted type name,
/// used by the bsky server on load).
/// </summary>
public static class PlayerAIFactory {
    /// <summary>The lowest supported difficulty (Randy/RandomAI).</summary>
    public const int MinDifficulty = 1;
    /// <summary>The highest supported difficulty (Carla).</summary>
    public const int MaxDifficulty = 6;

    /// <summary>
    /// Create an <see cref="IPlayerAI"/> by difficulty number (1–6). 1=Randy
    /// (Random), 2=Clod, 3=Aster, 4=Eager, 5=Monty, 6=Carla.
    /// </summary>
    public static IPlayerAI CreateByDifficulty(int difficulty) {
        return difficulty switch {
            1 => new RandomAI(),
            2 => new ClodAI(),
            3 => new AsterAI(),
            4 => new EagerAI(),
            5 => new MontyAI(),
            6 => new CarlaAI(),
            _ => throw new ArgumentOutOfRangeException(nameof(difficulty),
                $"Difficulty must be between {MinDifficulty} and {MaxDifficulty}."),
        };
    }

    /// <summary>
    /// Reconstruct an <see cref="IPlayerAI"/> from its persisted type name (e.g.
    /// "RandomAI"). Used by the bsky server to restore AI players from persisted
    /// state. Unknown names fall back to <see cref="RandomAI"/>.
    /// </summary>
    public static IPlayerAI Create(string typeName) {
        return typeName switch {
            "RandomAI" => new RandomAI(),
            "ClodAI" => new ClodAI(),
            "AsterAI" => new AsterAI(),
            "EagerAI" => new EagerAI(),
            "MontyAI" => new MontyAI(),
            "CarlaAI" => new CarlaAI(),
            _ => new RandomAI(),
        };
    }
}
