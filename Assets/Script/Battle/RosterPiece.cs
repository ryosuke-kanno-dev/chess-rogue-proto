using UnityEngine;

namespace Chebyss.Battle
{
    /// <summary>
    /// 名簿の駒1体分。ラン全体で持ち越す状態（装備・経験値・ランク・倒れているか・前回の配置）を持つ。
    /// idはラン固有（1から順に付く）。同じ種類の駒を複数持てる。
    /// </summary>
    public class RosterPiece
    {
        public readonly int id;
        public readonly PieceType type;

        public int rank = 1;
        public int xp;
        public bool isDead;

        // 出撃枠（RunState）で「出撃」になっているか。falseは控え。
        public bool isDeployed;

        public readonly EquipmentInstance[] slots;

        public Vector2Int? lastPlacement;

        public RosterPiece(int id, PieceType type)
        {
            this.id = id;
            this.type = type;
            slots = new EquipmentInstance[RunState.SlotsPerPiece];
        }
    }

    /// <summary>名簿の駒の表示名。同じ種類が2体以上いるときは、名簿の順で番号を付ける。</summary>
    public static class RosterNames
    {
        public static string GetTypeName(PieceType type)
        {
            switch (type)
            {
                case PieceType.Knight: return "ナイト";
                case PieceType.Rook:   return "ルーク";
                case PieceType.Bishop: return "ビショップ";
                case PieceType.Pawn:   return "ポーン";
                case PieceType.Queen:  return "クイーン";
                default:               return type.ToString();
            }
        }

        // 名簿（死亡中を含む）に同じ種類が2体以上いるときは「ナイト(1)」「ナイト(2)」のように番号を付ける
        public static string GetDisplayName(RosterPiece piece)
        {
            if (piece == null) return "";

            string baseName = GetTypeName(piece.type);

            int total = 0;
            int index = 0;
            foreach (var other in RunState.Roster)
            {
                if (other.type != piece.type) continue;

                total++;
                if (other.id == piece.id) index = total;
            }

            return total >= 2 && index > 0 ? $"{baseName}({index})" : baseName;
        }
    }
}
