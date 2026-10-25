using UnityEngine;

namespace Chebyss.Battle
{
    /// <summary>
    /// 突撃兵の移動：キングを除いてHPが最も低い味方駒（いなければキング）へ、1ターンに複数マス進む。
    /// 目標に隣接した時点で止まる。
    /// </summary>
    public class AssaultMoveRule : IEnemyMoveRule
    {
        public Vector2Int? DetermineMoveDestination(PieceSnapshot enemy, BoardState board, EnemyMovementPatternSO pattern)
        {
            int steps = pattern is AssaultMovementPatternSO assaultPattern ? Mathf.Max(1, assaultPattern.moveSteps) : 2;

            if (!TryFindTarget(board, out var target)) return null;

            var current = enemy.position;
            for (int i = 0; i < steps; i++)
            {
                if (NearestPieceMoveHelper.ChebyshevDistance(current, target) <= 1) break;

                var next = NearestPieceMoveHelper.BfsFindNextStep(current, target, board);
                if (!next.HasValue) break;

                current = next.Value;
            }

            return current == enemy.position ? (Vector2Int?)null : current;
        }

        // キングを除いてcurrentHpが最も小さい駒（同値は座標順で先の駒）。キング以外がいなければキング。
        private static bool TryFindTarget(BoardState board, out Vector2Int target)
        {
            target = default;
            bool found = false;
            int lowestHp = int.MaxValue;

            foreach (var pos in board.GetAllPlayerPiecePositionsOrdered())
            {
                if (!board.TryGetPlayerPiece(pos, out var piece)) continue;
                if (piece.pieceType == PieceType.King) continue;

                if (!found || piece.currentHp < lowestHp)
                {
                    found = true;
                    lowestHp = piece.currentHp;
                    target = pos;
                }
            }

            if (found) return true;

            if (board.TryGetPlayerPiece(board.KingPosition, out _))
            {
                target = board.KingPosition;
                return true;
            }

            return false;
        }
    }
}
