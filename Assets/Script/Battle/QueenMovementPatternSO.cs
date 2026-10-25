using UnityEngine;

namespace Chebyss.Battle
{
    [CreateAssetMenu(menuName = "Chebyss/Queen Movement Pattern", fileName = "QueenMovementPattern")]
    public class QueenMovementPatternSO : PieceMovementPatternSO
    {
        // クイーン固有の追加フィールドはなし。
        // moveRange（射程の上限マス数。0は無制限）・onHitEffectsは基底クラスのフィールドを使う。

        // アセット作成時の初期値
        private void Reset()
        {
            pieceType = PieceType.Queen;
            moveRange = 3;
        }
    }
}
