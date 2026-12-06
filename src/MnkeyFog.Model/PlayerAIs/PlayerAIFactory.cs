namespace MnkeyFog.Model.PlayerAIs;

/// <summary>
/// Reconstructs an <see cref="IPlayerAI"/> from its persisted type name (e.g.
/// "RandomAI"). Used by the bsky server to restore AI players from persisted
/// state. Unknown names fall back to <see cref="RandomAI"/>.
/// </summary>
public static class PlayerAIFactory {
    public static IPlayerAI Create(string typeName) {
        return typeName switch {
            "RandomAI" => new RandomAI(),
            "ClodAI" => new ClodAI(),
            "AsterAI" => new AsterAI(),
            _ => new RandomAI(),
        };
    }
}
