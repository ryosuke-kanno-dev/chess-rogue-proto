using System.Collections.Generic;
using UnityEngine;

namespace Chebyss.Battle
{
    /// <summary>
    /// 弓兵の射撃の対象の判定。MonoBehaviourに依存しない。
    /// 縦横斜めの8方向に、射程まで射線を伸ばす。最初に当たった駒が味方側（キングを含む）なら対象の候補、
    /// 敵側の駒なら遮られる。
    /// </summary>
    public static class ArcherTargeting
    {
        public static readonly Vector2Int[] Directions =
        {
            new Vector2Int(0, 1), new Vector2Int(1, 1), new Vector2Int(1, 0), new Vector2Int(1, -1),
            new Vector2Int(0, -1), new Vector2Int(-1, -1), new Vector2Int(-1, 0), new Vector2Int(-1, 1)
        };

        /// <summary>
        /// fromから射程内で撃てる味方駒を探す。キングがいればキング、いなければHPが最も低い駒
        /// （同値はGetAllPlayerPiecePositionsOrderedの順で先の駒）。ignorePosのマスは、遮蔽としても対象としても無視する。
        /// </summary>
        public static bool TryFindTarget(BoardState board, Vector2Int from, int range, out Vector2Int targetPos,
            Vector2Int? ignorePos = null)
        {
            targetPos = default;

            var candidates = new HashSet<Vector2Int>();

            foreach (var direction in Directions)
            {
                for (int distance = 1; distance <= range; distance++)
                {
                    var pos = from + direction * distance;
                    if (!board.IsInBounds(pos)) break;
                    if (ignorePos.HasValue && pos == ignorePos.Value) continue;

                    if (board.TryGetPlayerPiece(pos, out _))
                    {
                        candidates.Add(pos);
                        break;
                    }

                    if (board.TryGetEnemyPiece(pos, out _)) break; // 敵側の駒に遮られる
                }
            }

            if (candidates.Count == 0) return false;

            if (candidates.Contains(board.KingPosition))
            {
                targetPos = board.KingPosition;
                return true;
            }

            bool found = false;
            int lowestHp = int.MaxValue;
            foreach (var pos in board.GetAllPlayerPiecePositionsOrdered())
            {
                if (!candidates.Contains(pos)) continue;
                if (!board.TryGetPlayerPiece(pos, out var piece)) continue;

                if (!found || piece.currentHp < lowestHp)
                {
                    found = true;
                    lowestHp = piece.currentHp;
                    targetPos = pos;
                }
            }

            return found;
        }

        /// <summary>チェビシェフ距離1以内に、味方側の駒（キングを含む）がいるか。</summary>
        public static bool IsAdjacentToPlayerPiece(BoardState board, Vector2Int pos)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dy = -1; dy <= 1; dy++)
                {
                    if (dx == 0 && dy == 0) continue;
                    if (board.TryGetPlayerPiece(new Vector2Int(pos.x + dx, pos.y + dy), out _)) return true;
                }
            }
            return false;
        }
    }
}
