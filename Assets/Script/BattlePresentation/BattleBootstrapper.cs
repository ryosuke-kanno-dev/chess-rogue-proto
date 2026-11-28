using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using Chebyss.Battle;

public class BattleBootstrapper : MonoBehaviour
{
    [Header("盤面設定")]
    [SerializeField] private int boardWidth = 8;
    [SerializeField] private int boardHeight = 8;
    [SerializeField] private Vector2Int kingStartPosition = new Vector2Int(4, 0);
    [SerializeField] private int deploymentZoneHeight = 3;
    [SerializeField] private int kingHp = 20;

    [Header("プレイヤー駒パターン（SOアセットを割り当てる）")]
    [SerializeField] private KnightMovementPatternSO knightPattern;
    [SerializeField] private RookMovementPatternSO rookPattern;
    [SerializeField] private BishopMovementPatternSO bishopPattern;
    [SerializeField] private PawnMovementPatternSO pawnPattern;
    [SerializeField] private QueenMovementPatternSO queenPattern;

    [Header("駒プレハブ（Assets/Prefabs/Piece/）")]
    [SerializeField] private GameObject knightPrefab; // Knight_Prefab
    [SerializeField] private GameObject rookPrefab;   // Rook_Prefab
    [SerializeField] private GameObject bishopPrefab; // Bishop_Prefab
    [SerializeField] private GameObject kingPrefab;   // King_Prefab
    [SerializeField] private GameObject bossPrefab;   // King_Prefab（ボスの仮の見た目として流用。駒としてのKingとは別インスタンス）
    [SerializeField] private GameObject pawnPrefab;   // Pawn_Prefab（スカウトの仮の見た目として流用）
    [SerializeField] private GameObject queenPrefab;  // Queen_Prefab
    [SerializeField] private GameObject playerPawnPrefab; // Pawn_Prefab（プレイヤー側のポーン本体として使用）

    [Header("ラン開始時の名簿")]
    [Tooltip("ラン開始時の名簿。Knight・Rook・Bishop・Pawn・Queenのみ。最終形はクイーンのみ")]
    [SerializeField] private PieceType[] startingRoster = { PieceType.Queen };

    [Header("市場")]
    [SerializeField] private MarketSettings marketSettings = new MarketSettings();

    [Header("出撃枠")]
    [Tooltip("ラン開始時の出撃枠（名簿の駒のうち、バトルに出せる体数。キングは含まない）。名簿の駒の数以上にすると、全員が出撃する")]
    [SerializeField] private int startingDeploymentSlots = 3;
    [Tooltip("ボス階をクリアするごとに増える出撃枠")]
    [SerializeField] private int deploymentSlotsPerBossFloor = 1;

    [Header("配置フェーズの待機位置（盤面外の仮置き場）")]
    [Tooltip("生成する名簿の駒のi番目（生存中の駒の、名簿の順）の待機位置 = Origin + Spacing × i")]
    [SerializeField] private Vector3 stagingOrigin = new Vector3(-5.5f, 0.25f, -2.5f);
    [SerializeField] private Vector3 stagingSpacing = new Vector3(0f, 0f, 1f);

    [Header("参照")]
    [SerializeField] private BoardGenerator boardGenerator;
    [SerializeField] private EnemyIntentDisplay intentDisplay;

    [Header("状態異常の表示（駒の頭上のSTUN/SLOWラベル）")]
    [SerializeField] private StatusIndicatorSettings statusIndicatorSettings = new StatusIndicatorSettings();

    [Header("危険マスの表示（斜線）")]
    [SerializeField] private EnemyThreatSettings threatSettings = new EnemyThreatSettings();

    [Header("ポーンの経験値・進化（仮数値。Phase2/3の数値スケール統一時に本調整する）")]
    [SerializeField] private PawnGrowthRules pawnGrowthRules = new PawnGrowthRules();

    [Header("敵パターン（SOアセットを割り当てる）")]
    [SerializeField] private StraightAdvanceMovementPatternSO bossPattern;
    [SerializeField] private ChaseNearestMovementPatternSO scoutPattern;
    [SerializeField] private RetreatMovementPatternSO retreaterPattern;
    [SerializeField] private AssaultMovementPatternSO assaultPattern;
    [SerializeField] private ArcherMovementPatternSO archerPattern;

    [Header("敵の見た目（味方の白い駒と見分けやすくするための色分け）")]
    [SerializeField] private Color enemyTintColor = new Color(0.55f, 0.15f, 0.15f);
    [SerializeField] private Color retreaterTintColor = new Color(1f, 0.85f, 0.3f);
    [SerializeField] private Color assaultTintColor = new Color(0.9f, 0.4f, 0.15f);
    [SerializeField] private Color archerTintColor = new Color(0.6f, 0.3f, 0.75f);

    [Header("階ごとの敵生成（暫定）")]
    [SerializeField] private EncounterGeneratorSettings encounterSettings = new EncounterGeneratorSettings();

    [Header("コイン・売却")]
    [SerializeField] private EconomySettings economySettings = new EconomySettings();

    [Header("敵の初期配置（プロトタイプ用の固定データ。フロア/呪縛レベル未実装のための仮対応）")]
    // 未使用（EncounterGeneratorが配置を決める）
    [SerializeField] private Vector2Int bossStartPosition = new Vector2Int(4, 7);
    // 未使用（EncounterGeneratorが配置を決める）
    [SerializeField] private Vector2Int[] scoutStartPositions =
        { new Vector2Int(2, 7), new Vector2Int(6, 7) };
    [SerializeField] private int bossHp = 30;
    [SerializeField] private int bossAttack = 6;
    [SerializeField] private int scoutHp = 8;
    [SerializeField] private int scoutAttack = 3;

    [Header("装備画面のUI")]
    [SerializeField] private TMP_FontAsset uiFontAsset;

    [Header("感知レベル（-1 = 装備から算出 / 0〜3 = 確認用にそのレベルへ固定）")]
    [Range(-1, 3)]
    [SerializeField] private int senseLevelOverride = -1;

    [Header("スキルツリー（確認用）")]
    [Range(-1, 2)]
    [Tooltip("-1 = スキルから算出 / 0〜2 = 確認用にそのレベルへ固定")]
    [SerializeField] private int appraisalLevelOverride = -1;
    [Tooltip("ラン開始時（1階）に、スキルポイントを追加する確認用の値")]
    [SerializeField] private int debugBonusSkillPoints = 0;

    [Header("標準配置（最初のバトルと、記憶のない駒の配置）")]
    [SerializeField] private Vector2Int pawnStandardPosition = new Vector2Int(4, 2);
    [SerializeField] private Vector2Int knightStandardPosition = new Vector2Int(2, 1);
    [SerializeField] private Vector2Int bishopStandardPosition = new Vector2Int(3, 1);
    [SerializeField] private Vector2Int rookStandardPosition = new Vector2Int(5, 1);
    [SerializeField] private Vector2Int queenStandardPosition = new Vector2Int(4, 1);

    [Header("プレイヤー駒の基礎ステータス（新スケール）")]
    [SerializeField] private int pawnHp = 10;
    [SerializeField] private int pawnAttack = 3;
    [SerializeField] private int knightHp = 12;
    [SerializeField] private int knightAttack = 4;
    [SerializeField] private int rookHp = 14;
    [SerializeField] private int rookAttack = 4;
    [SerializeField] private int bishopHp = 10;
    [SerializeField] private int bishopAttack = 3;
    [SerializeField] private int queenHp = 16;
    [SerializeField] private int queenAttack = 5;

    // 駒種ごとの生成情報（プレハブ・待機位置・基礎HP・基礎攻撃力）
    private struct PlayerPieceSpec
    {
        public PieceType type;
        public GameObject prefab;
        public int hp;
        public int attack;
    }

    private readonly List<GameObject> playerPieceInstances = new();

    private EncounterPlan currentEncounter;

    // 駒種ごとのルール・パターンの対応表（配置プレビューとバトルの両方で使う）
    private Dictionary<PieceType, IMovementAttackRule> playerRules;
    private Dictionary<PieceType, PieceMovementPatternSO> playerPatterns;

    // 名簿の駒種ごとのスナップショット（配置プレビューが、未配置の駒の情報として使う）
    private readonly Dictionary<int, PieceSnapshot> rosterSnapshots = new();

    private PlacementRangePreview rangePreview;
    private PlacementInputController placementInput;

    // 名簿の駒種ごとのPlacementDraggable（クリック配置が配置先の駒を引くために使う）
    private readonly Dictionary<int, PlacementDraggable> draggablesByInstanceId = new();
    private bool victoryCommitted;

    // バトル開始時のrank（instanceIdごと。進化の検出に使う）
    private readonly Dictionary<int, int> rankAtBattleStart = new();

    // 名簿に入れた駒のinstanceIdとrosterIdの対応（バトル後に「倒れた駒」を判定するために保持する）
    private readonly List<(int instanceId, int rosterId)> rosterEntries = new();
    private readonly List<int> rosterInstanceIds = new();

    public BoardState Board { get; private set; }
    public PlacementController Placement { get; private set; }
    public BattleTurnController TurnController { get; private set; }
    public PlayerInventory Inventory { get; private set; }
    public LoadoutPanelUI Loadout { get; private set; }
    public RunEndPanelUI RunEnd { get; private set; }
    public SkillTreePanelUI SkillTree { get; private set; }
    public MarketPanelUI Market { get; private set; }

    // 市場の設定・品揃え（装備画面の市場が参照する）
    public MarketSettings MarketConfig => marketSettings;
    public MarketState EnsureMarket() => MarketService.EnsureStock(marketSettings, RunState.CurrentFloor, RunState.RunSeed);
    public bool TryRerollMarket() => MarketService.TryReroll(marketSettings, RunState.RunSeed);
    public int GetMarketRerollCost() => MarketService.GetRerollCost(marketSettings);

    // 直近の勝利で得たスキルポイント（装備画面が表示する）
    public int LastSkillPointsGained { get; private set; }

    // 直近の勝利で増えた出撃枠（ボス階のクリアのとき。装備画面が表示する）
    public int LastDeploymentSlotsGained { get; private set; }

    // 直近の勝利で得たコイン（敵の撃破＋階のクリア。装備画面が表示する）
    public int LastCoinsGained { get; private set; }

    // 戦闘中の表示用のコイン。勝利の確定前は、このバトルの撃破で得た分を足す（敵を倒すたびに増えて見える）。
    public int DisplayCoins =>
        RunState.Coins + (!victoryCommitted && TurnController != null ? TurnController.CoinsEarned : 0);

    // 配置フェーズ中はtrue、StartBattlePhaseの後はfalse
    public bool IsPlacementPhase { get; private set; } = true;

    public PlacementInputController PlacementInput => placementInput;
    public KeyboardCursorController KeyboardCursor { get; private set; }

    // 名簿の駒のinstanceId（生成した順。墓地の駒は含まれない）
    public IReadOnlyList<int> RosterInstanceIds => rosterInstanceIds;

    // 名簿の駒のPlacementDraggable（配置フェーズ中のみ有効）
    public bool TryGetDraggable(int instanceId, out PlacementDraggable draggable)
    {
        return draggablesByInstanceId.TryGetValue(instanceId, out draggable) && draggable != null;
    }

    // instanceIdから、名簿の駒（RosterPiece）を引く
    public bool TryGetRosterPiece(int instanceId, out RosterPiece piece)
    {
        foreach (var entry in rosterEntries)
        {
            if (entry.instanceId == instanceId) return RunState.TryGetRosterPiece(entry.rosterId, out piece);
        }

        piece = null;
        return false;
    }

    // 名簿の駒の表示名（同じ種類が複数いれば番号付き）
    public string GetRosterDisplayName(int instanceId)
    {
        return TryGetRosterPiece(instanceId, out var piece) ? RosterNames.GetDisplayName(piece) : "";
    }

    // 階数表示・ボス階判定・ランクリア判定用
    public int TotalFloors => encounterSettings.finalFloor;
    public bool IsFinalFloor => RunState.CurrentFloor >= encounterSettings.finalFloor;
    public int BossFloorInterval => encounterSettings.bossFloorInterval;
    public int FinalFloor => encounterSettings.finalFloor;

    // 直近のPrepareNextFloorで確定した、このバトルで倒れた駒（無ければ空）
    public IReadOnlyList<int> LastCasualties { get; private set; } = new List<int>();

    // 装備画面の盤面の簡易図が参照する、盤面の読み取り専用情報
    public int BoardWidth => boardWidth;
    public int BoardHeight => boardHeight;
    public Vector2Int KingStartPosition => kingStartPosition;
    public int DeploymentZoneHeight => deploymentZoneHeight;
    public BattleVisualSync VisualSync { get; private set; }

    void Awake()
    {
        Board = new BoardState(boardWidth, boardHeight, kingStartPosition);

        // 名簿（ラン開始時だけ作る。以後はRunStateが保持する）
        if (!RunState.RosterInitialized) RunState.InitializeRoster(startingRoster);

        // 出撃枠（ラン開始時だけ作る。以後はRunStateが保持する）
        if (!RunState.DeploymentInitialized) RunState.InitializeDeployment(startingDeploymentSlots);

        // 確認用：ラン開始時（1階・スキル未取得）だけ、スキルポイントを追加する
        if (RunState.CurrentFloor == 1 && RunState.FloorsCleared == 0 &&
            RunState.SkillPoints == 0 && RunState.OwnedSkills.Count == 0 && debugBonusSkillPoints > 0)
        {
            RunState.AddSkillPoints(debugBonusSkillPoints);
        }

        boardGenerator.EnsureGenerated();

        WarnIfPatternMissing(knightPattern, "Knight Pattern");
        WarnIfPatternMissing(rookPattern, "Rook Pattern");
        WarnIfPatternMissing(bishopPattern, "Bishop Pattern");
        WarnIfPatternMissing(pawnPattern, "Pawn Pattern");
        WarnIfPatternMissing(queenPattern, "Queen Pattern");
        if (assaultPattern == null)
            Debug.LogWarning("[BattleBootstrapper] Assault Pattern がInspectorで未割り当てです。突撃兵は出現しません。");
        if (archerPattern == null)
            Debug.LogWarning("[BattleBootstrapper] Archer Pattern がInspectorで未割り当てです。弓兵は出現しません。");
        WarnIfOnHitEffectsEmpty(knightPattern, "Knight Pattern");
        WarnIfOnHitEffectsEmpty(bishopPattern, "Bishop Pattern");

        VisualSync = gameObject.AddComponent<BattleVisualSync>();
        VisualSync.Initialize(boardGenerator, statusIndicatorSettings, GetAppraisalLevel);

        Inventory = RunState.Inventory; // 階をまたいで維持される所持品

        var dropHover = gameObject.AddComponent<DropHoverController>();
        dropHover.Initialize(this, boardGenerator);

        var reinforcementDisplay = gameObject.AddComponent<ReinforcementWarningDisplay>();
        reinforcementDisplay.Initialize(this, boardGenerator);

        BuildPlayerRuleTables();
        rangePreview = gameObject.AddComponent<PlacementRangePreview>();
        rangePreview.Initialize(this, boardGenerator);

        placementInput = gameObject.AddComponent<PlacementInputController>();
        placementInput.Initialize(this, boardGenerator, rangePreview);

        KeyboardCursor = gameObject.AddComponent<KeyboardCursorController>();
        KeyboardCursor.Initialize(this, boardGenerator, rangePreview);

        var threatDisplay = gameObject.AddComponent<EnemyThreatDisplay>();
        threatDisplay.Initialize(this, boardGenerator, threatSettings, BuildEnemyPatternTable());

        if (uiFontAsset == null)
            Debug.LogWarning("[BattleBootstrapper] Ui Font Asset がInspectorで未割り当てです。装備画面の日本語が表示されません。");

        Loadout = gameObject.AddComponent<LoadoutPanelUI>();
        Loadout.Initialize(this, uiFontAsset);

        RunEnd = gameObject.AddComponent<RunEndPanelUI>();
        RunEnd.Initialize(this, uiFontAsset);

        var runHud = gameObject.AddComponent<RunHudUI>();
        runHud.Initialize(this, uiFontAsset);

        var controls = gameObject.AddComponent<BattleControlsUI>();
        controls.Initialize(this, uiFontAsset);

        var settings = gameObject.AddComponent<BattleSettingsPanelUI>();
        settings.Initialize(this, uiFontAsset);

        SkillTree = gameObject.AddComponent<SkillTreePanelUI>();
        SkillTree.Initialize(this, uiFontAsset);

        Market = gameObject.AddComponent<MarketPanelUI>();
        Market.Initialize(this, uiFontAsset);

        // スキル「王の体力」の加算を含める
        int kingMaxHp = kingHp + RunState.GetSkillKingHpBonus();
        var king = PieceSnapshotFactory.Create(
            PieceType.King, isPlayerSide: true, position: kingStartPosition,
            currentHp: kingMaxHp, maxHp: kingMaxHp, attack: 0, statModifiers: null, statusEffects: null);
        Board.PlacePiece(king);
        SpawnFixedStatVisual(kingPrefab, kingStartPosition, king.instanceId, kingMaxHp);

        currentEncounter = RunState.NextEncounter ?? BuildEncounter(RunState.CurrentFloor);
        RunState.NextEncounter = null;
        PlaceEnemiesFromPlan(currentEncounter);

        var roster = new List<PieceSnapshot>();
        var draggableSetups = new List<(GameObject instance, Vector3 staging, int instanceId)>();

        int stagingIndex = 0;
        foreach (var rosterPiece in RunState.Roster)
        {
            // 墓地の駒と控えの駒は生成せず、名簿にもドラッグ設定にも含めない
            if (rosterPiece.isDead || !rosterPiece.isDeployed) continue;
            if (!TryGetPlayerSpec(rosterPiece.type, out var spec)) continue;

            var stagingPosition = stagingOrigin + stagingSpacing * stagingIndex;
            stagingIndex++;

            var instance = Instantiate(spec.prefab, stagingPosition, spec.prefab.transform.rotation);
            var data = instance.GetComponentInChildren<PieceData>(true);

            data.SetupInitialStats();

            // SetupInitialStats()は旧スケール（HP1000〜、ATK200〜）の値を入れるため、
            // CreateSnapshot()の前に新スケールで上書きする（BoardStateへ渡る値の唯一の入口）。
            // HPは毎バトル全回復（基礎値と装備からスナップショットが作られる）。
            ApplyPlayerBaseStats(data, spec.hp, spec.attack);

            // 名簿の駒の装備を適用する（CreateSnapshotがequippedItemsを読んでBoardStateへ反映する）
            ApplyRunEquipment(data, rosterPiece.id);

            var snapshot = data.CreateSnapshot(Vector2Int.zero);
            ApplyRunDashRange(snapshot, rosterPiece.id);
            ApplyRosterGrowth(ref snapshot, rosterPiece); // 名簿に保存する前に書き換える
            roster.Add(snapshot);
            rosterEntries.Add((snapshot.instanceId, rosterPiece.id));
            rosterInstanceIds.Add(snapshot.instanceId);
            rosterSnapshots[snapshot.instanceId] = snapshot;
            playerPieceInstances.Add(instance);
            draggableSetups.Add((instance, stagingPosition, snapshot.instanceId));
        }

        // 配置完了条件は名簿の駒数に追従する（駒が減っても配置を完了してバトルを開始できる）
        Placement = new PlacementController(Board, roster, deploymentZoneHeight);

        for (int i = 0; i < draggableSetups.Count; i++)
        {
            var setup = draggableSetups[i];
            draggablesByInstanceId[setup.instanceId] = SetupDraggable(setup.instance, setup.staging, setup.instanceId);
        }

        AutoPlaceRoster(draggableSetups);

        HighlightDeploymentZone();
    }

    // 敵種ごとのパターンSOの対応表（危険マスの計算用。StartBattlePhaseのenemyPatternsと同じ内容）
    private Dictionary<EnemyArchetype, EnemyMovementPatternSO> BuildEnemyPatternTable()
    {
        return new Dictionary<EnemyArchetype, EnemyMovementPatternSO>
        {
            { EnemyArchetype.Boss,      bossPattern },
            { EnemyArchetype.Scout,     scoutPattern },
            { EnemyArchetype.Retreater, retreaterPattern },
            { EnemyArchetype.Assault,   assaultPattern },
            { EnemyArchetype.Archer,    archerPattern },
        };
    }

    // 駒種ごとの生成情報（プレハブ・基礎HP・基礎攻撃力）を引く。名簿に入れられない駒種ならfalse。
    private bool TryGetPlayerSpec(PieceType type, out PlayerPieceSpec spec)
    {
        switch (type)
        {
            case PieceType.Knight: spec = new PlayerPieceSpec { type = type, prefab = knightPrefab,     hp = knightHp, attack = knightAttack }; return true;
            case PieceType.Rook:   spec = new PlayerPieceSpec { type = type, prefab = rookPrefab,       hp = rookHp,   attack = rookAttack };   return true;
            case PieceType.Bishop: spec = new PlayerPieceSpec { type = type, prefab = bishopPrefab,     hp = bishopHp, attack = bishopAttack }; return true;
            case PieceType.Pawn:   spec = new PlayerPieceSpec { type = type, prefab = playerPawnPrefab, hp = pawnHp,   attack = pawnAttack };   return true;
            case PieceType.Queen:
                if (queenPrefab == null)
                {
                    Debug.LogWarning("[BattleBootstrapper] Queen Prefab がInspectorで未割り当てです。クイーンは生成されません（名簿には残ります）。");
                    spec = default;
                    return false;
                }
                spec = new PlayerPieceSpec { type = type, prefab = queenPrefab, hp = queenHp, attack = queenAttack };
                return true;
            default:               spec = default; return false;
        }
    }

    private void ApplyPlayerBaseStats(PieceData data, int hp, int attack)
    {
        // スキル（攻撃強化・体力強化）の加算を含める。装備・★2の倍率は、この後に適用される。
        int skillHp = hp + RunState.GetSkillPieceHpBonus();
        data.maxHp = skillHp;
        data.currentHp = skillHp;
        data.attack = attack + RunState.GetSkillAttackBonus();
    }

    // RunStateの装備のうち「突進距離+」（DashRangeBonus）の合計を、スナップショットのstatModifiersへ設定する。
    // PieceData側（Legacy）はこの種類を無視するため、スナップショット作成後にここで加算する。
    // 合計が0のときは追加しない。
    private void ApplyRunDashRange(PieceSnapshot snapshot, int rosterId)
    {
        float total = 0f;
        foreach (var item in RunState.GetEquipped(rosterId))
        {
            if (item == null || item.bonuses == null) continue;

            foreach (var bonus in item.bonuses)
            {
                if (bonus.statType == EquipmentStatType.DashRangeBonus)
                    total += bonus.value;
            }
        }

        if (total <= 0f) return;

        // PieceSnapshotFactoryは常にDictionary<string, float>の実体でstatModifiersを構築する
        if (snapshot.statModifiers is Dictionary<string, float> modifiers)
        {
            modifiers.TryGetValue("DashRangeBonus", out var current);
            modifiers["DashRangeBonus"] = current + total;
        }
        else
        {
            Debug.LogWarning($"[BattleBootstrapper] {snapshot.pieceType} の statModifiers を変更できないため、突進距離+の装備が反映されません。");
        }
    }

    // ポーンの進化の持ち越し：名簿のポーンが★2（または経験値が閾値以上）なら、スナップショットを★2にする。
    // BoardState.EvolvePieceToStar2と同じ計算（装備の補正を含んだ値に倍率を掛ける）。
    // PieceData.EvolveToStar2は呼ばない（BoardStateが唯一の真実で、見た目はBattleVisualSyncが追従する）。
    private void ApplyRosterGrowth(ref PieceSnapshot snapshot, RosterPiece rosterPiece)
    {
        if (rosterPiece.type != PieceType.Pawn) return;
        if (rosterPiece.rank < 2 && rosterPiece.xp < pawnGrowthRules.xpToEvolveStar2) return;

        snapshot.rank = 2;
        snapshot.maxHp = Mathf.RoundToInt(snapshot.maxHp * pawnGrowthRules.star2MaxHpMultiplier);
        snapshot.currentHp = snapshot.maxHp;
        snapshot.attack = Mathf.RoundToInt(snapshot.attack * pawnGrowthRules.star2AttackMultiplier);
    }

    private void ApplyRunEquipment(PieceData data, int rosterId)
    {
        foreach (var item in RunState.GetEquipped(rosterId))
        {
            if (item != null) data.EquipItem(item);
        }
    }

    // ---- 装備画面（LoadoutPanelUI）向けの公開メンバ ----

    public int GetPlayerBaseHp(PieceType type)
    {
        switch (type)
        {
            case PieceType.Knight: return knightHp + RunState.GetSkillPieceHpBonus();
            case PieceType.Rook:   return rookHp + RunState.GetSkillPieceHpBonus();
            case PieceType.Bishop: return bishopHp + RunState.GetSkillPieceHpBonus();
            case PieceType.Pawn:   return pawnHp + RunState.GetSkillPieceHpBonus();
            case PieceType.Queen:  return queenHp + RunState.GetSkillPieceHpBonus();
            default:               return 0;
        }
    }

    public int GetPlayerBaseAttack(PieceType type)
    {
        switch (type)
        {
            case PieceType.Knight: return knightAttack + RunState.GetSkillAttackBonus();
            case PieceType.Rook:   return rookAttack + RunState.GetSkillAttackBonus();
            case PieceType.Bishop: return bishopAttack + RunState.GetSkillAttackBonus();
            case PieceType.Pawn:   return pawnAttack + RunState.GetSkillAttackBonus();
            case PieceType.Queen:  return queenAttack + RunState.GetSkillAttackBonus();
            default:               return 0;
        }
    }

    // 装備の売却価格（レアリティで決まる）。itemがnullなら0。
    public int GetSellPrice(EquipmentInstance item)
    {
        return item == null ? 0 : economySettings.GetSellPrice(item.rarity);
    }

    // ポーンの成長に関する公開メンバ（装備画面が参照する）
    public bool PawnEvolvedLastBattle { get; private set; }

    public int GetPawnXpToEvolve() => pawnGrowthRules.xpToEvolveStar2;
    public float GetPawnStar2HpMultiplier() => pawnGrowthRules.star2MaxHpMultiplier;
    public float GetPawnStar2AttackMultiplier() => pawnGrowthRules.star2AttackMultiplier;
    public int GetPawnStar2MoveRange() => pawnPattern != null ? pawnPattern.star2MoveRange : 2;
    public int GetPawnStar2AttackRange() => pawnPattern != null ? pawnPattern.star2AttackRange : 2;

    // クイーンの射程（マス数。0は無制限）。queenPatternが未割り当てなら3
    public int GetQueenRange()
    {
        return queenPattern != null ? queenPattern.moveRange : 3;
    }

    public float GetRookKnockbackChance()
    {
        return rookPattern != null ? rookPattern.knockbackChance : 0f;
    }

    public int GetKnightBaseDashLevel()
    {
        return knightPattern != null ? knightPattern.maxLMultiplier : 1;
    }

    public float GetKnightBaseDistanceBonusRate()
    {
        return knightPattern != null ? knightPattern.distanceBonusRate : 0f;
    }

    // senseLevelOverrideが0以上ならその値に固定（確認用）。そうでなければスキル「感知」のレベル。
    public int GetSenseLevel()
    {
        if (senseLevelOverride >= 0) return senseLevelOverride;
        return Mathf.Clamp(RunState.GetSenseSkillLevel(), 0, RunState.MaxSenseLevel);
    }

    // appraisalLevelOverrideが0以上ならその値に固定（確認用）。そうでなければスキル「鑑定」のレベル。
    public int GetAppraisalLevel()
    {
        if (appraisalLevelOverride >= 0) return appraisalLevelOverride;
        return RunState.GetAppraisalSkillLevel();
    }

    // スキル（良品の予感）の加算を含めた、敵種ごとのドロップ品質Tier
    public int GetEnemyDropQualityTier(EnemyArchetype archetype)
    {
        return DropRules.GetBoostedQualityTier(archetype, RunState.GetSkillDropQualityBonus());
    }

    public bool IsSenseLevelOverridden => senseLevelOverride >= 0;

    // 敵種ごとの、キングへ隣接したときのダメージ。パターンが未割り当てなら-1。
    public int GetEnemyKingDamage(EnemyArchetype archetype)
    {
        switch (archetype)
        {
            case EnemyArchetype.Boss:      return bossPattern != null ? bossPattern.kingDamage : -1;
            case EnemyArchetype.Scout:     return scoutPattern != null ? scoutPattern.kingDamage : -1;
            case EnemyArchetype.Retreater: return retreaterPattern != null ? retreaterPattern.kingDamage : -1;
            case EnemyArchetype.Assault:   return assaultPattern != null ? assaultPattern.kingDamage : -1;
            case EnemyArchetype.Archer:    return archerPattern != null ? archerPattern.kingDamage : -1;
            default:                       return -1;
        }
    }

    // 勝利後、次の階へ進む準備（階数を進め、次の敵計画を作る）
    // 勝利の確定（このバトルで1回だけ実行される）：
    // 倒れた駒を確定し（装備は所持品へ戻る）、ラン統計に今回の勝利を記録する。
    public void CommitVictory()
    {
        if (victoryCommitted) return;
        victoryCommitted = true;

        // このバトルで倒れた駒を確定する（盤面に存在しない名簿の駒）。装備は所持品へ戻る。
        var casualties = new List<int>();
        foreach (var entry in rosterEntries)
        {
            if (Board.TryFindPieceById(entry.instanceId, out _, out _, out _)) continue;

            casualties.Add(entry.rosterId);
            RunState.MarkPieceDead(entry.rosterId);
        }
        LastCasualties = casualties;

        // 成長の確定：生存している駒は、経験値とrankをRunStateへ持ち越す（全ての種類）。
        // 倒れた駒は、このバトルで得た経験値と進化を破棄する（更新しない）。
        PawnEvolvedLastBattle = false;
        if (TurnController != null)
        {
            foreach (var entry in rosterEntries)
            {
                if (!Board.TryFindPieceById(entry.instanceId, out var survivor, out _, out _)) continue;

                RunState.SetPieceGrowth(entry.rosterId, TurnController.ExperienceLedger.GetXp(entry.instanceId), survivor.rank);

                if (survivor.pieceType == PieceType.Pawn &&
                    rankAtBattleStart.TryGetValue(entry.instanceId, out int startRank) &&
                    survivor.rank > startRank)
                {
                    PawnEvolvedLastBattle = true;
                }
            }
        }

        int enemyCount = TurnController != null
            ? TurnController.DefeatedEnemyCount
            : (currentEncounter != null ? currentEncounter.enemies.Count : 0);
        int itemCount = TurnController != null ? TurnController.LootLedger.Collected.Count : 0;
        RunState.RecordVictory(enemyCount, itemCount, casualties.Count);

        // コイン：このバトルの撃破で得た分＋階のクリア報酬。最終階でも加える。
        bool clearedBossFloor = EnemyNames.IsBossFloor(RunState.CurrentFloor, encounterSettings.bossFloorInterval, encounterSettings.finalFloor);
        int coinsGained = (TurnController != null ? TurnController.CoinsEarned : 0)
                          + economySettings.GetFloorClearCoins(RunState.CurrentFloor, clearedBossFloor);
        RunState.AddCoins(coinsGained);
        LastCoinsGained = coinsGained;

        // スキルポイント：ボス階の勝利で2、それ以外で1。最終階（ランクリア）では加えない。
        // 出撃枠：ボス階の勝利で増える（最終階では加えない）。
        LastSkillPointsGained = 0;
        LastDeploymentSlotsGained = 0;
        if (!IsFinalFloor)
        {
            bool bossFloor = EnemyNames.IsBossFloor(RunState.CurrentFloor, encounterSettings.bossFloorInterval, encounterSettings.finalFloor);
            int gained = bossFloor ? 2 : 1;
            RunState.AddSkillPoints(gained);
            LastSkillPointsGained = gained;

            if (bossFloor)
            {
                int slotsBefore = RunState.DeploymentSlots;
                RunState.AddDeploymentSlots(deploymentSlotsPerBossFloor);
                LastDeploymentSlotsGained = RunState.DeploymentSlots - slotsBefore;
            }
        }
    }

    // 次の階へ進む準備（階数を進め、次の敵計画を作る）。倒れた駒の確定はCommitVictoryで行う。
    public void PrepareNextFloor()
    {
        RunState.CurrentFloor++;
        RunState.NextEncounter = BuildEncounter(RunState.CurrentFloor);
    }

    // Awake内でInstantiateした駒のPieceData.Start()（SetupInitialStats）は
    // Awake完了後に走り、HP等を旧設計のフォールバック値で上書きしてしまう。
    // 1フレーム待ってから同期することで、BoardState（唯一の真実）の値が最終的な表示になる。
    private IEnumerator Start()
    {
        yield return null;
        VisualSync.SyncAll(Board);
    }

    // キング・敵専用：SetupInitialStats()の駒種別フォールバックは新設計の数値と無関係なため使わず、
    // Inspectorで設定した値を直接maxHp/currentHpへ書き込む。
    private void SpawnFixedStatVisual(GameObject prefab, Vector2Int startPosition, int instanceId, int hp, Color? tintColor = null)
    {
        var tileWorldPos = boardGenerator.GetTile(startPosition).transform.position;
        var instance = Instantiate(prefab, tileWorldPos, prefab.transform.rotation);

        var pieceData = instance.GetComponentInChildren<PieceData>(true);
        pieceData.maxHp = hp;
        pieceData.currentHp = hp;

        // 敵駒を味方（白）と見分けやすくするための色分け。PieceActionStateIndicatorは
        // プレイヤー駒にしか付かないため、ここで競合することはない。
        if (tintColor.HasValue)
        {
            foreach (var renderer in instance.GetComponentsInChildren<Renderer>())
                renderer.material.color = tintColor.Value;
        }

        var link = instance.AddComponent<PieceBoardLink>();
        link.InstanceId = instanceId;
        link.GridPosition = startPosition;
        link.GroundedHeightOffset = PieceBoardLink.ComputeGroundedHeightOffset(instance.transform);
        instance.transform.position = new Vector3(tileWorldPos.x, tileWorldPos.y + link.GroundedHeightOffset, tileWorldPos.z);

        VisualSync.Register(link);
    }

    // 駒種ごとのルール・パターンの対応表。ルールは状態を持たないため、配置フェーズから使い回せる。
    private void BuildPlayerRuleTables()
    {
        playerRules = new Dictionary<PieceType, IMovementAttackRule>
        {
            { PieceType.Knight, new KnightDashRule() },
            { PieceType.Rook,   new RookLineRule() },
            { PieceType.Bishop, new BishopLineRule() },
            { PieceType.Pawn,   new PawnAdvanceRule() },
            { PieceType.Queen,  new QueenLineRule() },
        };
        playerPatterns = new Dictionary<PieceType, PieceMovementPatternSO>
        {
            { PieceType.Knight, knightPattern },
            { PieceType.Rook,   rookPattern },
            { PieceType.Bishop, bishopPattern },
            { PieceType.Pawn,   pawnPattern },
            { PieceType.Queen,  queenPattern },
        };
    }

    // 配置プレビュー用：未配置の駒でも範囲を計算できるよう、名簿のスナップショットとルールを返す
    public bool TryGetPlacementPreviewData(
        int instanceId, out PieceSnapshot snapshot, out IMovementAttackRule rule, out PieceMovementPatternSO pattern)
    {
        rule = null;
        pattern = null;
        if (!rosterSnapshots.TryGetValue(instanceId, out snapshot)) return false;

        var type = snapshot.pieceType;
        return playerRules.TryGetValue(type, out rule) && playerPatterns.TryGetValue(type, out pattern);
    }

    // ---- 前回配置の記憶と自動配置 ----

    private Vector2Int GetStandardPlacement(PieceType type)
    {
        switch (type)
        {
            case PieceType.Pawn:   return pawnStandardPosition;
            case PieceType.Knight: return knightStandardPosition;
            case PieceType.Bishop: return bishopStandardPosition;
            case PieceType.Rook:   return rookStandardPosition;
            case PieceType.Queen:  return queenStandardPosition;
            default:               return kingStartPosition + Vector2Int.up;
        }
    }

    // 名簿の各駒を自動配置する。前回の配置（なければ標準配置）が使えなければ、最寄りの空きマスにする。
    // それでも置けなければ未配置のまま（プレイヤーが手で置く）。
    private void AutoPlaceRoster(List<(GameObject instance, Vector3 staging, int instanceId)> setups)
    {
        for (int i = 0; i < setups.Count; i++)
        {
            var rosterId = rosterEntries[i].rosterId;
            var draggable = setups[i].instance.GetComponent<PlacementDraggable>();
            if (draggable == null) continue;
            if (!RunState.TryGetRosterPiece(rosterId, out var rosterPiece)) continue;

            // 前回の配置があればそれ、無ければ駒種ごとの標準配置（同じ種類の2体目以降は、塞がっていれば最寄りの空きマスになる）
            var desired = RunState.TryGetLastPlacement(rosterId, out var last) ? last : GetStandardPlacement(rosterPiece.type);

            Vector2Int cell;
            if (IsFreeDeploymentCell(desired))
            {
                cell = desired;
            }
            else
            {
                var nearest = FindNearestFreeDeploymentCell(desired);
                if (!nearest.HasValue) continue;
                cell = nearest.Value;
            }

            draggable.PlaceAt(cell);
        }
    }

    // 盤面内・自陣エリア内で、他の駒や敵がいないマス
    private bool IsFreeDeploymentCell(Vector2Int pos)
    {
        return Placement.IsInDeploymentZone(pos) && !Board.IsOccupied(pos);
    }

    // 自陣エリア内の最寄りの空きマス（チェビシェフ距離。同距離ならx→y順）
    private Vector2Int? FindNearestFreeDeploymentCell(Vector2Int origin)
    {
        Vector2Int? best = null;
        int bestDistance = int.MaxValue;

        for (int x = 0; x < boardWidth; x++)
        {
            for (int y = 0; y < deploymentZoneHeight; y++)
            {
                var pos = new Vector2Int(x, y);
                if (!IsFreeDeploymentCell(pos)) continue;

                int distance = Mathf.Max(Mathf.Abs(pos.x - origin.x), Mathf.Abs(pos.y - origin.y));
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = pos;
                }
            }
        }

        return best;
    }

    // 配置完了時に、盤面上の味方駒（キング除く）の駒種とマスを記憶する
    private void SavePlacementToRunState()
    {
        var placement = new List<KeyValuePair<int, Vector2Int>>();
        foreach (var pos in Board.GetAllPlayerPiecePositionsOrdered())
        {
            if (!Board.TryGetPlayerPiece(pos, out var piece) || piece.pieceType == PieceType.King) continue;

            foreach (var entry in rosterEntries)
            {
                if (entry.instanceId != piece.instanceId) continue;

                placement.Add(new KeyValuePair<int, Vector2Int>(entry.rosterId, pos));
                break;
            }
        }
        RunState.SavePlacement(placement);
    }

    private PlacementDraggable SetupDraggable(GameObject pieceInstance, Vector3 stagingPosition, int instanceId)
    {
        var draggable = pieceInstance.AddComponent<PlacementDraggable>();
        draggable.Initialize(Placement, boardGenerator, VisualSync, instanceId, stagingPosition, rangePreview, placementInput);
        // ここではまだRegisterしない（配置完了前のためBoardState上に存在せず、
        // SyncAllに「撃破された」と誤認されてしまう）。実際の登録はPlacementDraggable側で、
        // 配置に成功した瞬間に行う。

        return draggable;
    }

    // 階ごとの敵計画を生成する。seedはラン固定のRunSeedと階数から決まるため、
    // 同じ階なら（装備画面での表示も実際の戦闘も）常に同じ構成になる。
    private EncounterPlan BuildEncounter(int floor)
    {
        var plan = EncounterGenerator.Generate(
            floor, boardWidth, boardHeight, encounterSettings,
            bossHp, bossAttack, scoutHp, scoutAttack,
            allowRetreater: retreaterPattern != null,
            seed: unchecked(RunState.RunSeed * 7919 + floor),
            allowAssault: assaultPattern != null,
            allowArcher: archerPattern != null);

        int bosses = 0, scouts = 0, retreaters = 0, assaults = 0, archers = 0;
        foreach (var enemy in plan.enemies)
        {
            switch (enemy.archetype)
            {
                case EnemyArchetype.Boss:      bosses++; break;
                case EnemyArchetype.Scout:     scouts++; break;
                case EnemyArchetype.Retreater: retreaters++; break;
                case EnemyArchetype.Assault:   assaults++; break;
                case EnemyArchetype.Archer:    archers++; break;
            }
        }
        Debug.Log($"[Encounter] {floor}F: ボス×{bosses} スカウト×{scouts} 逃げる敵×{retreaters} 突撃兵×{assaults} 弓兵×{archers}");

        return plan;
    }

    private void PlaceEnemiesFromPlan(EncounterPlan plan)
    {
        foreach (var spawn in plan.enemies)
        {
            var enemy = PieceSnapshotFactory.Create(
                PieceType.King, isPlayerSide: false, position: spawn.position,
                currentHp: spawn.hp, maxHp: spawn.hp, attack: spawn.attack, statModifiers: null, statusEffects: null,
                enemyArchetype: spawn.archetype);
            Board.PlacePiece(enemy);
            SpawnEnemyVisual(enemy);
        }
    }

    // 敵の見た目を生成する（初期配置・増援の共通）。
    // 見た目：ボスはbossPrefab、それ以外（スカウト・逃げる敵）はpawnPrefabを仮の見た目として流用
    private void SpawnEnemyVisual(PieceSnapshot enemy)
    {
        GameObject prefab;
        Color tint;

        switch (enemy.enemyArchetype)
        {
            case EnemyArchetype.Boss:
                prefab = bossPrefab;
                tint = enemyTintColor;
                break;
            case EnemyArchetype.Retreater:
                prefab = pawnPrefab;
                tint = retreaterTintColor;
                break;
            case EnemyArchetype.Assault: // 突撃兵：ナイトの見た目を流用
                prefab = knightPrefab;
                tint = assaultTintColor;
                break;
            case EnemyArchetype.Archer:  // 弓兵：ビショップの見た目を流用
                prefab = bishopPrefab;
                tint = archerTintColor;
                break;
            default:
                prefab = pawnPrefab;
                tint = enemyTintColor;
                break;
        }

        SpawnFixedStatVisual(prefab, enemy.position, enemy.instanceId, enemy.maxHp, tint);
    }

    // 戦闘中に生成した駒のPieceData.Start()（旧設計のフォールバック値でHP等を上書きする）が
    // 走った後に、BoardStateの値で表示を上書きし直す（初回のStart()と同じ理由）。
    private IEnumerator SyncNextFrame()
    {
        yield return null;
        VisualSync.SyncAll(Board);
    }

    // 配置完了→バトル開始、またはプレイヤーターン→ターン終了を状況に応じて実行する。
    // Enterキー（ショートカット）と、新設のBattlePhaseActionButtonの両方から
    // 同じこのメソッド経由で呼び出すことで、処理が2箇所に分かれないようにする。
    public void AdvancePhase()
    {
        if (TurnController == null)
        {
            if (!Placement.IsComplete)
            {
                Debug.Log("[BattleBootstrapper] まだ配置が完了していません。3駒すべてを自陣に配置してください。");
                return;
            }

            StartBattlePhase();
            Debug.Log($"[BattleBootstrapper] バトル開始。現在のフェーズ: {TurnController.CurrentPhase}");
        }
        else if (TurnController.CurrentPhase == BattlePhase.PlayerTurn)
        {
            TurnController.EndPlayerTurn();

            // このターンの終わりに出現した増援の見た目を生成する（SyncAllの前に）
            var spawned = TurnController.LastSpawnedReinforcements;
            if (spawned != null && spawned.Count > 0)
            {
                foreach (var enemy in spawned) SpawnEnemyVisual(enemy);
                StartCoroutine(SyncNextFrame());
            }

            VisualSync.SyncAll(Board);
            if (TurnController.CurrentPhase == BattlePhase.PlayerTurn)
                intentDisplay.UpdateIntents(Board, TurnController.EnemyTurnProcessor);
            Debug.Log($"[BattleBootstrapper] ターン終了。現在のフェーズ: {TurnController.CurrentPhase} / ターン数: {Board.CurrentTurn}");
        }
    }

    public void StartBattlePhase()
    {
        if (!Placement.IsComplete) return;

        // 配置フェーズの終了：プレビューを先に消してから自陣エリアの強調を消す
        // （プレビューが上書き前の強調を復元してしまわないようにするため）
        IsPlacementPhase = false;
        placementInput.Deselect(); // 選択中の駒の上下動・プレビューを止める
        rangePreview.Clear();
        SavePlacementToRunState();

        ClearDeploymentZoneHighlight();

        foreach (var instance in playerPieceInstances)
            DisableDraggable(instance);

        var enemyRules = new Dictionary<EnemyArchetype, IEnemyMoveRule>
        {
            { EnemyArchetype.Boss,      new StraightAdvanceMoveRule() },
            { EnemyArchetype.Scout,     new ChaseNearestMoveRule() },
            { EnemyArchetype.Retreater, new RetreatMoveRule() },
            { EnemyArchetype.Assault,   new AssaultMoveRule() },
            { EnemyArchetype.Archer,    new ArcherMoveRule() },
        };
        var enemyPatterns = new Dictionary<EnemyArchetype, EnemyMovementPatternSO>
        {
            { EnemyArchetype.Boss,      bossPattern },
            { EnemyArchetype.Scout,     scoutPattern },
            { EnemyArchetype.Retreater, retreaterPattern },
            { EnemyArchetype.Assault,   assaultPattern },
            { EnemyArchetype.Archer,    archerPattern },
        };

        var enemyTurnProcessor = new EnemyTurnProcessor(enemyRules, enemyPatterns);
        TurnController = new BattleTurnController(
            Board, enemyTurnProcessor, playerRules, playerPatterns, pawnGrowthRules,
            Inventory,
            (a, extraTier) => BattleEquipmentGenerator.GenerateRandomEquipment(
                DropRules.GetBoostedQualityTier(a, RunState.GetSkillDropQualityBonus() + extraTier)),
            BattleEquipmentGenerator.CreateUpgraded);

        // スキル「拾得ボーナス強化」
        TurnController.PickupDoubleBoostChance = RunState.HasPickupDoubleBoostSkill() ? 0.25f : 0f;

        // 敵の撃破で得るコイン
        TurnController.CoinReward = a => economySettings.GetKillCoins(a);

        // 増援（計画が空なら設定しない＝従来の動作のまま）
        if (currentEncounter != null && currentEncounter.reinforcementWaves != null &&
            currentEncounter.reinforcementWaves.Count > 0)
        {
            TurnController.Reinforcements = new ReinforcementScheduler(
                currentEncounter.reinforcementWaves, boardWidth, boardHeight,
                seed: unchecked(RunState.RunSeed * 7919 + RunState.CurrentFloor * 31 + 17));
        }

        // 名簿の駒の経験値を持ち越す（このバトルの経験値は、持ち越した値に積み上がる）
        foreach (var entry in rosterEntries)
        {
            if (RunState.TryGetRosterPiece(entry.rosterId, out var rosterPiece))
                TurnController.ExperienceLedger.AddXp(entry.instanceId, rosterPiece.xp);

            if (Board.TryFindPieceById(entry.instanceId, out var atStart, out _, out _))
                rankAtBattleStart[entry.instanceId] = atStart.rank;
        }

        intentDisplay.UpdateIntents(Board, TurnController.EnemyTurnProcessor);
    }

    private void DisableDraggable(GameObject pieceInstance)
    {
        var draggable = pieceInstance.GetComponent<PlacementDraggable>();
        if (draggable != null) Destroy(draggable);
    }

    // 診断用：onHitEffectsはPieceMovementPatternSOのデフォルトが空リストで、
    // Unityエディタ上でInspectorから手動で要素を追加しない限り空のまま。
    // 空のままだと攻撃してもスタン・スロウが一切付与されず、状態異常ラベルも
    // 永遠に表示されない（表示ロジック側の問題ではない）。攻撃を待たず、
    // 再生直後のConsoleで気づけるようにする。
    // 全駒種共通：パターンSO自体が未割り当てだと、実際に攻撃した瞬間に
    // NullReferenceExceptionとして発覚する（ExecuteAttack内でpattern.xxxへアクセスするため）。
    // 再生直後に気づけるよう先に警告する。
    private static void WarnIfPatternMissing(PieceMovementPatternSO pattern, string fieldLabel)
    {
        if (pattern == null)
            Debug.LogWarning($"[BattleBootstrapper] {fieldLabel} がInspectorで未割り当てです。");
    }

    // ナイト・ビショップ専用：この2駒はOn Hit Effectsが空だと設計上おかしい
    // （スタン・スロウが機能しなくなる）。ルーク・ポーンはOn Hit Effectsが空で
    // 正しいため、この関数の対象に含めない（含めると誤った警告になる）。
    private static void WarnIfOnHitEffectsEmpty(PieceMovementPatternSO pattern, string fieldLabel)
    {
        if (pattern == null) return; // WarnIfPatternMissingで警告済み

        if (pattern.onHitEffects == null || pattern.onHitEffects.Count == 0)
        {
            Debug.LogWarning(
                $"[BattleBootstrapper] {fieldLabel}（{pattern.name}）の On Hit Effects が空です。" +
                "このままでは攻撃しても状態異常が一切付与されません。" +
                "アセットのInspectorで On Hit Effects に要素を追加し、Type・Duration・Magnitude を設定してください。");
        }
    }

    private void HighlightDeploymentZone()
    {
        for (int x = 0; x < boardWidth; x++)
            for (int y = 0; y < deploymentZoneHeight; y++)
                boardGenerator.GetTile(new Vector2Int(x, y))?.SetHighlight(HighlightType.Movable);
    }

    private void ClearDeploymentZoneHighlight()
    {
        for (int x = 0; x < boardWidth; x++)
            for (int y = 0; y < deploymentZoneHeight; y++)
                boardGenerator.GetTile(new Vector2Int(x, y))?.SetHighlight(HighlightType.None);
    }
}