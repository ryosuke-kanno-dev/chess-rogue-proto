using System.Collections.Generic;
using UnityEngine; // Vector2Intのみ使用

namespace Chebyss.Battle
{
    /// <summary>
    /// クイーンの8方向（縦横斜め）の射線移動・攻撃ルール。
    /// RookLineRule・BishopLineRuleと同じ作り（LineMovementHelperの共通処理を使用）。
    /// 吹き飛ばし・追撃移動はない。射程はpattern.moveRange（0は無制限）。
    /// </summary>
    public class QueenLineRule : IMovementAttackRule
    {
        private static readonly Vector2Int[] Directions =
        {
            new(1, 0), new(-1, 0), new(0, 1), new(0, -1),
            new(1, 1), new(1, -1), new(-1, 1), new(-1, -1)
        };

        public List<Vector2Int> GetMovableTiles(PieceSnapshot piece, BoardState board, PieceMovementPatternSO pattern)
        {
            var result = new List<Vector2Int>();
            foreach (var dir in Directions)
            {
                var walk = LineMovementHelper.WalkDirection(piece.position, dir, pattern.moveRange, piece.isPlayerSide, board);
                result.AddRange(walk.movableTiles);
            }
            return result;
        }

        public List<Vector2Int> GetAttackableTiles(PieceSnapshot piece, BoardState board, PieceMovementPatternSO pattern)
        {
            var result = new List<Vector2Int>();
            foreach (var dir in Directions)
            {
                var walk = LineMovementHelper.WalkDirection(piece.position, dir, pattern.moveRange, piece.isPlayerSide, board);
                if (walk.attackableEnemyTile.HasValue)
                    result.Add(walk.attackableEnemyTile.Value);
            }
            return result;
        }

        public AttackOutcome ExecuteAttack(PieceSnapshot attacker, PieceSnapshot target, BoardState board, PieceMovementPatternSO pattern)
        {
            int damage = attacker.attack;
            bool defeated = target.currentHp - damage <= 0;

            return new AttackOutcome(
                damage: damage,
                targetDefeated: defeated,
                appliedEffects: pattern.onHitEffects,
                knockbackDestination: null,
                pursuitMoveCandidates: null,
                chainCollisionResult: null);
        }
    }
}
