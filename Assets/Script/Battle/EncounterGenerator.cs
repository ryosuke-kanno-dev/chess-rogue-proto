using System;
using System.Collections.Generic;
using UnityEngine;

namespace Chebyss.Battle
{
    /// <summary>階ごとの敵生成の調整値。BattleBootstrapperのInspectorから編集する（暫定値）。</summary>
    [Serializable]
    public class EncounterGeneratorSettings
    {
        [Tooltip("この階数ごとにボス階になる。0以下ならボス階なし")]
        public int bossFloorInterval = 5;

        [Tooltip("最終階。間隔に関わらず必ずボス階（ラスボス）になり、このボスを倒すとランクリア")]
        public int finalFloor = 15;

        [Tooltip("最終階のボスのHPに掛ける倍率（階によるスケーリング後に適用）")]
        public float finalBossHpMultiplier = 1.5f;

        [Tooltip("最終階のボスの攻撃力に加える値")]
        public int finalBossAttackBonus = 2;

        public int baseScoutCount = 2;

        [Tooltip("この階数ごとにスカウトが1体増える")]
        public int scoutCountIncreaseEveryFloors = 2;

        public int maxScoutCount = 5;

        [Tooltip("通常階だけ。逃げる敵を1体追加する確率（0〜1）")]
        [Range(0f, 1f)]
        public float retreaterChance = 0.3f;

        public int retreaterHp = 4;
        public int retreaterAttack = 1;

        [Tooltip("1階進むごとのスカウトのHP増加量")]
        public int scoutHpPerFloor = 1;

        [Tooltip("1階進むごとのボスのHP増加量")]
        public int bossHpPerFloor = 2;

        [Tooltip("この階数ごとに、ボスとスカウトの攻撃力が増える。0以下なら増加なし")]
        public int attackIncreaseEveryFloors = 3;

        [Tooltip("攻撃力の増加量（逃げる敵は対象外）")]
        public int attackIncreaseAmount = 1;

        [Header("増援（戦闘開始後に敵陣へ出現するスカウト）")]
        [Tooltip("1階の増援の総数")]
        public int reinforcementBaseCount = 2;

        [Tooltip("この階数ごとに、増援の総数が+1される。0以下なら増えない")]
        public int reinforcementIncreaseEveryFloors = 3;

        [Tooltip("増援の総数の上限（通常階）")]
        public int reinforcementMaxCount = 8;

        [Tooltip("ボス階の増援の総数＝通常階の総数にこの割合を掛けて切り上げ（最低1）。通常階の総数が0なら0")]
        public float bossFloorReinforcementRatio = 0.5f;

        [Tooltip("最初の増援が出現するターン（BoardState.CurrentTurn。1回目のターン終了で1になる）")]
        public int reinforcementFirstTurn = 4;

        [Tooltip("増援の出現の間隔（ターン数）")]
        public int reinforcementIntervalTurns = 3;

        [Tooltip("この階以降は、1回の増援で2体が出現する。それ以前は1体")]
        public int reinforcementTwoPerWaveFromFloor = 8;

        [Tooltip("増援のウェーブ1回ごとの、HPの増加率。k回目（0始まり）のウェーブのHP = max(1, RoundToInt(スカウトのHP × (1 + この値 × k)))")]
        public float reinforcementHpGrowthPerWave = 0.2f;

        [Tooltip("増援のこのウェーブ数ごとに、攻撃力が増える。0以下なら増えない。k回目の攻撃力 = スカウトの攻撃力 + (k / この値) × 増加量")]
        public int reinforcementAttackIncreaseEveryWaves = 2;

        [Tooltip("増援の攻撃力の増加量")]
        public int reinforcementAttackIncreaseAmount = 1;

        [Tooltip("増援のこのウェーブ以降（1始まり）は、倒したときのドロップ品質に加算する。0以下なら加算なし")]
        public int reinforcementDropTierBonusFromWave = 3;

        [Tooltip("増援のドロップ品質への加算値（最大のドロップ品質は3）")]
        public int reinforcementDropTierBonus = 1;

        [Header("新しい敵の種類（初期のスカウト枠・増援の一部を置き換える）")]
        [Tooltip("突撃兵が出現する最初の階。0以下なら出現しない")]
        public int assaultFromFloor = 3;

        [Tooltip("弓兵が出現する最初の階。0以下なら出現しない")]
        public int archerFromFloor = 5;

        [Tooltip("初期のスカウト枠のうち、突撃兵に置き換える割合（切り上げ。スカウトは最低1体残る）")]
        public float assaultRatio = 0.25f;

        [Tooltip("初期のスカウト枠のうち、弓兵に置き換える割合（切り上げ。スカウトは最低1体残る）")]
        public float archerRatio = 0.25f;

        [Tooltip("突撃兵のHP＝スカウトのHP × この比率")]
        public float assaultHpRatio = 0.7f;

        [Tooltip("突撃兵の攻撃力＝スカウトの攻撃力 + この値")]
        public int assaultAttackBonus = 1;

        [Tooltip("弓兵のHP＝スカウトのHP × この比率")]
        public float archerHpRatio = 0.6f;

        [Tooltip("弓兵の攻撃力＝スカウトの攻撃力 + この値")]
        public int archerAttackBonus = 0;
    }

    /// <summary>
    /// 階ごとの敵の出現計画（EncounterPlan）を生成する。MonoBehaviourに依存しない。
    /// 乱数はSystem.Randomにseedを渡して使うため、同じ引数なら必ず同じ結果になる
    /// （装備画面での次の階の表示と、実際の戦闘で同じ計画を使うため）。
    /// </summary>
    public static class EncounterGenerator
    {
        public static EncounterPlan Generate(
            int floor,
            int boardWidth,
            int boardHeight,
            EncounterGeneratorSettings settings,
            int baseBossHp,
            int baseBossAttack,
            int baseScoutHp,
            int baseScoutAttack,
            bool allowRetreater,
            int seed,
            bool allowAssault = true,
            bool allowArcher = true)
        {
            settings ??= new EncounterGeneratorSettings();
            floor = Math.Max(1, floor);

            var rng = new System.Random(seed);

            bool isBossFloor = EnemyNames.IsBossFloor(floor, settings.bossFloorInterval, settings.finalFloor);

            int normalScoutCount = settings.baseScoutCount;
            if (settings.scoutCountIncreaseEveryFloors > 0)
                normalScoutCount += (floor - 1) / settings.scoutCountIncreaseEveryFloors;
            normalScoutCount = Math.Min(settings.maxScoutCount, normalScoutCount);

            int scoutCount = isBossFloor ? Math.Max(1, normalScoutCount - 1) : normalScoutCount;
            int scoutHp = baseScoutHp + (floor - 1) * settings.scoutHpPerFloor;

            // ボス・スカウトの攻撃力は階が進むと段階的に増える（逃げる敵は変更しない）
            int attackBonus = settings.attackIncreaseEveryFloors > 0
                ? ((floor - 1) / settings.attackIncreaseEveryFloors) * settings.attackIncreaseAmount
                : 0;

            // 配置：敵陣の最上段から順に使う。ボスは最上段中央に固定。
            var occupied = new HashSet<Vector2Int>();
            var pool = new List<Vector2Int>();
            int nextRow = boardHeight - 1;

            Vector2Int? TakeCell()
            {
                while (pool.Count == 0)
                {
                    if (nextRow < 0) return null; // 盤面が埋まった

                    for (int x = 0; x < boardWidth; x++)
                    {
                        var cell = new Vector2Int(x, nextRow);
                        if (!occupied.Contains(cell)) pool.Add(cell);
                    }
                    nextRow--;

                    // Fisher-Yatesシャッフル（seed付きのrngのみ使用）
                    for (int i = pool.Count - 1; i > 0; i--)
                    {
                        int j = rng.Next(i + 1);
                        (pool[i], pool[j]) = (pool[j], pool[i]);
                    }
                }

                var taken = pool[pool.Count - 1];
                pool.RemoveAt(pool.Count - 1);
                occupied.Add(taken);
                return taken;
            }

            var spawns = new List<EnemySpawn>();

            if (isBossFloor)
            {
                var bossPos = new Vector2Int(boardWidth / 2, boardHeight - 1);
                occupied.Add(bossPos);
                int bossHp = baseBossHp + (floor - 1) * settings.bossHpPerFloor;
                int bossAttack = baseBossAttack + attackBonus;

                // 最終階のラスボスは、スケーリング後のHPに倍率、攻撃力に加算を適用する
                if (floor == settings.finalFloor)
                {
                    bossHp = Mathf.RoundToInt(bossHp * settings.finalBossHpMultiplier);
                    bossAttack += settings.finalBossAttackBonus;
                }

                spawns.Add(new EnemySpawn(EnemyArchetype.Boss, bossPos, bossHp, bossAttack));
            }

            // 新しい種類（突撃兵・弓兵）は、スカウトの枠を置き換える。枠の数・配置（TakeCellの呼び出し順）は変えない
            int scoutAttack = baseScoutAttack + attackBonus;
            bool assaultEnabled = IsAssaultEnabled(settings, floor, allowAssault);
            bool archerEnabled = IsArcherEnabled(settings, floor, allowArcher);

            int assaultCount = 0;
            if (assaultEnabled)
                assaultCount = Math.Max(0, Math.Min(scoutCount - 1, Mathf.CeilToInt(scoutCount * settings.assaultRatio)));

            int archerCount = 0;
            if (archerEnabled)
                archerCount = Math.Max(0, Math.Min(scoutCount - 1 - assaultCount, Mathf.CeilToInt(scoutCount * settings.archerRatio)));

            int assaultHp = AssaultHp(settings, scoutHp);
            int assaultAttack = scoutAttack + settings.assaultAttackBonus;
            int archerHp = ArcherHp(settings, scoutHp);
            int archerAttack = scoutAttack + settings.archerAttackBonus;

            for (int i = 0; i < scoutCount; i++)
            {
                var cell = TakeCell();
                if (!cell.HasValue) break;

                // 先頭から弓兵、続いて突撃兵、残りはスカウト
                if (i < archerCount)
                    spawns.Add(new EnemySpawn(EnemyArchetype.Archer, cell.Value, archerHp, archerAttack));
                else if (i < archerCount + assaultCount)
                    spawns.Add(new EnemySpawn(EnemyArchetype.Assault, cell.Value, assaultHp, assaultAttack));
                else
                    spawns.Add(new EnemySpawn(EnemyArchetype.Scout, cell.Value, scoutHp, scoutAttack));
            }

            // 逃げる敵は通常階のみ。確率判定は常にrngを1回消費する（結果が引数だけで決まるように）
            if (!isBossFloor)
            {
                bool addRetreater = rng.NextDouble() < settings.retreaterChance;
                if (allowRetreater && addRetreater)
                {
                    var cell = TakeCell();
                    if (cell.HasValue)
                        spawns.Add(new EnemySpawn(EnemyArchetype.Retreater, cell.Value, settings.retreaterHp, settings.retreaterAttack));
                }
            }

            // 増援は、乱数（rng）を消費しない。初期の敵の構成・配置は、増援の有無に関わらず同じseedで変わらない
            var reinforcementWaves = BuildReinforcementWaves(
                floor, isBossFloor, settings, scoutHp, scoutAttack, assaultEnabled, archerEnabled);

            return new EncounterPlan(floor, spawns, reinforcementWaves);
        }

        private static bool IsAssaultEnabled(EncounterGeneratorSettings settings, int floor, bool allow)
        {
            return allow && settings.assaultFromFloor > 0 && floor >= settings.assaultFromFloor;
        }

        private static bool IsArcherEnabled(EncounterGeneratorSettings settings, int floor, bool allow)
        {
            return allow && settings.archerFromFloor > 0 && floor >= settings.archerFromFloor;
        }

        private static int AssaultHp(EncounterGeneratorSettings settings, int scoutHp)
        {
            return Math.Max(1, Mathf.RoundToInt(scoutHp * settings.assaultHpRatio));
        }

        private static int ArcherHp(EncounterGeneratorSettings settings, int scoutHp)
        {
            return Math.Max(1, Mathf.RoundToInt(scoutHp * settings.archerHpRatio));
        }

        // 増援の計画。総数を求め、1回あたりの体数ずつウェーブに分ける（最後のウェーブは端数）。
        // 体の種類は、全ウェーブをまたいだ通し番号u（0始まり）で決まる：u%4==3なら弓兵、u%4==1なら突撃兵（有効なとき）、それ以外はスカウト。
        // HP・攻撃力は、その種類の基礎値（スカウトの値に、突撃兵・弓兵の比率・加算を反映したもの）に、ウェーブの段階制を適用する。
        private static List<ReinforcementWave> BuildReinforcementWaves(
            int floor, bool isBossFloor, EncounterGeneratorSettings settings, int scoutHp, int scoutAttack,
            bool assaultEnabled, bool archerEnabled)
        {
            var waves = new List<ReinforcementWave>();

            int normalTotal = settings.reinforcementBaseCount;
            if (settings.reinforcementIncreaseEveryFloors > 0)
                normalTotal += (floor - 1) / settings.reinforcementIncreaseEveryFloors;
            normalTotal = Math.Max(0, Math.Min(settings.reinforcementMaxCount, normalTotal));

            int total = normalTotal;
            if (isBossFloor)
            {
                total = normalTotal > 0
                    ? Math.Max(1, Mathf.CeilToInt(normalTotal * settings.bossFloorReinforcementRatio))
                    : 0;
            }
            if (total <= 0) return waves;

            int perWave = floor >= settings.reinforcementTwoPerWaveFromFloor ? 2 : 1;
            int remaining = total;
            int index = 0;
            int unit = 0; // 全ウェーブをまたいだ通し番号

            int assaultBaseHp = AssaultHp(settings, scoutHp);
            int assaultBaseAttack = scoutAttack + settings.assaultAttackBonus;
            int archerBaseHp = ArcherHp(settings, scoutHp);
            int archerBaseAttack = scoutAttack + settings.archerAttackBonus;

            while (remaining > 0)
            {
                int count = Math.Min(perWave, remaining);

                // 後のウェーブほど強くなる（同じウェーブの同じ種類の体は同じ値）。乱数は使わない
                float hpMultiplier = 1f + settings.reinforcementHpGrowthPerWave * index;

                int attackStep = 0;
                if (settings.reinforcementAttackIncreaseEveryWaves > 0)
                    attackStep = (index / settings.reinforcementAttackIncreaseEveryWaves) * settings.reinforcementAttackIncreaseAmount;

                int waveDropBonus = settings.reinforcementDropTierBonusFromWave > 0 &&
                                    index + 1 >= settings.reinforcementDropTierBonusFromWave
                    ? settings.reinforcementDropTierBonus
                    : 0;

                var entries = new List<ReinforcementEntry>(count);
                for (int i = 0; i < count; i++)
                {
                    EnemyArchetype archetype;
                    int baseHp;
                    int baseAttack;

                    if (unit % 4 == 3 && archerEnabled)
                    {
                        archetype = EnemyArchetype.Archer;
                        baseHp = archerBaseHp;
                        baseAttack = archerBaseAttack;
                    }
                    else if (unit % 4 == 1 && assaultEnabled)
                    {
                        archetype = EnemyArchetype.Assault;
                        baseHp = assaultBaseHp;
                        baseAttack = assaultBaseAttack;
                    }
                    else
                    {
                        archetype = EnemyArchetype.Scout;
                        baseHp = scoutHp;
                        baseAttack = scoutAttack;
                    }

                    int hp = Math.Max(1, Mathf.RoundToInt(baseHp * hpMultiplier));
                    entries.Add(new ReinforcementEntry(archetype, hp, baseAttack + attackStep, waveDropBonus));
                    unit++;
                }

                int spawnTurn = settings.reinforcementFirstTurn + index * settings.reinforcementIntervalTurns;
                waves.Add(new ReinforcementWave(spawnTurn, entries));

                remaining -= count;
                index++;
            }

            return waves;
        }
    }
}
