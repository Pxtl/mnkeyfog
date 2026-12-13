using System.ComponentModel;

namespace MnkeyFog.Model;

[ModelSerializable]
[ImmutableObject(true)]
public abstract record GameAction() {
    public abstract IPlayActionResult Attempt(GameState gameState, int actionPlayerIndex);
    public abstract void DoAction(GameState gameState, int actionPlayer);
    public abstract bool IsActionCollision(PlayerAction otherAction, int actionPlayer);
    public abstract void DoActionCollision(GameState gameState, int actionPlayer, IReadOnlyList<PlayerAction> collisions);

    /// <summary>
    /// Returns true if this action would place a mark on <paramref name="board"/>
    /// (a "real" move) rather than being a no-op. Lets the AIs enumerate only
    /// doable moves without the AI knowing board internals. Most actions are
    /// always doable; actions targeting a specific position override this.
    /// </summary>
    public virtual bool IsDoable(Board board) => true;
    public PlayerAction GetPlayerAction(int playerIndex) => new PlayerAction(this, playerIndex);

    public IPlayActionResult Attempt(GameState gameState, Player actionPlayerInfo)
    => Attempt(gameState, actionPlayerInfo.Index);
}
