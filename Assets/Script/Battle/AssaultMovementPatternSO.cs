using UnityEngine;

namespace Chebyss.Battle
{
    [CreateAssetMenu(menuName = "Chebyss/Enemy/Assault Pattern", fileName = "AssaultPattern")]
    public class AssaultMovementPatternSO : EnemyMovementPatternSO
    {
        [Tooltip("1ターンに進むマス数（8方向。駒に隣接した時点で止まる）")]
        [Min(1)]
        public int moveSteps = 2;
    }
}
