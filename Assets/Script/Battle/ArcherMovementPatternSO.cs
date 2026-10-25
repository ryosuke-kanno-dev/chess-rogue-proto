using UnityEngine;

namespace Chebyss.Battle
{
    [CreateAssetMenu(menuName = "Chebyss/Enemy/Archer Pattern", fileName = "ArcherPattern")]
    public class ArcherMovementPatternSO : EnemyMovementPatternSO
    {
        [Tooltip("射撃の射程（マス数。縦横斜めの8方向。間に駒があると遮られる）")]
        [Min(1)]
        public int attackRange = 3;
    }
}
