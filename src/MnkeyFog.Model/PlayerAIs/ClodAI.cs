using MnkeyFog.Model.Template;
using MnkeyFog.Model.Views;

namespace MnkeyFog.Model.PlayerAIs {

    [ModelSerializable]
    public class ClodAI : IPlayerAI {
        public string Description => "Clod, Difficulty 2";

        public void Attempt(GameView gameView) {
            var actionFactories = gameView.AvailableActions;
            var factorySpaceActions = new List<GameActionFactoryForSpace>(actionFactories.OfType<GameActionFactoryForSpace>());
            var factoryColumnActions = new List<GameActionFactoryForColumn>(actionFactories.OfType<GameActionFactoryForColumn>());
            var simpleFactory = actionFactories.OfType<GameActionFactoryForSimple>().FirstOrDefault();

            // Column-based (drop) games: drop into columns in center-out order; first legal drop is played.
            if (factoryColumnActions.Count > 0) {
                foreach (var board in gameView.Boards) {
                    foreach (var col in GetCenterOutColumns(board.ColumnCount)) {
                        gameView.Attempt(factoryColumnActions[0].Create(board.BoardIndex, col));
                    }
                }
                if (simpleFactory != null) {
                    gameView.Attempt(simpleFactory.Create());
                }
                return;
            }

            // Iterate ALL boards - handles multi-board games correctly
            foreach (var board in gameView.Boards) {
                sbyte rc = board.RowCount;  // row count  
                sbyte cc = board.ColumnCount;

                // Calculate center: (count - 1) / 2, explicit casts throughout               
                double centerX = (cc - 1) / 2.0;      // force double arithmetic
                double centerY = (rc - 1) / 2.0;

                sbyte centerCol = (sbyte)Math.Floor(centerX);
                sbyte centerRow = (sbyte)Math.Floor(centerY);

                // Vertical scan through center column
                for (sbyte delta = -3; delta <= 3; delta++) {
                    sbyte testRow = ((sbyte)(centerRow + delta));   // sbyte + sbyte = sbyte
                    gameView.Attempt(factorySpaceActions[0].Create(board.BoardIndex, centerCol, testRow));
                }

                // Horizontal scan through center row
                for (sbyte delta = -3; delta <= 3; delta++) {
                    sbyte testCol = ((sbyte)(centerCol + delta));
                    gameView.Attempt(factorySpaceActions[0].Create(board.BoardIndex, testCol, centerRow));
                }

                // Diagonal up-right through center 
                for (sbyte delta = -3; delta <= 3; delta++) {
                    sbyte diagCol = ((sbyte)(centerCol + delta));
                    sbyte diagRow = ((sbyte)(centerRow + delta));
                    gameView.Attempt(factorySpaceActions[0].Create(board.BoardIndex, diagCol, diagRow));
                }

                // Diagonal up-left through center
                for (sbyte delta = -3; delta <= 3; delta++) {
                    sbyte diagCol2 = ((sbyte)(centerCol + delta));
                    sbyte diagRow2 = ((sbyte)(centerRow - delta));
                    gameView.Attempt(factorySpaceActions[0].Create(board.BoardIndex, diagCol2, diagRow2));
                }
            }

            // SpaceViews fallback: try each space for coordinate lookup
            foreach (var spaceView in gameView.SpaceViews) {
                if (factorySpaceActions.Count > 0) {
                    gameView.Attempt(factorySpaceActions[0].Create(spaceView.BoardIndex, spaceView.Col, spaceView.Row));
                }
            }

            // Final fallback: simple action
            if (simpleFactory != null) {
                gameView.Attempt(simpleFactory.Create());
            }
        }

        private static IEnumerable<sbyte> GetCenterOutColumns(sbyte columnCount) {
            var center = (columnCount - 1) / 2;
            for (var delta = 0; delta < columnCount; delta++) {
                var right = (sbyte)(center + delta);
                if (right >= 0 && right < columnCount) {
                    yield return right;
                }
                var left = (sbyte)(center - delta);
                if (left >= 0 && left < columnCount && left != right) {
                    yield return left;
                }
            }
        }
    }
}
