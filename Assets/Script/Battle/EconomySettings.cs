using System;
using UnityEngine;

namespace Chebyss.Battle
{
    /// <summary>
    /// コイン（通貨）の入手量・売却価格の調整値。BattleBootstrapperのInspectorから編集する（暫定値）。
    /// 全ての値は、負の値を0として扱う。MonoBehaviourに依存しない。
    /// </summary>
    [Serializable]
    public class EconomySettings
    {
        [Header("敵の撃破で得るコイン")]
        [Tooltip("スカウトを倒したときのコイン")]
        public int scoutKillCoins = 2;

        [Tooltip("突撃兵を倒したときのコイン")]
        public int assaultKillCoins = 3;

        [Tooltip("弓兵を倒したときのコイン")]
        public int archerKillCoins = 3;

        [Tooltip("逃げる敵を倒したときのコイン")]
        public int retreaterKillCoins = 5;

        [Tooltip("ボスを倒したときのコイン")]
        public int bossKillCoins = 10;

        [Header("装備の売却価格（レアリティ別）")]
        [Tooltip("Commonの装備の売却価格")]
        public int sellCommon = 3;

        [Tooltip("Rareの装備の売却価格")]
        public int sellRare = 8;

        [Tooltip("Epicの装備の売却価格")]
        public int sellEpic = 20;

        [Tooltip("Legendaryの装備の売却価格")]
        public int sellLegendary = 50;

        [Header("階のクリアで得るコイン")]
        [Tooltip("階のクリア報酬の基礎値")]
        public int floorClearBase = 5;

        [Tooltip("階のクリア報酬に、階数×この値を加える")]
        public int floorClearPerFloor = 1;

        [Tooltip("ボス階のクリア報酬に加えるボーナス")]
        public int bossFloorClearBonus = 10;

        // 敵の種類ごとの、撃破で得るコイン
        public int GetKillCoins(EnemyArchetype archetype)
        {
            switch (archetype)
            {
                case EnemyArchetype.Boss:      return Math.Max(0, bossKillCoins);
                case EnemyArchetype.Scout:     return Math.Max(0, scoutKillCoins);
                case EnemyArchetype.Retreater: return Math.Max(0, retreaterKillCoins);
                case EnemyArchetype.Assault:   return Math.Max(0, assaultKillCoins);
                case EnemyArchetype.Archer:    return Math.Max(0, archerKillCoins);
                default:                       return 0;
            }
        }

        // レアリティごとの、装備の売却価格
        public int GetSellPrice(EquipmentRarity rarity)
        {
            switch (rarity)
            {
                case EquipmentRarity.Common:    return Math.Max(0, sellCommon);
                case EquipmentRarity.Rare:      return Math.Max(0, sellRare);
                case EquipmentRarity.Epic:      return Math.Max(0, sellEpic);
                case EquipmentRarity.Legendary: return Math.Max(0, sellLegendary);
                default:                        return 0;
            }
        }

        // 階のクリアで得るコイン = 基礎 + 階ごとの加算 × 階数 + （ボス階ならボーナス）
        public int GetFloorClearCoins(int floor, bool isBossFloor)
        {
            int total = Math.Max(0, floorClearBase)
                        + Math.Max(0, floorClearPerFloor) * Math.Max(0, floor)
                        + (isBossFloor ? Math.Max(0, bossFloorClearBonus) : 0);
            return Math.Max(0, total);
        }
    }
}