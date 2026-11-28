using System.Collections.Generic;
using UnityEngine;

namespace Chebyss.Battle
{
    /// <summary>
    /// 危険マスの計算結果。敵の位置ごとの危険マスと、マスごとの「狙う敵の数」。
    /// </summary>
    public sealed class EnemyThreatMap
    {
        // 敵のいるマス → その敵の危険マス
        public readonly Dictionary<Vector2Int, HashSet<Vector2Int>> cellsByEnemy = new Dictionary<Vector2Int, HashSet<Vector2Int>>();

        // マス → 狙う敵の数
        public readonly Dictionary<Vector2Int, int> threatCount = new Dictionary<Vector2Int, int>();

        public bool TryGetEnemyCells(Vector2Int enemyPos, out HashSet<Vector2Int> cells) =>
            cellsByEnemy.TryGetValue(enemyPos, out cells);
    }

    /// <summary>
    /// 「どのマスに駒がいると、次の敵ターンに攻撃されるかもしれないか」を求める。MonoBehaviourに依存しない。
    /// 敵ごとの危険マス = 移動可能マス（現在地を含む）から攻撃できるマスの和集合（安全側＝多めに見積もる）。
    /// 経路・移動先の妨害は敵駒のみ考慮し、プレイヤー駒は無視する。BoardStateは読むだけで書き換えない。
    /// 敵種を足すときは、ここ（ComputeReach・攻撃範囲）も更新する。
    /// </summary>
    public class EnemyThreatCalculator
    {
        private static readonly Vector2Int[] EightDirections = ArcherTargeting.Directions;

        private readonly IReadOnlyDictionary<EnemyArchetype, EnemyMovementPatternSO> patterns;

        public EnemyThreatCalculator(IReadOnlyDictionary<EnemyArchetype, EnemyMovementPatternSO> patterns)
        {
            this.patterns = patterns;
        }

        // 盤面にいる敵すべて（未出現の増援は含めない）
        public EnemyThreatMap Calculate(BoardState board)
        {
            var map = new EnemyThreatMap();

            foreach (var pos in board.GetAllEnemyPiecePositionsOrdered())
            {
                if (!board.TryGetEnemyPiece(pos, out var enemy)) continue;

                var cells = CalculateForEnemy(board, enemy);
                map.cellsByEnemy[pos] = cells;

                foreach (var cell in cells)
                {
                    map.threatCount.TryGetValue(cell, out int count);
                    map.threatCount[cell] = count + 1;
                }
            }

            return map;
        }

        // 敵1体の危険マス
        public HashSet<Vector2Int> CalculateForEnemy(BoardState board, PieceSnapshot enemy)
        {
            var danger = new HashSet<Vector2Int>();

            // EnemyTurnProcessor.Processと同じく、ルール・パターンが登録されていない敵は何もしない
            if (patterns == null || !patterns.TryGetValue(enemy.enemyArchetype, out var pattern)) return danger;

            // スタン中は行動しない
            if (EnemyTurnProcessor.HasActiveEffect(enemy, StatusEffectType.Stun)) return danger;

            // スロウで次の敵ターンに移動できなければ、現在地のみ（攻撃は行う）
            HashSet<Vector2Int> reach;
            if (EnemyTurnProcessor.ShouldSkipMoveBySlow(enemy, board.CurrentTurn))
                reach = new HashSet<Vector2Int> { enemy.position };
            else
                reach = ComputeReach(board, enemy, pattern);

            if (enemy.enemyArchetype == EnemyArchetype.Archer)
            {
                int range = pattern is ArcherMovementPatternSO archerPattern ? Mathf.Max(1, archerPattern.attackRange) : 3;
                foreach (var from in reach)
                    AddArcherCells(board, from, enemy.position, range, danger);
            }
            else
            {
                foreach (var from in reach)
                    AddMeleeCells(board, from, danger);
            }

            // 敵のいるマスには味方駒は立てないため除く
            danger.RemoveWhere(cell => board.TryGetEnemyPiece(cell, out _));
            return danger;
        }

        // 移動可能マス（現在地を含む）
        private static HashSet<Vector2Int> ComputeReach(BoardState board, PieceSnapshot enemy, EnemyMovementPatternSO pattern)
        {
            var reach = new HashSet<Vector2Int> { enemy.position };

            switch (enemy.enemyArchetype)
            {
                case EnemyArchetype.Boss:
                {
                    // 直進のボス：前方1マス＋現在地のみ
                    var direction = pattern is StraightAdvanceMovementPatternSO straight
                        ? straight.advanceDirection
                        : new Vector2Int(0, -1);
                    var destination = enemy.position + direction;
                    if (board.IsInBounds(destination) && !board.TryGetEnemyPiece(destination, out _))
                        reach.Add(destination);
                    break;
                }
                case EnemyArchetype.Assault:
                {
                    int steps = pattern is AssaultMovementPatternSO assault ? Mathf.Max(1, assault.moveSteps) : 2;
                    Flood(board, enemy.position, steps, reach);
                    break;
                }
                default:
                    // スカウト・逃げる敵・弓兵は1歩（8方向）
                    Flood(board, enemy.position, 1, reach);
                    break;
            }

            return reach;
        }

        // startから8方向にstepsマスぶん広げる（敵駒のマスは通れない。味方駒は無視）
        private static void Flood(BoardState board, Vector2Int start, int steps, HashSet<Vector2Int> reach)
        {
            var frontier = new List<Vector2Int> { start };

            for (int i = 0; i < steps && frontier.Count > 0; i++)
            {
                var next = new List<Vector2Int>();
                foreach (var current in frontier)
                {
                    foreach (var direction in EightDirections)
                    {
                        var pos = current + direction;
                        if (!board.IsInBounds(pos) || reach.Contains(pos)) continue;
                        if (board.TryGetEnemyPiece(pos, out _)) continue;

                        reach.Add(pos);
                        next.Add(pos);
                    }
                }
                frontier = next;
            }
        }

        // 近接：隣接8マス（EnemyTurnProcessorの隣接＝チェビシェフ距離1と同じ）
        private static void AddMeleeCells(BoardState board, Vector2Int from, HashSet<Vector2Int> danger)
        {
            foreach (var direction in EightDirections)
            {
                var pos = from + direction;
                if (board.IsInBounds(pos)) danger.Add(pos);
            }
        }

        // 弓兵：ArcherTargetingと同じ8方向・射程。敵駒に遮られる。味方駒は無視。元の位置は遮蔽にしない
        private static void AddArcherCells(BoardState board, Vector2Int from, Vector2Int origin, int range, HashSet<Vector2Int> danger)
        {
            foreach (var direction in EightDirections)
            {
                for (int distance = 1; distance <= range; distance++)
                {
                    var pos = from + direction * distance;
                    if (!board.IsInBounds(pos)) break;
                    if (pos == origin) continue;
                    if (board.TryGetEnemyPiece(pos, out _)) break;

                    danger.Add(pos);
                }
            }
        }
    }
}