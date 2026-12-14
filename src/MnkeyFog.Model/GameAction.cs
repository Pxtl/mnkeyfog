using System.ComponentModel;
using MnkeyFog.Model.Views;

namespace MnkeyFog.Model;

[ModelSerializable]
[ImmutableObject(true)]
public abstract record GameAction() {
    public abstract IPlayActionResult Attempt(GameState gameState, int actionPlayerIndex);
    public abstract void DoAction(GameState gameState, int actionPlayer);
    public abstract bool IsActionCollision(PlayerAction otherAction, int actionPlayer);
    public abstract void DoActionCollision(GameState gameState, int actionPlayer, IReadOnlyList<PlayerAction> collisions);

    /// <summary>
    /// Returns true if this action is doable for <paramref name="boardView"/> —
    /// i.e. it is structurally valid for the board AND the targeted space(s) are
    /// not known full. This is a player API: it runs against the player's
    /// <see cref="BoardView"/>, so it only consults what the player KNOWS (the
    /// view's marks). A space the player cannot see is not known full, so the
    /// player is free to play it and learn the outcome (Kriegspiel / hidden-info
    /// games). Most actions are always doable; actions targeting a specific
    /// position override this. An AI that needs an unfiltered view can generate
    /// one (e.g. a spectator view).
    /// </summary>
    public virtual bool IsDoable(BoardView boardView) => true;
    public PlayerAction GetPlayerAction(int playerIndex) => new PlayerAction(this, playerIndex);

    public IPlayActionResult Attempt(GameState gameState, Player actionPlayerInfo)
    => Attempt(gameState, actionPlayerInfo.Index);
}
