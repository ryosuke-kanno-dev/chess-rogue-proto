using System.Collections.Generic;
using System.Collections.ObjectModel;
using UnityEngine;

namespace Chebyss.Battle
{
    /// <summary>
    /// シーン再読み込み（階の切り替え）をまたいで維持する、ラン全体の状態。
    /// 未装備の所持品・駒の名簿（装備スロット・経験値・倒れているか・前回の配置）・現在の階・次の階の敵計画を保持する。
    /// 装備スロットの変更は必ずこのクラスのメソッド経由で行う（所持品との整合性を保つため）。
    /// 駒は1体ごとにRosterPiece（rosterId）で管理する。
    /// </summary>
    public static class RunState
    {
        public const int SlotsPerPiece = 3;
        public const int MaxSenseLevel = 3;

        public static PlayerInventory Inventory { get; private set; }
        public static int CurrentFloor { get; set; }
        public static EncounterPlan NextEncounter { get; set; }

        // ラン全体で固定の乱数シード（階ごとの敵生成に使う）。Reset()のたびに新しく決まる。
        public static int RunSeed { get; private set; }

        // ラン結果画面用の統計
        public static int FloorsCleared { get; private set; }
        public static int EnemiesDefeated { get; private set; }
        public static int ItemsCollected { get; private set; }
        public static int PiecesLost { get; private set; }

        // スキルポイントと取得済みスキル
        public static int SkillPoints { get; private set; }
        public static IReadOnlyCollection<string> OwnedSkills => ownedSkills;

        // 駒の名簿（死亡中の駒を含む。名簿の順）
        private static readonly List<RosterPiece> roster = new List<RosterPiece>();
        private static int nextRosterId = 1;

        public static IReadOnlyList<RosterPiece> Roster => roster;

        // InitializeRosterが呼ばれたか（Reset()でfalseに戻る）
        public static bool RosterInitialized { get; private set; }

        // キングのスキル（ラン全体で持ち越す）
        private static readonly HashSet<string> ownedSkills = new HashSet<string>();

        static RunState()
        {
            Reset();
        }

        // Domain Reload無効の設定でも、再生開始のたびに前回のラン状態が残らないようにする
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlayStart()
        {
            Reset();
        }

        public static void Reset()
        {
            Inventory = new PlayerInventory();
            roster.Clear();
            nextRosterId = 1;
            RosterInitialized = false;

            CurrentFloor = 1;
            NextEncounter = null;
            RunSeed = new System.Random().Next();

            FloorsCleared = 0;
            EnemiesDefeated = 0;
            ItemsCollected = 0;
            PiecesLost = 0;

            SkillPoints = 0;
            ownedSkills.Clear();
        }

        // 1階の勝利を記録する（バトルごとに1回だけ呼ぶ）
        public static void RecordVictory(int enemiesDefeated, int itemsCollected, int piecesLost)
        {
            FloorsCleared++;
            EnemiesDefeated += enemiesDefeated;
            ItemsCollected += itemsCollected;
            PiecesLost += piecesLost;
        }

        // ---- 名簿 ----

        private static bool IsRosterType(PieceType type)
        {
            return type == PieceType.Knight || type == PieceType.Rook ||
                   type == PieceType.Bishop || type == PieceType.Pawn ||
                   type == PieceType.Queen;
        }

        // 名簿を作り直す（IDは1から振り直す）。対象はKnight・Rook・Bishop・Pawn・Queenのみ。それ以外の種類は無視する。
        public static void InitializeRoster(IEnumerable<PieceType> types)
        {
            roster.Clear();
            nextRosterId = 1;

            if (types != null)
            {
                foreach (var type in types)
                {
                    if (!IsRosterType(type))
                    {
                        Debug.LogWarning($"[RunState] 名簿に入れられない駒種です（{type}）。無視します。");
                        continue;
                    }

                    roster.Add(new RosterPiece(nextRosterId++, type));
                }
            }

            RosterInitialized = true;
        }

        // 名簿に駒を1体追加する。対象外の種類ならnull。
        public static RosterPiece AddToRoster(PieceType type)
        {
            if (!IsRosterType(type))
            {
                Debug.LogWarning($"[RunState] 名簿に入れられない駒種です（{type}）。");
                return null;
            }

            var piece = new RosterPiece(nextRosterId++, type);
            roster.Add(piece);
            return piece;
        }

        public static bool TryGetRosterPiece(int id, out RosterPiece piece)
        {
            foreach (var candidate in roster)
            {
                if (candidate.id == id)
                {
                    piece = candidate;
                    return true;
                }
            }

            piece = null;
            return false;
        }

        // 駒の経験値とランクを記録する（xpは0以上、rankは1〜2に丸める）
        public static void SetPieceGrowth(int rosterId, int xp, int rank)
        {
            if (!TryGetRosterPiece(rosterId, out var piece)) return;

            piece.xp = Mathf.Max(0, xp);
            piece.rank = Mathf.Clamp(rank, 1, 2);
        }

        // 前回のバトルの配置（rosterId→マス）で、記憶を置き換える
        public static void SavePlacement(IEnumerable<KeyValuePair<int, Vector2Int>> placement)
        {
            foreach (var piece in roster) piece.lastPlacement = null;
            if (placement == null) return;

            foreach (var kvp in placement)
            {
                if (TryGetRosterPiece(kvp.Key, out var piece))
                    piece.lastPlacement = kvp.Value;
            }
        }

        public static bool TryGetLastPlacement(int rosterId, out Vector2Int pos)
        {
            if (TryGetRosterPiece(rosterId, out var piece) && piece.lastPlacement.HasValue)
            {
                pos = piece.lastPlacement.Value;
                return true;
            }

            pos = default;
            return false;
        }

        // ---- キングのスキル ----

        public static void AddSkillPoints(int amount)
        {
            SkillPoints = Mathf.Max(0, SkillPoints + amount);
        }

        public static bool HasSkill(string id) => id != null && ownedSkills.Contains(id);

        // 未取得で、前提が全て取得済みで、スキルポイントが足りる
        public static bool CanAcquireSkill(string id)
        {
            if (!KingSkillCatalog.TryGet(id, out var skill)) return false;
            if (ownedSkills.Contains(id)) return false;
            if (SkillPoints < skill.cost) return false;

            foreach (var prerequisite in skill.prerequisites)
            {
                if (!ownedSkills.Contains(prerequisite)) return false;
            }
            return true;
        }

        public static bool TryAcquireSkill(string id)
        {
            if (!CanAcquireSkill(id)) return false;

            KingSkillCatalog.TryGet(id, out var skill);
            SkillPoints -= skill.cost;
            ownedSkills.Add(id);
            return true;
        }

        // ---- スキルから導出される値 ----

        public static int GetSenseSkillLevel()
        {
            if (HasSkill("sense_3")) return 3;
            if (HasSkill("sense_2")) return 2;
            if (HasSkill("sense_1")) return 1;
            return 0;
        }

        public static int GetAppraisalSkillLevel()
        {
            if (HasSkill("appraise_2")) return 2;
            if (HasSkill("appraise_1")) return 1;
            return 0;
        }

        public static int GetSkillAttackBonus() => (HasSkill("atk_1") ? 1 : 0) + (HasSkill("atk_2") ? 1 : 0);

        public static int GetSkillPieceHpBonus() => ((HasSkill("hp_1") ? 1 : 0) + (HasSkill("hp_2") ? 1 : 0)) * 3;

        public static int GetSkillKingHpBonus() => ((HasSkill("kinghp_1") ? 1 : 0) + (HasSkill("kinghp_2") ? 1 : 0)) * 5;

        public static bool HasPickupDoubleBoostSkill() => HasSkill("bonus_1");

        public static int GetSkillDropQualityBonus() => HasSkill("quality_1") ? 1 : 0;

        // ---- 駒の墓地・蘇生・装備 ----

        public static bool IsPieceDead(int rosterId)
        {
            return TryGetRosterPiece(rosterId, out var piece) && piece.isDead;
        }

        // 駒を墓地へ送る。そのスロットの装備は全て所持品へ戻る。
        // 名簿に無い、または既に墓地にいる場合は何もしない。
        public static void MarkPieceDead(int rosterId)
        {
            if (!TryGetRosterPiece(rosterId, out var piece)) return;
            if (piece.isDead) return;

            for (int i = 0; i < piece.slots.Length; i++)
            {
                if (piece.slots[i] == null) continue;
                Inventory.Add(piece.slots[i]);
                piece.slots[i] = null;
            }

            piece.isDead = true;
        }

        // 墓地の駒を、所持品の装備1つを消費して蘇生する。蘇生した駒の装備スロットは空のまま。
        public static bool TryRevive(int rosterId, EquipmentInstance sacrifice)
        {
            if (!TryGetRosterPiece(rosterId, out var piece)) return false;
            if (!piece.isDead) return false;
            if (sacrifice == null || !Inventory.Contains(sacrifice)) return false;

            Inventory.Remove(sacrifice); // 消費（所持品へ戻さない）
            piece.isDead = false;
            return true;
        }

        public static IReadOnlyList<EquipmentInstance> GetEquipped(int rosterId)
        {
            if (!TryGetRosterPiece(rosterId, out var piece))
                return new ReadOnlyCollection<EquipmentInstance>(new EquipmentInstance[0]);

            return new ReadOnlyCollection<EquipmentInstance>(piece.slots);
        }

        // 所持品のitemだけを装備できる。スロットが埋まっていた場合は入れ替え（元の装備は所持品へ戻る）。
        public static bool TryEquip(int rosterId, int slotIndex, EquipmentInstance item)
        {
            if (!TryGetRosterPiece(rosterId, out var piece)) return false;
            if (piece.isDead) return false;
            if (slotIndex < 0 || slotIndex >= piece.slots.Length) return false;
            if (item == null || !Inventory.Contains(item)) return false;

            var previous = piece.slots[slotIndex];

            Inventory.Remove(item);
            piece.slots[slotIndex] = item;

            if (previous != null) Inventory.Add(previous);
            return true;
        }

        // 外した装備は所持品へ戻る。空きスロットならfalse。
        public static bool Unequip(int rosterId, int slotIndex)
        {
            if (!TryGetRosterPiece(rosterId, out var piece)) return false;
            if (piece.isDead) return false;
            if (slotIndex < 0 || slotIndex >= piece.slots.Length) return false;

            var item = piece.slots[slotIndex];
            if (item == null) return false;

            piece.slots[slotIndex] = null;
            Inventory.Add(item);
            return true;
        }
    }
}
