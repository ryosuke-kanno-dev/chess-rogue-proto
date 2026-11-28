using System.Collections.Generic;
using UnityEngine;

namespace Chebyss.Battle
{
    public class EnemyTurnProcessor
    {
        private readonly IReadOnlyDictionary<EnemyArchetype, IEnemyMoveRule> rules;
        private readonly IReadOnlyDictionary<EnemyArchetype, EnemyMovementPatternSO> patterns;

        public EnemyTurnProcessor(
            IReadOnlyDictionary<EnemyArchetype, IEnemyMoveRule> rules,
            IReadOnlyDictionary<EnemyArchetype, EnemyMovementPatternSO> patterns)
        {
            this.rules = rules;
            this.patterns = patterns;
        }

        public EnemyTurnResult Process(BoardState board)
        {
            var actions = new List<EnemyActionRecord>();

            // 全滅判定用：このターンの開始時にキング以外の味方駒がいたか
            bool hadPieces = CountNonKingPlayerPieces(board) > 0;

            foreach (var enemyPos in board.GetAllEnemyPiecePositionsOrdered())
            {
                if (!board.TryGetEnemyPiece(enemyPos, out var enemy)) continue;

                if (!rules.TryGetValue(enemy.enemyArchetype, out var rule) ||
                    !patterns.TryGetValue(enemy.enemyArchetype, out var pattern))
                {
                    continue;
                }

                if (HasActiveEffect(enemy, StatusEffectType.Stun))
                {
                    actions.Add(new EnemyActionRecord(enemy.instanceId, enemy.position, true, null, false));
                    continue;
                }

                var finalPosition = enemy.position;
                Vector2Int? destination = null;

                if (!ShouldSkipMoveBySlow(enemy, board.CurrentTurn))
                {
                    destination = rule.DetermineMoveDestination(enemy, board, pattern);
                    if (destination.HasValue)
                    {
                        board.ApplyMove(false, enemy.position, destination.Value);
                        finalPosition = destination.Value;
                    }
                }

                // 弓兵：移動のあと、射線の通る味方駒（キングを含む）を、離れた位置から撃つ
                if (enemy.enemyArchetype == EnemyArchetype.Archer)
                {
                    int range = pattern is ArcherMovementPatternSO archerPattern ? Mathf.Max(1, archerPattern.attackRange) : 3;

                    if (ArcherTargeting.TryFindTarget(board, finalPosition, range, out var shotPos, ignorePos: null) &&
                        (shotPos == board.KingPosition || board.TryGetPlayerPiece(shotPos, out _)))
                    {
                        if (shotPos == board.KingPosition)
                        {
                            if (AttackKing(board, enemy, pattern, destination, actions))
                                return new EnemyTurnResult(kingDefeated: true, actions);
                        }
                        else
                        {
                            board.TryGetPlayerPiece(shotPos, out var shotTarget);
                            AttackPiece(board, enemy, destination, shotPos, shotTarget, actions);
                        }
                    }
                    else
                    {
                        actions.Add(new EnemyActionRecord(enemy.instanceId, enemy.position, false, destination, false));
                    }
                    continue;
                }

                // a. キングに隣接していれば、従来どおりキングを攻撃する
                if (NearestPieceMoveHelper.ChebyshevDistance(finalPosition, board.KingPosition) == 1)
                {
                    if (AttackKing(board, enemy, pattern, destination, actions))
                        return new EnemyTurnResult(kingDefeated: true, actions);

                    continue;
                }

                // b. キングに隣接していない場合のみ、隣接する味方駒（キング除く）のうちHPが最も低い駒を攻撃する。
                // c. 対象は毎回その時点の盤面から選ぶため、同ターン内で駒が倒れた後は残りの駒から選び直される。
                if (TryFindWeakestAdjacentPlayerPiece(board, finalPosition, out var targetPos, out var target))
                {
                    AttackPiece(board, enemy, destination, targetPos, target, actions);
                    continue;
                }

                actions.Add(new EnemyActionRecord(enemy.instanceId, enemy.position, false, destination, false));
            }

            bool allPiecesDefeated = hadPieces && CountNonKingPlayerPieces(board) == 0;
            return new EnemyTurnResult(kingDefeated: false, actions, allPiecesDefeated);
        }

        // キングへの攻撃（ダメージ＝pattern.kingDamage）。キングが倒れたらtrue。
        private static bool AttackKing(BoardState board, PieceSnapshot enemy, EnemyMovementPatternSO pattern,
            Vector2Int? destination, List<EnemyActionRecord> actions)
        {
            int kingDamage = pattern.kingDamage;
            var kingDamageOutcome = new AttackOutcome(
                damage: kingDamage,
                targetDefeated: false,
                appliedEffects: null,
                knockbackDestination: null,
                pursuitMoveCandidates: null,
                chainCollisionResult: null);

            board.ApplyAttack(true, board.KingPosition, kingDamageOutcome);

            bool kingDown = board.TryGetPlayerPiece(board.KingPosition, out var king) && king.currentHp <= 0;
            actions.Add(new EnemyActionRecord(
                enemy.instanceId, enemy.position, false, destination, true,
                board.KingPosition, kingDamage, kingDown));

            return kingDown;
        }

        // 味方駒への攻撃（ダメージ＝enemy.attack）。
        private static void AttackPiece(BoardState board, PieceSnapshot enemy, Vector2Int? destination,
            Vector2Int targetPos, PieceSnapshot target, List<EnemyActionRecord> actions)
        {
            int damage = enemy.attack;
            bool defeated = target.currentHp - damage <= 0;

            var outcome = new AttackOutcome(
                damage: damage,
                targetDefeated: defeated,
                appliedEffects: null,
                knockbackDestination: null,
                pursuitMoveCandidates: null,
                chainCollisionResult: null);

            board.ApplyAttack(true, targetPos, outcome);

            actions.Add(new EnemyActionRecord(
                enemy.instanceId, enemy.position, false, destination, false,
                targetPos, damage, defeated));
        }

        // インテント表示用：BoardStateの複製の上でProcess()をそのまま実行し、
        // 実際に起きることと完全に一致する予告を得る。複製なので本物の盤面には影響しない。
        public EnemyTurnResult PreviewNextTurn(BoardState board)
        {
            return Process(board.Clone());
        }

        private static int CountNonKingPlayerPieces(BoardState board)
        {
            int count = 0;
            foreach (var pos in board.GetAllPlayerPiecePositionsOrdered())
            {
                if (board.TryGetPlayerPiece(pos, out var piece) && piece.pieceType != PieceType.King)
                    count++;
            }
            return count;
        }

        // 隣接（チェビシェフ距離1）する味方駒（キング除く）のうちcurrentHpが最小の駒。
        // 同値は GetAllPlayerPiecePositionsOrdered の順で先のものを優先する（厳密に小さい場合のみ更新）。
        private static bool TryFindWeakestAdjacentPlayerPiece(
            BoardState board, Vector2Int from, out Vector2Int targetPos, out PieceSnapshot target)
        {
            targetPos = default;
            target = default;
            bool found = false;

            foreach (var pos in board.GetAllPlayerPiecePositionsOrdered())
            {
                if (!board.TryGetPlayerPiece(pos, out var piece)) continue;
                if (piece.pieceType == PieceType.King) continue;
                if (NearestPieceMoveHelper.ChebyshevDistance(from, pos) != 1) continue;

                if (!found || piece.currentHp < target.currentHp)
                {
                    found = true;
                    targetPos = pos;
                    target = piece;
                }
            }

            return found;
        }

        // EnemyThreatCalculatorと共有する（スタン・スロウの判定を、敵ターンの処理と危険マスの計算で同一にする）
        internal static bool HasActiveEffect(PieceSnapshot piece, StatusEffectType type)
        {
            foreach (var effect in piece.statusEffects)
                if (effect.type == type && effect.remainingTurns > 0) return true;
            return false;
        }

        internal static bool ShouldSkipMoveBySlow(PieceSnapshot piece, int currentTurn)
        {
            foreach (var effect in piece.statusEffects)
            {
                if (effect.type != StatusEffectType.Slow || effect.remainingTurns <= 0) continue;
                int interval = 1 + Mathf.Max(0, Mathf.RoundToInt(effect.magnitude));
                if ((currentTurn - effect.appliedTurn) % interval == 0) return true;
            }
            return false;
        }
    }
}