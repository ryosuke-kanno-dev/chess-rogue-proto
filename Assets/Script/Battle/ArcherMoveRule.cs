using UnityEngine;

namespace Chebyss.Battle
{
    /// <summary>
    /// 弓兵の移動：射線が通っていれば動かずに撃つ。通っていなければ、射線の通るマス（味方駒に隣接しないものを優先）へ動く。
    /// 無ければ、最も近い味方駒へ近づく（味方駒に隣接する位置までは近づかない）。
    /// </summary>
    public class ArcherMoveRule : IEnemyMoveRule
    {
        public Vector2Int? DetermineMoveDestination(PieceSnapshot enemy, BoardState board, EnemyMovementPatternSO pattern)
        {
            int range = pattern is ArcherMovementPatternSO archerPattern ? Mathf.Max(1, archerPattern.attackRange) : 3;

            // 射線が通っている：動かずに撃つ
            if (ArcherTargeting.TryFindTarget(board, enemy.position, range, out _)) return null;

            // 周囲8マスのうち、そこから撃てるマス（自分の元の位置は遮蔽として無視する）
            Vector2Int? firstAny = null;
            foreach (var direction in ArcherTargeting.Directions)
            {
                var candidate = enemy.position + direction;
                if (!board.IsInBounds(candidate) || board.IsOccupied(candidate)) continue;
                if (!ArcherTargeting.TryFindTarget(board, candidate, range, out _, enemy.position)) continue;

                if (!firstAny.HasValue) firstAny = candidate;
                if (!ArcherTargeting.IsAdjacentToPlayerPiece(board, candidate)) return candidate;
            }

            if (firstAny.HasValue) return firstAny; // 隣接するマスしかない場合は、その最初のマス

            // 射線の通るマスが無い：最も近い味方駒へ近づく
            var nearest = NearestPieceMoveHelper.FindNearestPlayerPiece(enemy.position, board);
            if (nearest is null) return null;

            var step = NearestPieceMoveHelper.BfsFindNextStep(enemy.position, nearest.Value, board);
            if (!step.HasValue) return null;

            // 味方駒に隣接する位置までは近づかない
            if (ArcherTargeting.IsAdjacentToPlayerPiece(board, step.Value)) return null;

            return step;
        }
    }
}
