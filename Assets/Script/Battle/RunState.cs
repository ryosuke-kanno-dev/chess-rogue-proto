using System.Collections.Generic;
using System.Collections.ObjectModel;
using UnityEngine;

namespace Chebyss.Battle
{
    /// <summary>
    /// シーン再読み込み（階の切り替え）をまたいで維持する、ラン全体の状態。
    /// 未装備の所持品・コイン・駒の名簿（装備スロット・経験値・倒れているか・前回の配置）・現在の階・次の階の敵計画を保持する。
    /// 装備スロットの変更は必ずこのクラスのメソッド経由で行う（所持品との整合性を保つため）。
    /// 駒は1体ごとにRosterPiece（rosterId）で管理する。
    /// </summary>
    public static class RunState
    {
        public const int SlotsPerPiece = 3;
        public const int MaxSenseLevel = 3;
        public const int MaxDeploymentSlots = 8;
        public const int MaxRosterSize = 10;

        public static PlayerInventory Inventory { get; private set; }
        public static int CurrentFloor { get; set; }
        public static EncounterPlan NextEncounter { get; set; }

        // ラン全体で固定の乱数シード（階ごとの敵生成に使う）。Reset()のたびに新しく決まる。
        public static int RunSeed { get; private set; }

        // 所持しているコイン（通貨）。0未満にならない。
        public static int Coins { get; private set; }

        // ラン結果画面用の統計
        public static int FloorsCleared { get; private set; }
        public static int EnemiesDefeated { get; private set; }
        public static int ItemsCollected { get; private set; }
        public static int PiecesLost { get; private set; }

        // ランの経過時間（秒）。結果画面が開いている間は進めない（RunHudUIが加算する）
        public static float ElapsedSeconds { get; private set; }

        // 経過時間を加える。1フレームで加えるのは最大1秒（シーン読み込みなどで時間が飛ばないようにする）
        public static void AddElapsedSeconds(float deltaSeconds)
        {
            if (!(deltaSeconds > 0f)) return;
            ElapsedSeconds += Mathf.Min(deltaSeconds, 1f);
        }

        // スキルポイントと取得済みスキル
        public static int SkillPoints { get; private set; }
        public static IReadOnlyCollection<string> OwnedSkills => ownedSkills;

        // 駒の名簿（死亡中の駒を含む。名簿の順）
        private static readonly List<RosterPiece> roster = new List<RosterPiece>();
        private static int nextRosterId = 1;

        public static IReadOnlyList<RosterPiece> Roster => roster;

        // 現在の階の市場の品揃え（MarketServiceが作る。Reset()でnullに戻る）
        public static MarketState Market { get; private set; }

        public static void SetMarket(MarketState market)
        {
            Market = market;
        }

        // InitializeRosterが呼ばれたか（Reset()でfalseに戻る）
        public static bool RosterInitialized { get; private set; }

        // 出撃枠（名簿の駒のうち、バトルに出せる体数）。InitializeDeploymentが呼ばれるまでは0。
        public static int DeploymentSlots { get; private set; }

        // InitializeDeploymentが呼ばれたか（Reset()でfalseに戻る）
        public static bool DeploymentInitialized { get; private set; }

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
            DeploymentSlots = 0;
            DeploymentInitialized = false;
            Market = null;

            CurrentFloor = 1;
            NextEncounter = null;
            RunSeed = new System.Random().Next();

            Coins = 0;

            FloorsCleared = 0;
            EnemiesDefeated = 0;
            ItemsCollected = 0;
            PiecesLost = 0;
            ElapsedSeconds = 0f;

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

        // ---- コイン ----

        // コインを増減する（負の値で減る）。0未満にはならない。
        public static void AddCoins(int amount)
        {
            Coins = Mathf.Max(0, Coins + amount);
        }

        // amountが0より大きく、所持コイン以下のときだけ消費してtrue。
        public static bool TrySpendCoins(int amount)
        {
            if (amount <= 0) return false;
            if (Coins < amount) return false;

            Coins -= amount;
            return true;
        }

        // 所持品（未装備）のitemを、priceで売却する。所持品から取り除き、priceぶんコインが増える。
        // 所持品にない物（装備中の物を含む）・null・負の価格は、何も変えずfalse。
        public static bool TrySellItem(EquipmentInstance item, int price)
        {
            if (item == null) return false;
            if (price < 0) return false;
            if (!Inventory.Contains(item)) return false;

            Inventory.Remove(item);
            AddCoins(price);
            return true;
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
                    if (roster.Count >= MaxRosterSize)
                    {
                        Debug.LogWarning($"[RunState] 名簿の上限（{MaxRosterSize}体）を超える分は無視します。");
                        break;
                    }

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
            if (roster.Count >= MaxRosterSize) return null; // 名簿の上限

            if (!IsRosterType(type))
            {
                Debug.LogWarning($"[RunState] 名簿に入れられない駒種です（{type}）。");
                return null;
            }

            var piece = new RosterPiece(nextRosterId++, type);

            // 出撃枠に空きがあれば出撃、なければ控え
            if (DeploymentInitialized && DeployedCount < DeploymentSlots) piece.isDeployed = true;

            roster.Add(piece);
            return piece;
        }

        // ---- 出撃枠 ----

        // 出撃枠を設定し、名簿の順に、生存している駒を枠が埋まるまで出撃にする（それ以外は控え）。
        public static void InitializeDeployment(int slots)
        {
            DeploymentSlots = Mathf.Clamp(slots, 1, MaxDeploymentSlots);
            DeploymentInitialized = true;

            foreach (var piece in roster) piece.isDeployed = false;

            int deployed = 0;
            foreach (var piece in roster)
            {
                if (deployed >= DeploymentSlots) break;
                if (piece.isDead) continue;

                piece.isDeployed = true;
                deployed++;
            }
        }

        // 出撃枠を増やす（上限はMaxDeploymentSlots）。枠が増えても、自動では出撃にしない。
        public static void AddDeploymentSlots(int amount)
        {
            if (amount <= 0) return;

            DeploymentSlots = Mathf.Min(MaxDeploymentSlots, DeploymentSlots + amount);
        }

        // 出撃中の、生存している駒の数
        public static int DeployedCount
        {
            get
            {
                int count = 0;
                foreach (var piece in roster)
                    if (piece.isDeployed && !piece.isDead) count++;
                return count;
            }
        }

        // 生存している駒の数
        public static int LivingCount
        {
            get
            {
                int count = 0;
                foreach (var piece in roster)
                    if (!piece.isDead) count++;
                return count;
            }
        }

        public static bool IsDeployed(int rosterId)
        {
            return TryGetRosterPiece(rosterId, out var piece) && piece.isDeployed && !piece.isDead;
        }

        // 出撃⇔控えを切り替える。出撃にできるのは、生存していて控えの駒で、枠に空きがあるときだけ。
        // 控えにできるのは、出撃中で、出撃中の駒が2体以上いるときだけ（最後の1体は控えにできない）。
        public static bool TrySetDeployed(int rosterId, bool deployed)
        {
            if (!TryGetRosterPiece(rosterId, out var piece)) return false;

            if (deployed)
            {
                if (piece.isDead) return false;
                if (piece.isDeployed) return false;
                if (DeployedCount >= DeploymentSlots) return false;

                piece.isDeployed = true;
                return true;
            }

            if (!piece.isDeployed || piece.isDead) return false;
            if (DeployedCount < 2) return false;

            piece.isDeployed = false;
            return true;
        }

        // バトルを始められるか。出撃中の駒が1体以上いる（生存している駒がいない場合は、出撃の対象がないため可）。
        public static bool CanStartBattle => DeployedCount >= 1 || LivingCount == 0;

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
            piece.isDeployed = false; // 枠が空く
        }

        // 墓地の駒を、所持品の装備1つを消費して蘇生する。蘇生した駒の装備スロットは空のまま。
        public static bool TryRevive(int rosterId, EquipmentInstance sacrifice)
        {
            if (!TryGetRosterPiece(rosterId, out var piece)) return false;
            if (!piece.isDead) return false;
            if (sacrifice == null || !Inventory.Contains(sacrifice)) return false;

            Inventory.Remove(sacrifice); // 消費（所持品へ戻さない）
            piece.isDead = false;

            // 枠に空きがあれば出撃、なければ控え（蘇生はされている）
            piece.isDeployed = DeployedCount < DeploymentSlots;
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