using System.Collections.Generic;
using UnityEngine;

namespace Chebyss.Battle
{
    /// <summary>敵1体分の出現データ。</summary>
    public readonly struct EnemySpawn
    {
        public readonly EnemyArchetype archetype;
        public readonly Vector2Int position;
        public readonly int hp;
        public readonly int attack;

        public EnemySpawn(EnemyArchetype archetype, Vector2Int position, int hp, int attack)
        {
            this.archetype = archetype;
            this.position = position;
            this.hp = hp;
            this.attack = attack;
        }
    }

    /// <summary>増援1体分のデータ。</summary>
    public readonly struct ReinforcementEntry
    {
        public readonly EnemyArchetype archetype;
        public readonly int hp;
        public readonly int attack;

        // このウェーブの体を倒したときの、ドロップ品質への加算（後のウェーブほど良くなる）
        public readonly int dropTierBonus;

        public ReinforcementEntry(EnemyArchetype archetype, int hp, int attack, int dropTierBonus = 0)
        {
            this.archetype = archetype;
            this.hp = hp;
            this.attack = attack;
            this.dropTierBonus = dropTierBonus;
        }
    }

    /// <summary>増援の1回分。spawnTurn（BoardState.CurrentTurn）に、entriesの体が敵陣に出現する。</summary>
    public class ReinforcementWave
    {
        public readonly int spawnTurn;
        public readonly IReadOnlyList<ReinforcementEntry> entries;

        public ReinforcementWave(int spawnTurn, IReadOnlyList<ReinforcementEntry> entries)
        {
            this.spawnTurn = spawnTurn;
            this.entries = entries ?? new List<ReinforcementEntry>();
        }
    }

    /// <summary>
    /// 1フロア分の敵の出現計画。戦闘開始時にBattleBootstrapperがこれに従って敵を配置し、
    /// 装備画面は「次の階」の情報開示（感知レベル）の元データとして参照する。
    /// </summary>
    public class EncounterPlan
    {
        public readonly int floorNumber;
        public readonly IReadOnlyList<EnemySpawn> enemies;

        // 戦闘開始後に、敵陣へ出現する増援（無ければ空）。enemies（初期の敵）には含まれない。
        public readonly IReadOnlyList<ReinforcementWave> reinforcementWaves;

        public EncounterPlan(int floorNumber, IReadOnlyList<EnemySpawn> enemies,
            IReadOnlyList<ReinforcementWave> reinforcementWaves = null)
        {
            this.floorNumber = floorNumber;
            this.enemies = enemies ?? new List<EnemySpawn>();
            this.reinforcementWaves = reinforcementWaves ?? new List<ReinforcementWave>();
        }
    }
}
