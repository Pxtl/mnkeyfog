namespace MnkeyFog.Model.Server;

/// <summary>
/// One AI-controlled participant within a persisted
/// <see cref="PersistedGameSession"/>, used by the bsky server. Maps the AI's
/// player slot index to the <see cref="MnkeyFog.Model.PlayerAIs.IPlayerAI"/> type
/// name (e.g. "RandomAI") so the strategy can be reconstructed on load.
/// </summary>
[ModelSerializable]
public sealed record PersistedAIPlayer(int PlayerIndex, string TypeName);
