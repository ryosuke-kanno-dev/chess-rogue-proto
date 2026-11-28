using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using Chebyss.Battle;

namespace Chebyss.Tests
{
    /// <summary>
    /// 戦闘のコアの軽量な自動テスト（Editor専用）。メニュー「Chebyss/コアのテストを実行」から実行する。
    /// Unity Test Framework・asmdefは使わない。ゲームのコードは変更しない。
    /// </summary>
    public static class CoreTests
    {
        private const string KeyBindingsPrefsKey = "Chebyss.KeyBindings.v1";

        private class TestFailure : Exception
        {
            public TestFailure(string message) : base(message) { }
        }

        // テスト中に作成したScriptableObject（各テストの最後にDestroyImmediateする）
        private static readonly List<UnityEngine.Object> created = new List<UnityEngine.Object>();

        // ---------------------------------------------------------------
        // 実行
        // ---------------------------------------------------------------

        [MenuItem("Chebyss/コアのテストを実行")]
        public static void RunAllMenu()
        {
            if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[CoreTests] 再生中は実行できません（RunStateなどの実行中の状態を壊さないため）。再生を止めてから実行してください。");
                return;
            }

            RunAll();
        }

        public static int RunAll()
        {
            var tests = BuildTests();
            int passed = 0;
            int failed = 0;

            foreach (var test in tests)
            {
                RunState.Reset();
                try
                {
                    test.run();
                    passed++;
                }
                catch (Exception exception)
                {
                    failed++;
                    string reason = exception is TestFailure
                        ? exception.Message
                        : exception.GetType().Name + ": " + exception.Message + "\n" + exception.StackTrace;
                    Debug.LogError($"[CoreTests] 失敗: {test.name}\n{reason}");
                }
                finally
                {
                    CleanupCreated();
                    RunState.Reset();
                }
            }

            string summary = $"[CoreTests] {tests.Count} 件中 {passed} 件成功、{failed} 件失敗";
            if (failed == 0) Debug.Log(summary);
            else Debug.LogError(summary);

            return failed;
        }

        private static void CleanupCreated()
        {
            foreach (var obj in created)
            {
                if (obj != null) UnityEngine.Object.DestroyImmediate(obj);
            }
            created.Clear();
        }

        // ---------------------------------------------------------------
        // テスト一覧
        // ---------------------------------------------------------------

        private static List<(string name, Action run)> BuildTests()
        {
            var list = new List<(string name, Action run)>();
            void Add(string name, Action run) => list.Add((name, run));

            // A. BoardState
            Add("BoardState: 駒の配置・移動・IsOccupied・キングの位置", A_PlaceAndMove);
            Add("BoardState: ドロップはIsOccupiedに含まれない", A_DropNotOccupied);
            Add("BoardState: TryPlaceDrop（空き・埋まっている・空き無し）", A_TryPlaceDrop);
            Add("BoardState: TryTakeDropの後にドロップが消える", A_TryTakeDrop);
            Add("BoardState: Cloneはドロップを複製せず、駒は独立している", A_CloneNoDrops);
            Add("BoardState: 致死のApplyAttackで味方駒が墓地に入り盤面から消える", A_LethalAttackGraveyard);
            Add("BoardState: 非致死ダメージ・吹き飛ばし・状態異常の付与と更新", A_NonLethalAttack);
            Add("BoardState: AdvanceTurnで行動回数が戻り状態異常が減る", A_AdvanceTurn);

            // B. 各ルール
            Add("KnightDashRule: 突進段数と移動・攻撃範囲", B_KnightDashRange);
            Add("KnightDashRule: 2段目のダメージが1段目より大きい", B_KnightTierDamage);
            Add("KnightDashRule: 距離ボーナスは基礎値+statModifiersの加算", B_KnightDistanceBonusAdditive);
            Add("KnightDashRule: 撃破時のみ追撃移動の候補が出る", B_KnightPursuit);
            Add("RookLineRule: 吹き飛ばし確率0で発生しない", B_RookKnockbackZero);
            Add("RookLineRule: 吹き飛ばし確率1で非撃破時に発生・撃破時は発生しない", B_RookKnockbackOne);
            Add("RookLineRule: 縦横の射線（自駒で遮られ、最初の敵が攻撃対象）", B_RookLines);
            Add("PawnAdvanceRule: rank1の移動と斜め前攻撃", B_PawnRank1);
            Add("PawnAdvanceRule: rank2の移動（前・左右に最大2マス、後退なし、遮られる）", B_PawnRank2Move);
            Add("PawnAdvanceRule: rank2の攻撃（3方向・最大2マス・遮られる）", B_PawnRank2Attack);

            // C. EnemyTurnProcessor
            Add("EnemyTurnProcessor: キングに隣接した敵がキングを攻撃する", C_AttackKing);
            Add("EnemyTurnProcessor: キングに隣接しないとき最もHPの低い隣接駒を攻撃する", C_AttackWeakest);
            Add("EnemyTurnProcessor: キングが隣接していればキングを優先する", C_KingPriority);
            Add("EnemyTurnProcessor: スタンされた敵は何もしない", C_Stunned);
            Add("EnemyTurnProcessor: スロウは移動だけを遅らせる", C_Slow);
            Add("EnemyTurnProcessor: 味方駒が全滅するとallPiecesDefeated", C_AllPiecesDefeated);
            Add("EnemyTurnProcessor: PreviewNextTurnは本物の盤面を変えない", C_Preview);

            // D. EncounterGenerator
            Add("EncounterGenerator: 同じシード・同じ階で同じ計画", D_Deterministic);
            Add("EncounterGenerator: ボス階は間隔の倍数と最終階", D_BossFloors);
            Add("EncounterGenerator: ラスボスのHP倍率・攻撃力加算", D_FinalBossScaling);
            Add("EncounterGenerator: 階が進んでも敵の数とHPが減らない", D_Monotonic);
            Add("EncounterGenerator: 敵の位置が盤面内で重複しない", D_Positions);
            Add("EncounterGenerator: 逃げる敵は通常階のみ・許可時のみ", D_Retreater);

            // E. BattleEquipmentGenerator
            Add("BattleEquipmentGenerator: ボーナスの数・重複・候補プール・値の範囲", E_GenerateRules);
            Add("BattleEquipmentGenerator.CreateUpgraded: 手作りの装備での確認", E_UpgradedHandmade);
            Add("BattleEquipmentGenerator.CreateUpgraded: 多数回の生成での性質", E_UpgradedSweep);
            Add("BattleEquipmentGenerator.FormatBonus: 全種類で空でない", E_FormatBonus);

            // F. RunState
            Add("RunState: 装備・外す・入れ替え", F_EquipUnequip);
            Add("RunState: MarkPieceDeadで装備が所持品に戻る", F_MarkDead);
            Add("RunState: TryReviveが装備を1つ消費する", F_Revive);
            Add("RunState: 墓地の駒に装備できない", F_DeadCannotEquip);
            Add("RunState: スキルの取得条件", F_SkillAcquire);
            Add("RunState: スキルから導出される値", F_SkillDerived);
            Add("RunState: SetPawnGrowthの丸めとRecordVictory", F_PawnGrowthAndStats);
            Add("RunState: 配置の記憶", F_Placement);
            Add("RunState: Resetの初期化", F_Reset);

            // M. 名簿（1体ごとの管理）・PlacementController
            Add("名簿: 同じ種類の駒の装備・墓地・蘇生・配置・成長が独立している", M_RosterIndependence);
            Add("名簿: Resetで名簿が空になり、IDが1から振り直される", M_RosterReset);
            Add("名簿: InitializeRosterは対象外の種類を無視する", M_RosterInit);
            Add("RosterNames: 同じ種類が2体以上のときだけ番号を付ける", M_RosterNames);
            Add("PlacementController: instanceIdで駒を識別する", M_PlacementController);

            // N. クイーン
            Add("QueenLineRule: 射程（8方向×moveRange・無制限・隅）", N_QueenRange);
            Add("QueenLineRule: 味方・敵による遮蔽と、8方向すべての攻撃", N_QueenBlocking);
            Add("QueenLineRule: ダメージ・撃破・吹き飛ばしなし・状態異常", N_QueenAttack);
            Add("BattleTurnController: クイーンの移動・攻撃・勝利", N_QueenController);

            // O. コインと売却
            Add("EconomySettings: 既定値・負の値・設定の反映", O_EconomySettings);
            Add("RunState: コインの加算・消費・Reset", O_RunStateCoins);
            Add("RunState: 装備の売却", O_RunStateSell);
            Add("BattleTurnController: 撃破で得るコイン", O_ControllerCoins);

            // P. 出撃枠
            Add("出撃枠: InitializeDeploymentの初期化と丸め", P_DeploymentInit);
            Add("出撃枠: TrySetDeployedの成功・失敗", P_TrySetDeployed);
            Add("出撃枠: 死亡・蘇生と出撃枠", P_DeploymentDeathRevive);
            Add("出撃枠: AddDeploymentSlotsとAddToRoster", P_DeploymentSlots);
            Add("出撃枠: CanStartBattle", P_CanStartBattle);
            Add("出撃枠: Resetで初期化される", P_DeploymentReset);

            // Q. 市場
            Add("MarketSettings: 既定値・対象外の駒種・負の値・丸め", Q_MarketSettings);
            Add("MarketGenerator: 品揃えの構成・決定性・重み・乱数状態", Q_MarketGenerator);
            Add("MarketService: 品揃えの保持と購入", Q_MarketServiceBuy);
            Add("MarketService: 品揃えの入れ替え", Q_MarketServiceReroll);
            Add("RunState: 市場と名簿の上限", Q_RunStateMarket);

            // R. 経過時間
            Add("TimeDisplay: Formatの書式", R_TimeDisplay);
            Add("RunState: 経過時間の加算とReset", R_RunStateElapsed);

            // G. KingSkillCatalog
            Add("KingSkillCatalog: id重複なし・前提の存在・コスト・循環なし・全て取得可能", G_Catalog);

            // H. KeyBindings
            Add("KeyBindings: 初期設定の割り当て", () => WithCleanKeyBindings(H_Defaults));
            Add("KeyBindings: Setで同じ内容の他の割り当てが解除される", () => WithCleanKeyBindings(H_SetConflict));
            Add("KeyBindings: Clear・ResetToDefault・Changedイベント", () => WithCleanKeyBindings(H_ClearReset));
            Add("KeyBindings: GetLabel・GetMoveLabelの文字列", () => WithCleanKeyBindings(H_Labels));
            Add("KeyBindings: 保存と再読み込み", () => WithCleanKeyBindings(H_Persistence));

            // I. DropRules
            Add("DropRules: 品質Tierの上限は3", I_DropRules);

            // J. PieceSnapshotFactory
            Add("PieceSnapshotFactory: ComputeMaxActionsがBonusActionsを加味する", J_MaxActions);

            // K. 増援
            Add("増援(EncounterPlan): 後方互換とウェーブの保持", K_PlanCompat);
            Add("増援(EncounterGenerator): 総数とウェーブの分割", K_GenCounts);
            Add("増援(EncounterGenerator): 設定の反映（上限・増加なし・ボス割合・タイミング）", K_GenSettings);
            Add("増援(EncounterGenerator): 体はスカウトと同じHP・攻撃力", K_GenStats);
            Add("増援(EncounterGenerator): 初期の敵の構成は増援の有無で変わらず、決定的", K_GenDeterminism);
            Add("EncounterGenerator: 後のウェーブほど強く、ドロップ品質が上がる", K_GenWaveScaling);
            Add("ReinforcementScheduler: PeekWarningはturn+1の時だけ返す", K_SchedPeekTiming);
            Add("ReinforcementScheduler: 予告のマスは最上段・2段目の空きマスで、再呼び出しで同じ", K_SchedPeekCells);
            Add("ReinforcementScheduler: 予告と実際の出現が一致し、駒が正しく出現する", K_SchedSpawn);
            Add("ReinforcementScheduler: 予告のマスが占有されたら別の空きマスへ出る", K_SchedOccupied);
            Add("ReinforcementScheduler: 予告のマスが占有されたら、予告が別の空きマスに追従する", K_SchedPeekFollowsOccupied);
            Add("ReinforcementScheduler: 空きが無ければ1ターン遅れて出る（捨てない）", K_SchedDelay);
            Add("ReinforcementScheduler: CancelAllで全て取り消される", K_SchedCancel);
            Add("ReinforcementScheduler: 同じseedで同じ結果・spawnRows・nullのウェーブ", K_SchedDeterministic);
            Add("ReinforcementScheduler: 出現した駒のドロップ品質の加算を引ける", K_SchedDropBonus);
            Add("BattleTurnController: 増援が指定ターンのEndPlayerTurn後に出現する", K_ControllerSpawn);
            Add("BattleTurnController: 敗北ではSpawnDueを呼ばない", K_ControllerDefeat);
            Add("BattleTurnController: 盤面の敵を全滅させると増援が取り消されて勝利", K_ControllerVictory);
            Add("BattleTurnController: 増援のドロップ品質の加算が、ドロップ生成に渡る", K_ControllerDropTier);

            // L. 新しい敵の種類（突撃兵・弓兵）
            Add("ArcherTargeting: 8方向の射線・遮蔽・キング優先・HP最小", L_ArcherTargeting);
            Add("ArcherMoveRule: 動かずに撃つ・射線の通るマスへ・近づく", L_ArcherMoveRule);
            Add("AssaultMoveRule: 2マス進む・目標の選択・歩数・迂回", L_AssaultMoveRule);
            Add("EnemyTurnProcessor: 弓兵の射撃と突撃兵の移動攻撃", L_EnemyTurnArcher);
            Add("EncounterGenerator: 突撃兵・弓兵の構成と増援の種類", L_GenComposition);
            Add("EnemyNames・DropRules: 突撃兵・弓兵の値", L_NamesAndDrops);

            return list;
        }

        // ---------------------------------------------------------------
        // 検証用ヘルパー
        // ---------------------------------------------------------------

        private static void Fail(string message)
        {
            throw new TestFailure(message);
        }

        private static void AssertTrue(bool condition, string message)
        {
            if (!condition) Fail(message);
        }

        private static void AssertEqual<T>(T expected, T actual, string message)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
                Fail($"{message}（期待: {expected} / 実際: {actual}）");
        }

        private static void AssertApprox(float expected, float actual, string message, float tolerance = 0.0001f)
        {
            if (Mathf.Abs(expected - actual) > tolerance)
                Fail($"{message}（期待: {expected} / 実際: {actual}）");
        }

        private static void AssertSetEqual(IEnumerable<Vector2Int> expected, IEnumerable<Vector2Int> actual, string message)
        {
            var e = new HashSet<Vector2Int>(expected);
            var a = new List<Vector2Int>(actual);
            var aSet = new HashSet<Vector2Int>(a);
            if (a.Count != aSet.Count) Fail($"{message}（重複した要素がある: {string.Join(",", a)}）");
            if (!e.SetEquals(aSet))
                Fail($"{message}（期待: {string.Join(",", e)} / 実際: {string.Join(",", aSet)}）");
        }

        private static Vector2Int V(int x, int y) => new Vector2Int(x, y);

        private static int Cheb(Vector2Int a, Vector2Int b) =>
            Mathf.Max(Mathf.Abs(a.x - b.x), Mathf.Abs(a.y - b.y));

        private static T NewSO<T>() where T : ScriptableObject
        {
            var so = ScriptableObject.CreateInstance<T>();
            created.Add(so);
            return so;
        }

        private static PieceSnapshot Player(PieceType type, int x, int y, int hp, int attack,
            Dictionary<string, float> modifiers = null)
        {
            return PieceSnapshotFactory.Create(type, true, V(x, y), hp, hp, attack, modifiers, null);
        }

        private static PieceSnapshot Enemy(EnemyArchetype archetype, int x, int y, int hp, int attack,
            IEnumerable<ActiveStatusEffect> effects = null)
        {
            return PieceSnapshotFactory.Create(PieceType.King, false, V(x, y), hp, hp, attack, null, effects, archetype);
        }

        private static Dictionary<string, float> Mods(params (string key, float value)[] pairs)
        {
            var d = new Dictionary<string, float>();
            foreach (var p in pairs) d[p.key] = p.value;
            return d;
        }

        private static EquipmentStatBonus B(EquipmentStatType type, float value)
        {
            return new EquipmentStatBonus { statType = type, value = value };
        }

        private static EquipmentInstance Item(string name, EquipmentRarity rarity, params EquipmentStatBonus[] bonuses)
        {
            return new EquipmentInstance
            {
                itemId = Guid.NewGuid().ToString(),
                itemName = name,
                rarity = rarity,
                bonuses = new List<EquipmentStatBonus>(bonuses)
            };
        }

        // ---------------------------------------------------------------
        // A. BoardState
        // ---------------------------------------------------------------

        private static void A_PlaceAndMove()
        {
            var board = new BoardState(8, 8, V(4, 0));

            var knight = Player(PieceType.Knight, 2, 1, 10, 3);
            board.PlacePiece(knight);
            AssertTrue(board.TryGetPlayerPiece(V(2, 1), out var got), "配置した味方駒を取得できる");
            AssertEqual(knight.instanceId, got.instanceId, "取得した駒のinstanceId");
            AssertTrue(board.IsOccupied(V(2, 1)), "駒のいるマスはIsOccupied");
            AssertTrue(!board.IsOccupied(V(3, 3)), "空きマスはIsOccupiedでない");

            var scout = Enemy(EnemyArchetype.Scout, 3, 3, 5, 2);
            board.PlacePiece(scout);
            AssertTrue(board.IsOccupied(V(3, 3)), "敵のいるマスもIsOccupied");
            AssertTrue(board.TryGetEnemyPiece(V(3, 3), out _), "敵駒を取得できる");
            AssertTrue(!board.TryGetPlayerPiece(V(3, 3), out _), "敵のマスに味方駒は無い");

            board.ApplyMove(true, V(2, 1), V(2, 2));
            AssertTrue(!board.TryGetPlayerPiece(V(2, 1), out _), "移動元から駒が消える");
            AssertTrue(board.TryGetPlayerPiece(V(2, 2), out var moved), "移動先に駒がいる");
            AssertEqual(V(2, 2), moved.position, "移動後のposition");
            AssertEqual(knight.instanceId, moved.instanceId, "移動してもinstanceIdは同じ");

            board.ApplyMove(false, V(3, 3), V(3, 4));
            AssertTrue(!board.IsOccupied(V(3, 3)) && board.IsOccupied(V(3, 4)), "敵駒の移動");

            var king = Player(PieceType.King, 5, 0, 20, 0);
            board.PlacePiece(king);
            AssertEqual(V(5, 0), board.KingPosition, "キングを配置するとKingPositionが更新される");
            board.ApplyMove(true, V(5, 0), V(5, 1));
            AssertEqual(V(5, 1), board.KingPosition, "キングを移動するとKingPositionが更新される");

            AssertTrue(board.IsInBounds(V(0, 0)) && board.IsInBounds(V(7, 7)), "盤面内");
            AssertTrue(!board.IsInBounds(V(-1, 0)) && !board.IsInBounds(V(8, 0)) && !board.IsInBounds(V(0, 8)), "盤面外");

            board.RemovePiece(true, V(2, 2));
            AssertTrue(!board.IsOccupied(V(2, 2)), "RemovePieceで駒が消える");
            AssertEqual(0, board.Graveyard.Count, "RemovePieceは墓地に送らない");

            // TryFindPieceById
            AssertTrue(board.TryFindPieceById(scout.instanceId, out var found, out bool isPlayer, out var pos), "instanceIdで駒を探せる");
            AssertTrue(!isPlayer, "敵側として見つかる");
            AssertEqual(V(3, 4), pos, "見つかった位置");
            AssertEqual(scout.instanceId, found.instanceId, "見つかった駒のid");
            AssertTrue(!board.TryFindPieceById(-12345, out _, out _, out _), "存在しないidは見つからない");
        }

        private static void A_DropNotOccupied()
        {
            var board = new BoardState(8, 8, V(4, 0));
            var item = Item("古びた剣", EquipmentRarity.Common, B(EquipmentStatType.AttackFlat, 1));

            AssertTrue(board.TryPlaceDrop(item, null, V(3, 3), out var entry), "空きマスにドロップを置ける");
            AssertEqual(V(3, 3), entry.position, "ドロップの位置");
            AssertTrue(board.HasDropAt(V(3, 3)), "HasDropAt");
            AssertTrue(!board.IsOccupied(V(3, 3)), "ドロップはIsOccupiedに含まれない");

            // ドロップのあるマスへ駒が移動できる（妨げない）
            board.PlacePiece(Player(PieceType.Rook, 3, 2, 10, 3));
            board.ApplyMove(true, V(3, 2), V(3, 3));
            AssertTrue(board.IsOccupied(V(3, 3)), "ドロップのあるマスに駒が入れる");
            AssertTrue(board.HasDropAt(V(3, 3)), "駒が入ってもドロップは残る（拾得は呼び出し側の責務）");
        }

        private static void A_TryPlaceDrop()
        {
            var item = Item("古びた剣", EquipmentRarity.Common, B(EquipmentStatType.AttackFlat, 1));

            // 空きマス：originにそのまま置く
            var board = new BoardState(8, 8, V(4, 0));
            AssertTrue(board.TryPlaceDrop(item, null, V(3, 3), out var first), "空きマスに置ける");
            AssertEqual(V(3, 3), first.position, "空きならoriginに置く");

            // 既にドロップがあるマス：最寄り（距離1で、x→y順で先の(2,2)）
            AssertTrue(board.TryPlaceDrop(item, null, V(3, 3), out var second), "既にドロップがあるマスを指定しても置ける");
            AssertEqual(V(2, 2), second.position, "最寄りの空きマス（同距離はx→y順）");
            AssertTrue(second.dropId > first.dropId, "dropIdは増える");

            // 駒がいるマス：最寄りの空きマス
            var board2 = new BoardState(8, 8, V(4, 0));
            board2.PlacePiece(Player(PieceType.Knight, 3, 3, 10, 3));
            AssertTrue(board2.TryPlaceDrop(item, null, V(3, 3), out var third), "駒のいるマスが指定でも置ける");
            AssertEqual(V(2, 2), third.position, "駒のいるマスの代わりに最寄りの空きマス");
            AssertTrue(!board2.HasDropAt(V(3, 3)), "駒のいるマスにはドロップを置かない");

            // 空きが無い：false
            var tiny = new BoardState(2, 2, V(0, 0));
            tiny.PlacePiece(Player(PieceType.King, 0, 0, 10, 0));
            tiny.PlacePiece(Player(PieceType.Knight, 1, 0, 10, 3));
            tiny.PlacePiece(Player(PieceType.Rook, 0, 1, 10, 3));
            tiny.PlacePiece(Enemy(EnemyArchetype.Scout, 1, 1, 5, 2));
            AssertTrue(!tiny.TryPlaceDrop(item, null, V(0, 0), out _), "空きマスが無いときはfalse");
            AssertEqual(0, tiny.GetAllDropsOrdered().Count, "失敗したらドロップは増えない");

            // 盤面外のoriginでも盤面内の空きへ置ける／null装備はfalse
            AssertTrue(board.TryPlaceDrop(item, null, V(20, 20), out var outside), "盤面外のoriginでも最寄りの空きへ");
            AssertTrue(board.IsInBounds(outside.position), "置かれた位置は盤面内");
            AssertTrue(!board.TryPlaceDrop(null, null, V(1, 1), out _), "装備がnullならfalse");

            // +1版が保持される
            var boosted = Item("魔法の剣", EquipmentRarity.Rare, B(EquipmentStatType.AttackFlat, 2));
            AssertTrue(board.TryPlaceDrop(item, boosted, V(6, 6), out var withBoost), "+1版付きで置ける");
            AssertTrue(ReferenceEquals(withBoost.boostedItem, boosted), "+1版が保持される");
        }

        private static void A_TryTakeDrop()
        {
            var board = new BoardState(8, 8, V(4, 0));
            var item = Item("古びた剣", EquipmentRarity.Common, B(EquipmentStatType.AttackFlat, 1));
            board.TryPlaceDrop(item, null, V(6, 6), out _);
            board.TryPlaceDrop(item, null, V(1, 5), out _);
            board.TryPlaceDrop(item, null, V(1, 2), out _);

            var ordered = board.GetAllDropsOrdered();
            AssertEqual(3, ordered.Count, "ドロップ3件");
            AssertEqual(V(1, 2), ordered[0].position, "x→y順の1番目");
            AssertEqual(V(1, 5), ordered[1].position, "x→y順の2番目");
            AssertEqual(V(6, 6), ordered[2].position, "x→y順の3番目");

            // 回収中に取り出しても安全（コピーを返している）
            foreach (var drop in ordered)
                AssertTrue(board.TryTakeDrop(drop.position, out _), "回収中にTryTakeDropしても安全");
            AssertEqual(0, board.GetAllDropsOrdered().Count, "全て回収したら空");

            board.TryPlaceDrop(item, null, V(3, 3), out var placed);
            AssertTrue(board.TryTakeDrop(V(3, 3), out var taken), "TryTakeDropで取り出せる");
            AssertEqual(placed.dropId, taken.dropId, "取り出したのは置いたドロップ");
            AssertTrue(!board.HasDropAt(V(3, 3)), "取り出した後はドロップが消える");
            AssertTrue(!board.TryGetDropAt(V(3, 3), out _), "TryGetDropAtも失敗する");
            AssertTrue(!board.TryTakeDrop(V(3, 3), out _), "2回目は取り出せない");
        }

        private static void A_CloneNoDrops()
        {
            var board = new BoardState(8, 8, V(4, 0));
            board.PlacePiece(Player(PieceType.King, 4, 0, 20, 0));
            board.PlacePiece(Player(PieceType.Knight, 2, 1, 10, 3));
            board.PlacePiece(Enemy(EnemyArchetype.Scout, 5, 5, 6, 2));
            board.TryPlaceDrop(Item("古びた剣", EquipmentRarity.Common, B(EquipmentStatType.AttackFlat, 1)), null, V(3, 3), out _);

            var clone = board.Clone();
            AssertTrue(!clone.HasDropAt(V(3, 3)), "Cloneにドロップは複製されない");
            AssertEqual(0, clone.GetAllDropsOrdered().Count, "Cloneのドロップは空");
            AssertTrue(board.HasDropAt(V(3, 3)), "元のドロップは残っている");
            AssertTrue(clone.TryGetPlayerPiece(V(2, 1), out _), "駒は複製される");
            AssertEqual(board.KingPosition, clone.KingPosition, "キングの位置も複製される");
            AssertEqual(board.CurrentTurn, clone.CurrentTurn, "ターン数も複製される");

            // 複製側の変更が本物に影響しない
            clone.ApplyAttack(false, V(5, 5), new AttackOutcome(2, false, null, null, null, null));
            board.TryGetEnemyPiece(V(5, 5), out var original);
            AssertEqual(6, original.currentHp, "複製側のダメージは本物に影響しない");
            clone.TryGetEnemyPiece(V(5, 5), out var cloned);
            AssertEqual(4, cloned.currentHp, "複製側にはダメージが入る");

            // 状態異常のリストも独立している（ディープコピー）
            var effects = new List<OnHitStatusEffect> { new OnHitStatusEffect { type = StatusEffectType.Stun, duration = 2 } };
            clone.ApplyAttack(false, V(5, 5), new AttackOutcome(0, false, effects, null, null, null));
            board.TryGetEnemyPiece(V(5, 5), out original);
            AssertEqual(0, original.statusEffects.Count, "複製側の状態異常は本物に影響しない");

            clone.ApplyMove(true, V(2, 1), V(2, 2));
            AssertTrue(board.TryGetPlayerPiece(V(2, 1), out _), "複製側の移動は本物に影響しない");
        }

        private static void A_LethalAttackGraveyard()
        {
            var board = new BoardState(8, 8, V(4, 0));
            var knight = Player(PieceType.Knight, 2, 1, 3, 3);
            board.PlacePiece(knight);

            AssertTrue(!board.WasDefeatedThisBattle(knight.instanceId), "倒される前は墓地に無い");

            board.ApplyAttack(true, V(2, 1), new AttackOutcome(5, true, null, null, null, null));

            AssertTrue(!board.IsOccupied(V(2, 1)), "致死の攻撃で盤面から消える");
            AssertTrue(!board.TryGetPlayerPiece(V(2, 1), out _), "味方駒として取得できない");
            AssertEqual(1, board.Graveyard.Count, "墓地に1件入る");
            AssertEqual(knight.instanceId, board.Graveyard[0].instanceId, "墓地のinstanceId");
            AssertEqual(PieceType.Knight, board.Graveyard[0].pieceType, "墓地のpieceType");
            AssertEqual(board.CurrentTurn, board.Graveyard[0].turnDefeated, "墓地のturnDefeated");
            AssertTrue(board.WasDefeatedThisBattle(knight.instanceId), "WasDefeatedThisBattle");
            AssertTrue(!board.TryFindPieceById(knight.instanceId, out _, out _, out _), "TryFindPieceByIdで見つからない");

            // 敵が倒された場合も墓地リストに入る（実装どおり）。存在しないマスへの致死攻撃は何もしない
            board.ApplyAttack(true, V(7, 7), new AttackOutcome(5, true, null, null, null, null));
            AssertEqual(1, board.Graveyard.Count, "空きマスへの致死攻撃で墓地は増えない");
        }

        private static void A_NonLethalAttack()
        {
            var board = new BoardState(8, 8, V(4, 0));
            var scout = Enemy(EnemyArchetype.Scout, 5, 5, 6, 2);
            board.PlacePiece(scout);

            var stun = new List<OnHitStatusEffect>
            {
                new OnHitStatusEffect { type = StatusEffectType.Stun, duration = 2, magnitude = 0f }
            };
            board.ApplyAttack(false, V(5, 5), new AttackOutcome(2, false, stun, V(5, 6), null, null));

            AssertTrue(!board.IsOccupied(V(5, 5)), "吹き飛ばしで元のマスが空く");
            AssertTrue(board.TryGetEnemyPiece(V(5, 6), out var moved), "吹き飛ばし先に敵がいる");
            AssertEqual(4, moved.currentHp, "ダメージが反映されたまま移動する");
            AssertEqual(1, moved.statusEffects.Count, "状態異常が付与される");
            AssertEqual(StatusEffectType.Stun, moved.statusEffects[0].type, "付与された状態異常の種類");
            AssertEqual(2, moved.statusEffects[0].remainingTurns, "付与された残りターン");
            AssertEqual(0, moved.statusEffects[0].appliedTurn, "付与ターン");

            // 同種の再付与：重複させず、残りターン・強さを更新し、付与ターンは据え置く
            var board2 = new BoardState(8, 8, V(4, 0));
            board2.PlacePiece(Enemy(EnemyArchetype.Scout, 5, 5, 20, 2));
            var slow1 = new List<OnHitStatusEffect>
            {
                new OnHitStatusEffect { type = StatusEffectType.Slow, duration = 3, magnitude = 1f }
            };
            board2.ApplyAttack(false, V(5, 5), new AttackOutcome(1, false, slow1, null, null, null));
            board2.AdvanceTurn();
            board2.TryGetEnemyPiece(V(5, 5), out var afterTick);
            AssertEqual(2, afterTick.statusEffects[0].remainingTurns, "1ターン経過で残りが減る");

            var slow2 = new List<OnHitStatusEffect>
            {
                new OnHitStatusEffect { type = StatusEffectType.Slow, duration = 5, magnitude = 2f }
            };
            board2.ApplyAttack(false, V(5, 5), new AttackOutcome(1, false, slow2, null, null, null));
            board2.TryGetEnemyPiece(V(5, 5), out var refreshed);
            AssertEqual(1, refreshed.statusEffects.Count, "同種の状態異常は重複しない");
            AssertEqual(5, refreshed.statusEffects[0].remainingTurns, "残りターンは大きい方に更新");
            AssertApprox(2f, refreshed.statusEffects[0].magnitude, "強さは大きい方に更新");
            AssertEqual(0, refreshed.statusEffects[0].appliedTurn, "付与ターンは据え置き");

            // 異なる種類は別枠で付与される
            board2.ApplyAttack(false, V(5, 5), new AttackOutcome(0, false, stun, null, null, null));
            board2.TryGetEnemyPiece(V(5, 5), out var both);
            AssertEqual(2, both.statusEffects.Count, "別の種類は別に付与される");
        }

        private static void A_AdvanceTurn()
        {
            var board = new BoardState(8, 8, V(4, 0));

            var knight = Player(PieceType.Knight, 2, 1, 10, 3, Mods(("BonusActions", 1f)));
            board.PlacePiece(knight);
            var rook = Player(PieceType.Rook, 3, 1, 10, 3);
            board.PlacePiece(rook);

            // 行動を使い切った状態にする
            knight.actionsLeft = 0;
            board.SetPlayerPiece(V(2, 1), knight);
            rook.actionsLeft = 0;
            board.SetPlayerPiece(V(3, 1), rook);

            var shortEffect = new[] { new ActiveStatusEffect { type = StatusEffectType.Stun, remainingTurns = 1 } };
            var longEffect = new[] { new ActiveStatusEffect { type = StatusEffectType.Slow, remainingTurns = 3, magnitude = 1f } };
            board.PlacePiece(Enemy(EnemyArchetype.Scout, 6, 6, 5, 2, shortEffect));
            board.PlacePiece(Enemy(EnemyArchetype.Boss, 5, 6, 5, 2, longEffect));

            board.AdvanceTurn();

            AssertEqual(1, board.CurrentTurn, "ターン数が+1");
            board.TryGetPlayerPiece(V(2, 1), out var k);
            board.TryGetPlayerPiece(V(3, 1), out var r);
            AssertEqual(2, k.actionsLeft, "BonusActions+1の駒は行動回数2に戻る");
            AssertEqual(1, r.actionsLeft, "通常の駒は行動回数1に戻る");

            board.TryGetEnemyPiece(V(6, 6), out var expired);
            AssertEqual(0, expired.statusEffects.Count, "残り1ターンの状態異常は期限切れで除去される");
            board.TryGetEnemyPiece(V(5, 6), out var ticking);
            AssertEqual(1, ticking.statusEffects.Count, "残りがある状態異常は残る");
            AssertEqual(2, ticking.statusEffects[0].remainingTurns, "残りターンが1減る");
        }

        // ---------------------------------------------------------------
        // B. 各ルール
        // ---------------------------------------------------------------

        private static KnightMovementPatternSO NewKnightPattern(int maxL, float rate)
        {
            var p = NewSO<KnightMovementPatternSO>();
            p.maxLMultiplier = maxL;
            p.distanceBonusRate = rate;
            return p;
        }

        private static void B_KnightDashRange()
        {
            var rule = new KnightDashRule();
            var board = new BoardState(8, 8, V(4, 0));
            var knight = Player(PieceType.Knight, 3, 3, 10, 4);

            var pattern = NewKnightPattern(1, 0f);
            var tier1 = new List<Vector2Int>
            {
                V(4, 5), V(5, 4), V(5, 2), V(4, 1), V(2, 1), V(1, 2), V(1, 4), V(2, 5)
            };
            AssertSetEqual(tier1, rule.GetMovableTiles(knight, board, pattern), "最大段1：標準L字の8マスだけ");

            // 突進距離+1（statModifiers）で2倍L字が解放される。盤面内の2倍L字は4マス
            var boosted = Player(PieceType.Knight, 3, 3, 10, 4, Mods(("DashRangeBonus", 1f)));
            var tier12 = new List<Vector2Int>(tier1) { V(5, 7), V(7, 5), V(7, 1), V(1, 7) };
            AssertSetEqual(tier12, rule.GetMovableTiles(boosted, board, pattern), "DashRangeBonus=1：2倍L字も列挙される");

            // 0.9は整数に切り捨て（0）
            var fractional = Player(PieceType.Knight, 3, 3, 10, 4, Mods(("DashRangeBonus", 0.9f)));
            AssertSetEqual(tier1, rule.GetMovableTiles(fractional, board, pattern), "DashRangeBonus=0.9は切り捨てで2倍L字なし");

            // パターン側のmaxLMultiplier=2でも2倍L字が出る
            var pattern2 = NewKnightPattern(2, 0f);
            AssertSetEqual(tier12, rule.GetMovableTiles(knight, board, pattern2), "maxLMultiplier=2でも2倍L字が出る");

            // 移動先に駒がいれば除外、攻撃対象は敵のみ
            board.PlacePiece(Player(PieceType.Rook, 4, 5, 10, 3));      // 味方：移動も攻撃も不可
            board.PlacePiece(Enemy(EnemyArchetype.Scout, 5, 4, 5, 2));  // 敵：移動不可・攻撃可（段1）
            board.PlacePiece(Enemy(EnemyArchetype.Scout, 5, 7, 5, 2));  // 敵：段2
            var movable = rule.GetMovableTiles(boosted, board, pattern);
            AssertTrue(!movable.Contains(V(4, 5)), "味方のいるマスへは移動できない");
            AssertTrue(!movable.Contains(V(5, 4)), "敵のいるマスへは移動できない");
            AssertTrue(!movable.Contains(V(5, 7)), "敵のいる2段目のマスへは移動できない");

            var attackable1 = rule.GetAttackableTiles(knight, board, pattern);
            AssertSetEqual(new[] { V(5, 4) }, attackable1, "最大段1：攻撃できるのは1段目の敵だけ（味方・2段目は不可）");
            var attackable2 = rule.GetAttackableTiles(boosted, board, pattern);
            AssertSetEqual(new[] { V(5, 4), V(5, 7) }, attackable2, "DashRangeBonus=1：2段目の敵も攻撃できる");
        }

        private static void B_KnightTierDamage()
        {
            var rule = new KnightDashRule();
            var board = new BoardState(8, 8, V(4, 0));
            var pattern = NewKnightPattern(1, 0.5f);
            var attacker = Player(PieceType.Knight, 3, 3, 10, 4, Mods(("DashRangeBonus", 1f)));

            var near = Enemy(EnemyArchetype.Scout, 4, 5, 100, 2);   // 1段目 (+1,+2)
            var far = Enemy(EnemyArchetype.Scout, 5, 7, 100, 2);    // 2段目 (+2,+4)

            int damage1 = rule.ExecuteAttack(attacker, near, board, pattern).damage;
            int damage2 = rule.ExecuteAttack(attacker, far, board, pattern).damage;

            AssertEqual(6, damage1, "1段目のダメージ = round(4 × (1 + 0.5 × 1))");
            AssertEqual(8, damage2, "2段目のダメージ = round(4 × (1 + 0.5 × 2))");
            AssertTrue(damage2 > damage1, "2段目のダメージが1段目より大きい");

            // 距離ボーナスが0なら段数によらず同じ
            var flat = NewKnightPattern(1, 0f);
            AssertEqual(4, rule.ExecuteAttack(attacker, near, board, flat).damage, "距離ボーナス0：1段目は基礎攻撃力");
            AssertEqual(4, rule.ExecuteAttack(attacker, far, board, flat).damage, "距離ボーナス0：2段目も基礎攻撃力");
        }

        private static void B_KnightDistanceBonusAdditive()
        {
            var rule = new KnightDashRule();
            var board = new BoardState(8, 8, V(4, 0));
            var target = Enemy(EnemyArchetype.Scout, 4, 5, 100, 2); // 1段目

            var patternBase = NewKnightPattern(1, 0.25f);
            var patternZero = NewKnightPattern(1, 0f);

            var noMod = Player(PieceType.Knight, 3, 3, 10, 4);
            var withMod = Player(PieceType.Knight, 3, 3, 10, 4, Mods(("DistanceBonusRate", 0.25f)));
            var bigMod = Player(PieceType.Knight, 3, 3, 10, 4, Mods(("DistanceBonusRate", 0.5f)));

            AssertEqual(5, rule.ExecuteAttack(noMod, target, board, patternBase).damage, "基礎0.25のみ：round(4×1.25)=5");
            AssertEqual(6, rule.ExecuteAttack(withMod, target, board, patternBase).damage, "基礎0.25＋装備0.25＝0.5：round(4×1.5)=6（加算）");
            AssertEqual(6, rule.ExecuteAttack(bigMod, target, board, patternZero).damage, "基礎0＋装備0.5＝0.5：6");
            AssertEqual(4, rule.ExecuteAttack(noMod, target, board, patternZero).damage, "基礎0・装備なし：4");

            // 装備の補正は基礎値（SO）を書き換えない
            AssertApprox(0.25f, patternBase.distanceBonusRate, "SOの基礎値は変わらない");
        }

        private static void B_KnightPursuit()
        {
            var rule = new KnightDashRule();
            var board = new BoardState(8, 8, V(4, 0));
            var pattern = NewKnightPattern(1, 0f);
            var attacker = Player(PieceType.Knight, 3, 3, 10, 4);

            var survives = Enemy(EnemyArchetype.Scout, 4, 5, 5, 2);
            var outcomeLive = rule.ExecuteAttack(attacker, survives, board, pattern);
            AssertTrue(!outcomeLive.targetDefeated, "HP5に4ダメージでは倒れない");
            AssertTrue(!outcomeLive.PursuitMoveAvailable, "倒れなければ追撃移動はない");

            var dies = Enemy(EnemyArchetype.Scout, 4, 5, 4, 2);
            var outcomeKill = rule.ExecuteAttack(attacker, dies, board, pattern);
            AssertTrue(outcomeKill.targetDefeated, "HP4に4ダメージで倒れる");
            AssertTrue(outcomeKill.PursuitMoveAvailable, "撃破で追撃移動が可能");
            AssertEqual(1, outcomeKill.pursuitMoveCandidates.Count, "追撃先は1マス");
            AssertEqual(V(4, 5), outcomeKill.pursuitMoveCandidates[0], "追撃先は撃破したマス");

            // On Hit Effectsの定義が付与される
            pattern.onHitEffects.Add(new OnHitStatusEffect { type = StatusEffectType.Stun, duration = 1 });
            var withStun = rule.ExecuteAttack(attacker, survives, board, pattern);
            AssertEqual(1, withStun.appliedEffects.Count, "スタン付与が結果に含まれる");
            AssertEqual(StatusEffectType.Stun, withStun.appliedEffects[0].type, "付与される種類");
        }

        private static RookMovementPatternSO NewRookPattern(float chance, int distance = 1)
        {
            var p = NewSO<RookMovementPatternSO>();
            p.knockbackChance = chance;
            p.knockbackDistance = distance;
            p.moveRange = 0;
            return p;
        }

        private static void B_RookKnockbackZero()
        {
            var rule = new RookLineRule();
            var board = new BoardState(8, 8, V(4, 0));
            var rook = Player(PieceType.Rook, 3, 3, 10, 3);
            var target = Enemy(EnemyArchetype.Scout, 3, 5, 10, 2);
            board.PlacePiece(target);
            var pattern = NewRookPattern(0f);

            for (int i = 0; i < 200; i++)
            {
                var outcome = rule.ExecuteAttack(rook, target, board, pattern);
                AssertTrue(!outcome.KnockbackOccurred, "吹き飛ばし確率0では発生しない");
                AssertEqual(3, outcome.damage, "ダメージは与える");
                AssertTrue(!outcome.targetDefeated, "HP10に3ダメージでは倒れない");
            }
        }

        private static void B_RookKnockbackOne()
        {
            var rule = new RookLineRule();
            var board = new BoardState(8, 8, V(4, 0));
            var rook = Player(PieceType.Rook, 3, 3, 10, 3);
            var target = Enemy(EnemyArchetype.Scout, 3, 5, 10, 2);
            board.PlacePiece(target);
            var pattern = NewRookPattern(1f);

            // Random.valueは[0,1]なので、確率1でも理論上ごくまれに外れうる。回数を抑えて確認する
            for (int i = 0; i < 50; i++)
            {
                var outcome = rule.ExecuteAttack(rook, target, board, pattern);
                AssertTrue(outcome.KnockbackOccurred, "吹き飛ばし確率1：倒さなかった攻撃で発生する");
                AssertEqual(V(3, 6), outcome.knockbackDestination.Value, "攻撃方向に1マス");
            }

            // 吹き飛ばし先が塞がっていれば発生しない
            board.PlacePiece(Enemy(EnemyArchetype.Scout, 3, 6, 10, 2));
            var blocked = rule.ExecuteAttack(rook, target, board, pattern);
            AssertTrue(!blocked.KnockbackOccurred, "吹き飛ばし先が塞がっていれば発生しない");

            // 盤面の端
            var edgeBoard = new BoardState(8, 8, V(4, 0));
            var edgeTarget = Enemy(EnemyArchetype.Scout, 3, 7, 10, 2);
            edgeBoard.PlacePiece(edgeTarget);
            var edge = rule.ExecuteAttack(Player(PieceType.Rook, 3, 3, 10, 3), edgeTarget, edgeBoard, pattern);
            AssertTrue(!edge.KnockbackOccurred, "盤面の端では吹き飛ばせない");

            // 敵を倒した攻撃では発生しない
            var weak = Enemy(EnemyArchetype.Scout, 3, 5, 3, 2);
            for (int i = 0; i < 50; i++)
            {
                var outcome = rule.ExecuteAttack(rook, weak, new BoardState(8, 8, V(4, 0)), pattern);
                AssertTrue(outcome.targetDefeated, "HP3に3ダメージで倒れる");
                AssertTrue(!outcome.KnockbackOccurred, "倒した攻撃では吹き飛ばしは発生しない");
            }

            // 横方向の吹き飛ばし
            var sideBoard = new BoardState(8, 8, V(4, 0));
            var sideTarget = Enemy(EnemyArchetype.Scout, 1, 3, 10, 2);
            sideBoard.PlacePiece(sideTarget);
            var side = rule.ExecuteAttack(rook, sideTarget, sideBoard, pattern);
            AssertEqual(V(0, 3), side.knockbackDestination.Value, "左方向の吹き飛ばし");
        }

        private static void B_RookLines()
        {
            var rule = new RookLineRule();
            var board = new BoardState(8, 8, V(4, 0));
            var rook = Player(PieceType.Rook, 3, 3, 10, 3);
            board.PlacePiece(Player(PieceType.Bishop, 3, 6, 10, 3));      // 上方向の自駒：(3,6)で遮る
            board.PlacePiece(Enemy(EnemyArchetype.Scout, 6, 3, 5, 2));    // 右方向の敵
            board.PlacePiece(Enemy(EnemyArchetype.Scout, 7, 3, 5, 2));    // 手前の敵に遮られる
            var pattern = NewRookPattern(0f);

            var movable = rule.GetMovableTiles(rook, board, pattern);
            var expected = new List<Vector2Int>
            {
                V(3, 4), V(3, 5),                      // 上（自駒で止まる）
                V(3, 2), V(3, 1), V(3, 0),             // 下
                V(2, 3), V(1, 3), V(0, 3),             // 左
                V(4, 3), V(5, 3)                       // 右（敵の手前まで）
            };
            AssertSetEqual(expected, movable, "ルークの移動可能マス");
            AssertSetEqual(new[] { V(6, 3) }, rule.GetAttackableTiles(rook, board, pattern), "攻撃対象は射線上で最初の敵だけ");

            // 射程制限
            pattern.moveRange = 2;
            var limited = rule.GetMovableTiles(rook, board, pattern);
            AssertTrue(!limited.Contains(V(3, 0)) && limited.Contains(V(3, 1)), "moveRange=2：2マスまで");
            AssertEqual(0, rule.GetAttackableTiles(rook, board, pattern).Count, "射程外の敵は攻撃できない");
        }

        private static PawnMovementPatternSO NewPawnPattern()
        {
            var p = NewSO<PawnMovementPatternSO>();
            p.star2MoveRange = 2;
            p.star2AttackRange = 2;
            return p;
        }

        private static void B_PawnRank1()
        {
            var rule = new PawnAdvanceRule();
            var pattern = NewPawnPattern();
            var pawn = Player(PieceType.Pawn, 3, 3, 10, 3);
            AssertEqual(1, pawn.rank, "初期のrankは1");

            var board = new BoardState(8, 8, V(4, 0));
            AssertSetEqual(new[] { V(3, 4) }, rule.GetMovableTiles(pawn, board, pattern), "前に1マス");
            AssertEqual(0, rule.GetAttackableTiles(pawn, board, pattern).Count, "敵がいなければ攻撃対象なし");

            board.PlacePiece(Enemy(EnemyArchetype.Scout, 3, 4, 5, 2));   // 真正面：移動を塞ぎ、攻撃対象にはならない
            board.PlacePiece(Enemy(EnemyArchetype.Scout, 2, 4, 5, 2));   // 斜め前左
            board.PlacePiece(Enemy(EnemyArchetype.Scout, 4, 4, 5, 2));   // 斜め前右
            board.PlacePiece(Enemy(EnemyArchetype.Scout, 2, 5, 5, 2));   // 2マス先：対象外
            AssertEqual(0, rule.GetMovableTiles(pawn, board, pattern).Count, "前が塞がっていれば移動できない");
            AssertSetEqual(new[] { V(2, 4), V(4, 4) }, rule.GetAttackableTiles(pawn, board, pattern), "斜め前の2マス");

            // 盤面の端：前が盤面外
            var top = Player(PieceType.Pawn, 3, 7, 10, 3);
            AssertEqual(0, rule.GetMovableTiles(top, board, pattern).Count, "盤面の端では前に進めない");

            // 斜め前に味方がいても攻撃対象にならない
            var board2 = new BoardState(8, 8, V(4, 0));
            board2.PlacePiece(Player(PieceType.Rook, 2, 4, 10, 3));
            AssertEqual(0, rule.GetAttackableTiles(pawn, board2, pattern).Count, "味方は攻撃対象でない");

            // ダメージ
            var outcome = rule.ExecuteAttack(pawn, Enemy(EnemyArchetype.Scout, 2, 4, 3, 2), board, pattern);
            AssertEqual(3, outcome.damage, "ダメージ＝攻撃力");
            AssertTrue(outcome.targetDefeated, "HP3に3ダメージで倒れる");
        }

        private static void B_PawnRank2Move()
        {
            var rule = new PawnAdvanceRule();
            var pattern = NewPawnPattern();
            var pawn = Player(PieceType.Pawn, 3, 3, 10, 3);
            pawn.rank = 2;

            var board = new BoardState(8, 8, V(4, 0));
            var expected = new List<Vector2Int>
            {
                V(3, 4), V(3, 5),   // 前
                V(2, 3), V(1, 3),   // 左
                V(4, 3), V(5, 3)    // 右
            };
            var movable = rule.GetMovableTiles(pawn, board, pattern);
            AssertSetEqual(expected, movable, "★2：前・左・右に最大2マス");
            AssertTrue(!movable.Contains(V(3, 2)) && !movable.Contains(V(3, 1)), "後退はしない");

            // 距離はパターンの値に従う
            pattern.star2MoveRange = 1;
            AssertSetEqual(new[] { V(3, 4), V(2, 3), V(4, 3) }, rule.GetMovableTiles(pawn, board, pattern), "star2MoveRange=1なら1マス");
            pattern.star2MoveRange = 2;

            // 途中に駒があれば止まる
            board.PlacePiece(Player(PieceType.Rook, 3, 5, 10, 3));       // 前の2マス目に味方
            board.PlacePiece(Enemy(EnemyArchetype.Scout, 1, 3, 5, 2));   // 左の2マス目に敵
            board.PlacePiece(Player(PieceType.Bishop, 4, 3, 10, 3));     // 右の1マス目に味方
            var blocked = rule.GetMovableTiles(pawn, board, pattern);
            AssertSetEqual(new[] { V(3, 4), V(2, 3) }, blocked, "前は味方の手前まで、左は敵の手前まで、右は塞がれて0");

            // 盤面の端
            var edge = Player(PieceType.Pawn, 0, 6, 10, 3);
            edge.rank = 2;
            var edgeMovable = rule.GetMovableTiles(edge, new BoardState(8, 8, V(4, 0)), pattern);
            AssertSetEqual(new[] { V(0, 7), V(1, 6), V(2, 6) }, edgeMovable, "盤面の端では範囲内だけ");
        }

        private static void B_PawnRank2Attack()
        {
            var rule = new PawnAdvanceRule();
            var pattern = NewPawnPattern();
            var pawn = Player(PieceType.Pawn, 3, 3, 10, 3);
            pawn.rank = 2;

            var board = new BoardState(8, 8, V(4, 0));
            board.PlacePiece(Enemy(EnemyArchetype.Scout, 3, 5, 5, 2));   // 前2マス
            board.PlacePiece(Enemy(EnemyArchetype.Scout, 2, 4, 5, 2));   // 斜め前左1マス
            board.PlacePiece(Enemy(EnemyArchetype.Scout, 5, 5, 5, 2));   // 斜め前右2マス
            board.PlacePiece(Enemy(EnemyArchetype.Scout, 3, 2, 5, 2));   // 後ろ：対象外
            board.PlacePiece(Enemy(EnemyArchetype.Scout, 4, 3, 5, 2));   // 真横：対象外
            AssertSetEqual(new[] { V(3, 5), V(2, 4), V(5, 5) }, rule.GetAttackableTiles(pawn, board, pattern),
                "前・斜め前左・斜め前右の3方向に最大2マス先まで");

            // 3マス先は届かない
            var far = new BoardState(8, 8, V(4, 0));
            far.PlacePiece(Enemy(EnemyArchetype.Scout, 3, 6, 5, 2));
            far.PlacePiece(Enemy(EnemyArchetype.Scout, 6, 6, 5, 2));
            AssertEqual(0, rule.GetAttackableTiles(pawn, far, pattern).Count, "3マス先は届かない");

            // 射線上で最初に当たる敵だけ
            var first = new BoardState(8, 8, V(4, 0));
            first.PlacePiece(Enemy(EnemyArchetype.Scout, 3, 4, 5, 2));
            first.PlacePiece(Enemy(EnemyArchetype.Scout, 3, 5, 5, 2));
            AssertSetEqual(new[] { V(3, 4) }, rule.GetAttackableTiles(pawn, first, pattern), "手前の敵だけが対象");

            // 途中に別の駒（味方）があれば遮られる
            var blocked = new BoardState(8, 8, V(4, 0));
            blocked.PlacePiece(Player(PieceType.Rook, 4, 4, 10, 3));
            blocked.PlacePiece(Enemy(EnemyArchetype.Scout, 5, 5, 5, 2));
            blocked.PlacePiece(Player(PieceType.Bishop, 3, 4, 10, 3));
            blocked.PlacePiece(Enemy(EnemyArchetype.Scout, 3, 5, 5, 2));
            AssertEqual(0, rule.GetAttackableTiles(pawn, blocked, pattern).Count, "味方に遮られた射線の敵は攻撃できない");

            // 距離はパターンの値に従う
            pattern.star2AttackRange = 1;
            AssertSetEqual(new[] { V(2, 4) }, rule.GetAttackableTiles(pawn, board, pattern), "star2AttackRange=1なら1マス先だけ");
        }

        // ---------------------------------------------------------------
        // C. EnemyTurnProcessor
        // ---------------------------------------------------------------

        private static EnemyTurnProcessor NewProcessor(int kingDamage)
        {
            var pattern = NewSO<ChaseNearestMovementPatternSO>();
            pattern.kingDamage = kingDamage;
            var rules = new Dictionary<EnemyArchetype, IEnemyMoveRule>
            {
                { EnemyArchetype.Scout, new ChaseNearestMoveRule() }
            };
            var patterns = new Dictionary<EnemyArchetype, EnemyMovementPatternSO>
            {
                { EnemyArchetype.Scout, pattern }
            };
            return new EnemyTurnProcessor(rules, patterns);
        }

        private static BoardState NewBoardWithKing(int kingHp)
        {
            var board = new BoardState(8, 8, V(4, 0));
            board.PlacePiece(Player(PieceType.King, 4, 0, kingHp, 0));
            return board;
        }

        private static void C_AttackKing()
        {
            // 既に隣接している
            var board = NewBoardWithKing(20);
            board.PlacePiece(Enemy(EnemyArchetype.Scout, 5, 1, 5, 2));
            var result = NewProcessor(3).Process(board);

            board.TryGetPlayerPiece(V(4, 0), out var king);
            AssertEqual(17, king.currentHp, "キングが kingDamage(3) を受ける");
            AssertEqual(1, result.actions.Count, "行動は1件");
            var action = result.actions[0];
            AssertTrue(action.attackedKing, "キングを攻撃した");
            AssertEqual(V(4, 0), action.targetPosition.Value, "対象はキングのマス");
            AssertEqual(3, action.damage, "ダメージはkingDamage");
            AssertTrue(!result.kingDefeated, "キングは倒れていない");
            AssertTrue(!result.allPiecesDefeated, "駒がいなかったのでallPiecesDefeatedはfalse");

            // 敵の攻撃力ではなくkingDamageが使われる
            AssertTrue(action.damage != 5, "敵の攻撃力(2)ではなくkingDamageが使われる");

            // 距離2から移動して隣接→攻撃
            var board2 = NewBoardWithKing(20);
            board2.PlacePiece(Enemy(EnemyArchetype.Scout, 4, 2, 5, 2));
            var result2 = NewProcessor(3).Process(board2);
            AssertTrue(result2.actions[0].moveDestination.HasValue, "移動する");
            AssertEqual(1, Cheb(result2.actions[0].moveDestination.Value, V(4, 0)), "移動後はキングに隣接");
            AssertTrue(result2.actions[0].attackedKing, "移動後にキングを攻撃する");
            board2.TryGetPlayerPiece(V(4, 0), out var king2);
            AssertEqual(17, king2.currentHp, "移動後の攻撃でHPが減る");

            // キングが倒れる
            var board3 = NewBoardWithKing(3);
            board3.PlacePiece(Enemy(EnemyArchetype.Scout, 5, 1, 5, 2));
            var result3 = NewProcessor(3).Process(board3);
            AssertTrue(result3.kingDefeated, "HP3のキングがkingDamage3で倒れる");
            AssertTrue(result3.actions[0].targetDefeated, "記録にも倒れたと残る");
        }

        private static void C_AttackWeakest()
        {
            // キングから遠い(4,4)。隣接するのは(3,4)のナイトと(5,4)のルーク
            var board = NewBoardWithKing(20);
            board.PlacePiece(Player(PieceType.Knight, 3, 4, 8, 3));
            board.PlacePiece(Player(PieceType.Rook, 5, 4, 5, 3));
            board.PlacePiece(Enemy(EnemyArchetype.Scout, 4, 4, 5, 2));

            var result = NewProcessor(3).Process(board);
            var action = result.actions[0];
            AssertTrue(!action.attackedKing, "キングは攻撃しない");
            AssertEqual(V(5, 4), action.targetPosition.Value, "HPが最も低いルークを攻撃");
            AssertEqual(2, action.damage, "駒へのダメージは敵の攻撃力");
            board.TryGetPlayerPiece(V(5, 4), out var rook);
            board.TryGetPlayerPiece(V(3, 4), out var knight);
            AssertEqual(3, rook.currentHp, "ルークのHPが減る");
            AssertEqual(8, knight.currentHp, "ナイトのHPは変わらない");
            board.TryGetPlayerPiece(V(4, 0), out var king);
            AssertEqual(20, king.currentHp, "キングのHPは変わらない");

            // HPが同値なら座標順（x→y）で先の駒
            var tie = NewBoardWithKing(20);
            tie.PlacePiece(Player(PieceType.Knight, 3, 4, 5, 3));
            tie.PlacePiece(Player(PieceType.Rook, 5, 4, 5, 3));
            tie.PlacePiece(Enemy(EnemyArchetype.Scout, 4, 4, 5, 2));
            var tieResult = NewProcessor(3).Process(tie);
            AssertEqual(V(3, 4), tieResult.actions[0].targetPosition.Value, "同値は座標順で先の駒");

            // 隣接する駒が無ければ攻撃しない
            var none = NewBoardWithKing(20);
            none.PlacePiece(Player(PieceType.Knight, 1, 1, 8, 3));
            none.PlacePiece(Enemy(EnemyArchetype.Scout, 6, 6, 5, 2));
            var noneResult = NewProcessor(3).Process(none);
            AssertTrue(!noneResult.actions[0].targetPosition.HasValue, "隣接する駒がなければ攻撃しない");
            AssertTrue(noneResult.actions[0].moveDestination.HasValue, "最寄りの駒へ向かって移動する");
        }

        private static void C_KingPriority()
        {
            // (4,1)はキングに隣接し、(3,1)のナイトにも隣接する。キングが優先される
            var board = NewBoardWithKing(20);
            board.PlacePiece(Player(PieceType.Knight, 3, 1, 1, 3));
            board.PlacePiece(Enemy(EnemyArchetype.Scout, 4, 1, 5, 2));
            var result = NewProcessor(3).Process(board);

            AssertTrue(result.actions[0].attackedKing, "キングに隣接していればキングを優先");
            board.TryGetPlayerPiece(V(3, 1), out var knight);
            AssertEqual(1, knight.currentHp, "ナイトは攻撃されない");
        }

        private static void C_Stunned()
        {
            var stun = new[] { new ActiveStatusEffect { type = StatusEffectType.Stun, remainingTurns = 1 } };
            var board = NewBoardWithKing(20);
            board.PlacePiece(Enemy(EnemyArchetype.Scout, 5, 1, 5, 2, stun));   // キングに隣接
            var result = NewProcessor(3).Process(board);

            AssertEqual(1, result.actions.Count, "行動記録は1件");
            AssertTrue(result.actions[0].wasStunned, "スタンされている");
            AssertTrue(!result.actions[0].attackedKing, "キングを攻撃しない");
            AssertTrue(!result.actions[0].moveDestination.HasValue, "移動しない");
            board.TryGetPlayerPiece(V(4, 0), out var king);
            AssertEqual(20, king.currentHp, "キングのHPは変わらない");

            // 遠くのスタン敵は動かない
            var board2 = NewBoardWithKing(20);
            board2.PlacePiece(Enemy(EnemyArchetype.Scout, 6, 6, 5, 2, stun));
            NewProcessor(3).Process(board2);
            AssertTrue(board2.TryGetEnemyPiece(V(6, 6), out _), "スタン中の敵は位置を変えない");

            // 残りターン0のスタンは効かない
            var expired = new[] { new ActiveStatusEffect { type = StatusEffectType.Stun, remainingTurns = 0 } };
            var board3 = NewBoardWithKing(20);
            board3.PlacePiece(Enemy(EnemyArchetype.Scout, 5, 1, 5, 2, expired));
            var result3 = NewProcessor(3).Process(board3);
            AssertTrue(!result3.actions[0].wasStunned, "残り0のスタンは無効");
        }

        private static void C_Slow()
        {
            var slow = new[] { new ActiveStatusEffect { type = StatusEffectType.Slow, remainingTurns = 5, magnitude = 1f, appliedTurn = 0 } };
            var board = NewBoardWithKing(20);
            board.PlacePiece(Enemy(EnemyArchetype.Scout, 4, 4, 5, 2, slow));
            var processor = NewProcessor(3);

            // ターン0：付与ターンから数えて(1+1)ターンに1回しか移動できない。0%2==0なので移動を飛ばす
            var turn0 = processor.Process(board);
            AssertTrue(!turn0.actions[0].moveDestination.HasValue, "スロウ：移動を飛ばすターンは動かない");
            AssertTrue(board.TryGetEnemyPiece(V(4, 4), out _), "位置は変わらない");

            // ターン1：1%2!=0なので移動する
            board.AdvanceTurn();
            var turn1 = processor.Process(board);
            AssertTrue(turn1.actions[0].moveDestination.HasValue, "スロウ：次のターンは移動する");

            // キングに隣接していれば、スロウでも攻撃は行う
            var near = NewBoardWithKing(20);
            near.PlacePiece(Enemy(EnemyArchetype.Scout, 5, 1, 5, 2, slow));
            var nearResult = processor.Process(near);
            AssertTrue(nearResult.actions[0].attackedKing, "スロウでもキングへの攻撃は行う");
        }

        private static void C_AllPiecesDefeated()
        {
            var processor = NewProcessor(3);

            // 唯一の味方駒が倒れる
            var board = NewBoardWithKing(20);
            board.PlacePiece(Player(PieceType.Rook, 5, 4, 2, 3));
            board.PlacePiece(Enemy(EnemyArchetype.Scout, 4, 4, 5, 5));
            var result = processor.Process(board);
            AssertTrue(result.allPiecesDefeated, "味方駒が全滅したらtrue");
            AssertTrue(!result.kingDefeated, "キングは無事");
            AssertTrue(result.actions[0].targetDefeated, "記録でも倒したことになっている");
            AssertTrue(!board.TryGetPlayerPiece(V(5, 4), out _), "倒された駒は盤面から消える");
            AssertEqual(1, board.Graveyard.Count, "墓地に入る");

            // 2体のうち1体だけが倒れる
            var board2 = NewBoardWithKing(20);
            board2.PlacePiece(Player(PieceType.Rook, 5, 4, 2, 3));
            board2.PlacePiece(Player(PieceType.Knight, 1, 1, 10, 3));
            board2.PlacePiece(Enemy(EnemyArchetype.Scout, 4, 4, 5, 5));
            AssertTrue(!processor.Process(board2).allPiecesDefeated, "1体残っていればfalse");

            // 開始時に駒がいない
            var board3 = NewBoardWithKing(20);
            board3.PlacePiece(Enemy(EnemyArchetype.Scout, 4, 6, 5, 5));
            var result3 = processor.Process(board3);
            AssertTrue(!result3.allPiecesDefeated, "開始時に駒がいなければfalse");
            AssertTrue(!result3.kingDefeated, "キングは倒れていない");
        }

        private static void C_Preview()
        {
            var board = NewBoardWithKing(20);
            board.PlacePiece(Enemy(EnemyArchetype.Scout, 5, 1, 5, 2));
            var preview = NewProcessor(3).PreviewNextTurn(board);

            AssertTrue(preview.actions[0].attackedKing, "予告ではキングを攻撃する");
            board.TryGetPlayerPiece(V(4, 0), out var king);
            AssertEqual(20, king.currentHp, "本物のキングのHPは変わらない");

            var board2 = NewBoardWithKing(20);
            board2.PlacePiece(Enemy(EnemyArchetype.Scout, 4, 4, 5, 2));
            NewProcessor(3).PreviewNextTurn(board2);
            AssertTrue(board2.TryGetEnemyPiece(V(4, 4), out _), "予告では本物の敵は動かない");
        }

        // ---------------------------------------------------------------
        // D. EncounterGenerator
        // ---------------------------------------------------------------

        // 既存のテストを保つため、新しい種類（突撃兵・弓兵）は既定では無効にして生成する。
        // 有効にする場合は、newTypes=trueを明示する（設定のassaultFromFloor・archerFromFloorに従う）。
        private static EncounterPlan Gen(int floor, EncounterGeneratorSettings settings, bool retreater, int seed,
            int width = 8, int height = 8, bool newTypes = false)
        {
            return EncounterGenerator.Generate(floor, width, height, settings, 10, 4, 6, 3, retreater, seed,
                allowAssault: newTypes, allowArcher: newTypes);
        }

        private static int CountOf(EncounterPlan plan, EnemyArchetype archetype)
        {
            int n = 0;
            foreach (var e in plan.enemies) if (e.archetype == archetype) n++;
            return n;
        }

        private static EnemySpawn FirstOf(EncounterPlan plan, EnemyArchetype archetype)
        {
            foreach (var e in plan.enemies) if (e.archetype == archetype) return e;
            Fail($"{archetype} の敵が計画に含まれていない");
            return default;
        }

        private static void D_Deterministic()
        {
            var settings = new EncounterGeneratorSettings();
            foreach (int floor in new[] { 1, 2, 5, 7, 10, 15 })
            {
                var a = Gen(floor, settings, true, 12345);
                var b = Gen(floor, settings, true, 12345);
                AssertEqual(a.enemies.Count, b.enemies.Count, $"{floor}F：敵の数");
                for (int i = 0; i < a.enemies.Count; i++)
                {
                    AssertEqual(a.enemies[i].archetype, b.enemies[i].archetype, $"{floor}F[{i}]：種類");
                    AssertEqual(a.enemies[i].position, b.enemies[i].position, $"{floor}F[{i}]：位置");
                    AssertEqual(a.enemies[i].hp, b.enemies[i].hp, $"{floor}F[{i}]：HP");
                    AssertEqual(a.enemies[i].attack, b.enemies[i].attack, $"{floor}F[{i}]：攻撃力");
                }
            }

            // 階が0以下なら1階として扱う
            AssertEqual(1, Gen(0, settings, false, 1).floorNumber, "階0は1階に丸められる");
            AssertEqual(7, Gen(7, settings, false, 1).floorNumber, "floorNumberが保持される");
        }

        private static void D_BossFloors()
        {
            var settings = new EncounterGeneratorSettings(); // 間隔5・最終階15

            for (int floor = 1; floor <= 20; floor++)
            {
                bool expected = floor % 5 == 0 || floor == 15;
                var plan = Gen(floor, settings, false, 777 + floor);
                AssertEqual(expected, CountOf(plan, EnemyArchetype.Boss) == 1, $"{floor}F：ボス階の判定");
                AssertTrue(CountOf(plan, EnemyArchetype.Boss) <= 1, $"{floor}F：ボスは最大1体");
                AssertEqual(expected, EnemyNames.IsBossFloor(floor, 5, 15), $"{floor}F：EnemyNames.IsBossFloor");
            }

            // 間隔が無効でも最終階はボス階
            var noInterval = new EncounterGeneratorSettings { bossFloorInterval = 0 };
            AssertEqual(0, CountOf(Gen(5, noInterval, false, 1), EnemyArchetype.Boss), "間隔0：5階はボス階でない");
            AssertEqual(1, CountOf(Gen(15, noInterval, false, 1), EnemyArchetype.Boss), "間隔0でも最終階はボス階");

            // ボスは最上段中央
            var boss = FirstOf(Gen(5, settings, false, 1), EnemyArchetype.Boss);
            AssertEqual(V(4, 7), boss.position, "ボスは最上段中央");

            // 呼び名
            AssertEqual("", EnemyNames.GetBossRankName(3, 5, 15), "通常階は空");
            AssertEqual("小ボス", EnemyNames.GetBossRankName(5, 5, 15), "5階は小ボス");
            AssertEqual("中ボス", EnemyNames.GetBossRankName(10, 5, 15), "10階は中ボス");
            AssertEqual("ラスボス", EnemyNames.GetBossRankName(15, 5, 15), "最終階はラスボス");
            AssertEqual("ボス", EnemyNames.GetBossRankName(20, 5, 15), "それ以降はボス");
            AssertEqual("ボス", EnemyNames.GetDisplayName(EnemyArchetype.Boss, 3, 5, 15), "通常階のボスの表示名");
            AssertEqual("スカウト", EnemyNames.GetDisplayName(EnemyArchetype.Scout, 3, 5, 15), "スカウトの表示名");
        }

        private static void D_FinalBossScaling()
        {
            var settings = new EncounterGeneratorSettings();

            // 15階：HP=10+14×2=38→×1.5=57。攻撃力=4+(14/3)×1=8→+2=10
            var final = FirstOf(Gen(15, settings, false, 1), EnemyArchetype.Boss);
            AssertEqual(57, final.hp, "ラスボスのHP（スケーリング後に×1.5）");
            AssertEqual(10, final.attack, "ラスボスの攻撃力（スケーリング後に+2）");

            // 10階（最終階でないボス）：HP=10+9×2=28、攻撃力=4+3=7。倍率・加算なし
            var mid = FirstOf(Gen(10, settings, false, 1), EnemyArchetype.Boss);
            AssertEqual(28, mid.hp, "中ボスのHPは倍率なし");
            AssertEqual(7, mid.attack, "中ボスの攻撃力は加算なし");

            // 5階：HP=18、攻撃力=4+1=5
            var small = FirstOf(Gen(5, settings, false, 1), EnemyArchetype.Boss);
            AssertEqual(18, small.hp, "小ボスのHP");
            AssertEqual(5, small.attack, "小ボスの攻撃力");

            // 設定を変えると反映される
            var custom = new EncounterGeneratorSettings { finalBossHpMultiplier = 2f, finalBossAttackBonus = 5 };
            var customFinal = FirstOf(Gen(15, custom, false, 1), EnemyArchetype.Boss);
            AssertEqual(76, customFinal.hp, "倍率2.0：38×2=76");
            AssertEqual(13, customFinal.attack, "加算+5：8+5=13");

            // 最終階を12階にすると、12階でスケーリングされ、15階（間隔の倍数）は通常のボス
            var moved = new EncounterGeneratorSettings { finalFloor = 12 };
            var boss12 = FirstOf(Gen(12, moved, false, 1), EnemyArchetype.Boss);
            AssertEqual(Mathf.RoundToInt((10 + 11 * 2) * 1.5f), boss12.hp, "最終階=12：12階でHP倍率が掛かる");
            var boss15 = FirstOf(Gen(15, moved, false, 1), EnemyArchetype.Boss);
            AssertEqual(38, boss15.hp, "最終階でない15階のボスは倍率なし");

            // スカウトの数：ボス階は通常より1体少ない（15階は通常5→4）
            AssertEqual(4, CountOf(Gen(15, settings, false, 1), EnemyArchetype.Scout), "ボス階のスカウトは1体少ない");
        }

        private static void D_Monotonic()
        {
            var settings = new EncounterGeneratorSettings();

            int prevScoutHp = int.MinValue;
            int prevNormalScouts = int.MinValue;
            int prevBossHp = int.MinValue;
            int prevScoutAttack = int.MinValue;

            // ゲームで実際に遊ぶ階（最終階まで）だけを検証する。最終階を変えても追従する
            for (int floor = 1; floor <= settings.finalFloor; floor++)
            {
                var plan = Gen(floor, settings, false, 4242);
                bool isBoss = CountOf(plan, EnemyArchetype.Boss) == 1;
                var scout = FirstOf(plan, EnemyArchetype.Scout);

                AssertTrue(scout.hp >= prevScoutHp, $"{floor}F：スカウトのHPが減らない");
                prevScoutHp = scout.hp;
                AssertTrue(scout.attack >= prevScoutAttack, $"{floor}F：スカウトの攻撃力が減らない");
                prevScoutAttack = scout.attack;

                if (isBoss)
                {
                    var boss = FirstOf(plan, EnemyArchetype.Boss);
                    AssertTrue(boss.hp >= prevBossHp, $"{floor}F：ボスのHPが減らない");
                    prevBossHp = boss.hp;
                }
                else
                {
                    int scouts = CountOf(plan, EnemyArchetype.Scout);
                    AssertTrue(scouts >= prevNormalScouts, $"{floor}F：通常階のスカウトの数が減らない");
                    AssertTrue(scouts <= settings.maxScoutCount, $"{floor}F：スカウトの数は上限以内");
                    prevNormalScouts = scouts;
                }
            }

            AssertEqual(2, CountOf(Gen(1, settings, false, 1), EnemyArchetype.Scout), "1階のスカウトは2体");
            AssertEqual(3, CountOf(Gen(3, settings, false, 1), EnemyArchetype.Scout), "3階のスカウトは3体");
            AssertEqual(5, CountOf(Gen(9, settings, false, 1), EnemyArchetype.Scout), "9階のスカウトは上限の5体");
            AssertEqual(6, FirstOf(Gen(1, settings, false, 1), EnemyArchetype.Scout).hp, "1階のスカウトHP");
            AssertEqual(12, FirstOf(Gen(7, settings, false, 1), EnemyArchetype.Scout).hp, "7階のスカウトHP=6+6");
            AssertEqual(3, FirstOf(Gen(1, settings, false, 1), EnemyArchetype.Scout).attack, "1階のスカウト攻撃力");
            AssertEqual(5, FirstOf(Gen(7, settings, false, 1), EnemyArchetype.Scout).attack, "7階のスカウト攻撃力=3+2");
        }

        private static void D_Positions()
        {
            var settings = new EncounterGeneratorSettings();

            for (int floor = 1; floor <= 30; floor++)
            {
                for (int seed = 1; seed <= 5; seed++)
                {
                    var plan = Gen(floor, settings, true, seed * 1000 + floor);
                    var seen = new HashSet<Vector2Int>();
                    foreach (var enemy in plan.enemies)
                    {
                        AssertTrue(enemy.position.x >= 0 && enemy.position.x < 8 &&
                                   enemy.position.y >= 0 && enemy.position.y < 8,
                                   $"{floor}F(seed{seed})：位置{enemy.position}が盤面内");
                        AssertTrue(seen.Add(enemy.position), $"{floor}F(seed{seed})：位置{enemy.position}が重複");
                        AssertTrue(enemy.hp > 0, $"{floor}F：HPは正");
                    }
                }
            }

            // 狭い盤面でも盤面内・重複なし（埋まったら打ち切る）
            var small = Gen(9, settings, true, 5, 3, 3);
            var seenSmall = new HashSet<Vector2Int>();
            foreach (var enemy in small.enemies)
            {
                AssertTrue(enemy.position.x >= 0 && enemy.position.x < 3 && enemy.position.y >= 0 && enemy.position.y < 3, "3×3盤面内");
                AssertTrue(seenSmall.Add(enemy.position), "3×3で重複なし");
            }
            AssertTrue(small.enemies.Count <= 9, "敵の数は盤面のマス数以内");
        }

        private static void D_Retreater()
        {
            var settings = new EncounterGeneratorSettings();

            // 許可しなければ出ない
            for (int seed = 0; seed < 100; seed++)
                AssertEqual(0, CountOf(Gen(3, settings, false, seed), EnemyArchetype.Retreater), "allowRetreater=falseでは出ない");

            // ボス階では出ない
            for (int seed = 0; seed < 100; seed++)
            {
                foreach (int floor in new[] { 5, 10, 15 })
                    AssertEqual(0, CountOf(Gen(floor, settings, true, seed), EnemyArchetype.Retreater), $"{floor}F（ボス階）では出ない");
            }

            // 通常階では、一定確率で1体だけ出る
            int appeared = 0;
            for (int seed = 0; seed < 200; seed++)
            {
                var plan = Gen(3, settings, true, seed);
                int n = CountOf(plan, EnemyArchetype.Retreater);
                AssertTrue(n <= 1, "逃げる敵は最大1体");
                if (n == 1)
                {
                    appeared++;
                    var r = FirstOf(plan, EnemyArchetype.Retreater);
                    AssertEqual(4, r.hp, "逃げる敵のHP");
                    AssertEqual(1, r.attack, "逃げる敵の攻撃力は階によらない");
                }
            }
            AssertTrue(appeared > 0 && appeared < 200, $"逃げる敵が一部のシードだけで出る（出現 {appeared}/200）");

            // 確率1なら通常階で必ず1体、確率0なら出ない
            var always = new EncounterGeneratorSettings { retreaterChance = 1f };
            var never = new EncounterGeneratorSettings { retreaterChance = 0f };
            for (int seed = 0; seed < 30; seed++)
            {
                AssertEqual(1, CountOf(Gen(4, always, true, seed), EnemyArchetype.Retreater), "確率1：必ず1体");
                AssertEqual(0, CountOf(Gen(4, never, true, seed), EnemyArchetype.Retreater), "確率0：出ない");
            }
        }

        // ---------------------------------------------------------------
        // E. BattleEquipmentGenerator
        // ---------------------------------------------------------------

        private static readonly string[] CommonNames = { "かけらの指輪", "古びた剣", "粗末な盾", "布のマント" };
        private static readonly string[] RareNames = { "鋼の指輪", "魔法の剣", "鉄壁の盾", "知恵のマント" };
        private static readonly string[] EpicNames = { "竜鱗の指輪", "業火の剣", "不落の盾", "賢者のマント" };
        private static readonly string[] LegendaryNames = { "星辰の指輪", "破滅の剣", "絶対の盾", "神話のマント" };

        private static string[] NamesFor(EquipmentRarity rarity)
        {
            switch (rarity)
            {
                case EquipmentRarity.Common: return CommonNames;
                case EquipmentRarity.Rare:   return RareNames;
                case EquipmentRarity.Epic:   return EpicNames;
                default:                     return LegendaryNames;
            }
        }

        private static int ExpectedBonusCount(EquipmentRarity rarity)
        {
            switch (rarity)
            {
                case EquipmentRarity.Common: return 1;
                case EquipmentRarity.Rare:   return 1;
                case EquipmentRarity.Epic:   return 2;
                default:                     return 3;
            }
        }

        private static HashSet<EquipmentStatType> AllowedTypes(EquipmentRarity rarity)
        {
            var set = new HashSet<EquipmentStatType> { EquipmentStatType.AttackFlat, EquipmentStatType.HpFlat };
            if (rarity >= EquipmentRarity.Rare)
            {
                set.Add(EquipmentStatType.DistanceBonusRate);
                set.Add(EquipmentStatType.DashRangeBonus);
            }
            if (rarity >= EquipmentRarity.Epic) set.Add(EquipmentStatType.BonusActions);
            return set;
        }

        private static void CheckBonusValue(EquipmentStatBonus bonus, EquipmentRarity rarity)
        {
            float v = bonus.value;
            string label = $"[{rarity}] {bonus.statType}={v}";

            switch (bonus.statType)
            {
                case EquipmentStatType.AttackFlat:
                    {
                        int lo = rarity == EquipmentRarity.Common ? 1 : rarity == EquipmentRarity.Rare ? 1 : rarity == EquipmentRarity.Epic ? 2 : 3;
                        int hi = rarity == EquipmentRarity.Common ? 1 : rarity == EquipmentRarity.Rare ? 2 : rarity == EquipmentRarity.Epic ? 3 : 3;
                        AssertTrue(v >= lo && v <= hi && Mathf.Approximately(v, Mathf.Round(v)), $"攻撃力+の範囲外 {label}");
                        break;
                    }
                case EquipmentStatType.HpFlat:
                    {
                        int lo = rarity == EquipmentRarity.Common ? 2 : rarity == EquipmentRarity.Rare ? 3 : rarity == EquipmentRarity.Epic ? 5 : 7;
                        int hi = rarity == EquipmentRarity.Common ? 3 : rarity == EquipmentRarity.Rare ? 5 : rarity == EquipmentRarity.Epic ? 7 : 9;
                        AssertTrue(v >= lo && v <= hi && Mathf.Approximately(v, Mathf.Round(v)), $"最大HP+の範囲外 {label}");
                        break;
                    }
                case EquipmentStatType.DistanceBonusRate:
                    {
                        float lo = rarity == EquipmentRarity.Rare ? 0.25f : rarity == EquipmentRarity.Epic ? 0.35f : 0.50f;
                        float hi = rarity == EquipmentRarity.Rare ? 0.35f : rarity == EquipmentRarity.Epic ? 0.50f : 0.75f;
                        AssertTrue(v >= lo - 0.0051f && v <= hi + 0.0051f, $"距離ボーナス+の範囲外 {label}");
                        break;
                    }
                case EquipmentStatType.BonusActions:
                    AssertApprox(1f, v, $"行動回数+は1固定 {label}");
                    break;
                case EquipmentStatType.DashRangeBonus:
                    AssertApprox(1f, v, $"突進距離+は1固定 {label}");
                    break;
                default:
                    Fail($"生成されないはずの種類 {label}");
                    break;
            }
        }

        private static void E_GenerateRules()
        {
            var ids = new HashSet<string>();
            var seen = new Dictionary<EquipmentRarity, HashSet<EquipmentStatType>>();
            var rarityCounts = new Dictionary<EquipmentRarity, int>();
            foreach (EquipmentRarity r in Enum.GetValues(typeof(EquipmentRarity)))
            {
                seen[r] = new HashSet<EquipmentStatType>();
                rarityCounts[r] = 0;
            }

            for (int tier = 1; tier <= 3; tier++)
            {
                for (int i = 0; i < 1500; i++)
                {
                    var item = BattleEquipmentGenerator.GenerateRandomEquipment(tier);
                    AssertTrue(item != null, "装備が生成される");
                    AssertTrue(!string.IsNullOrEmpty(item.itemId) && ids.Add(item.itemId), "itemIdが空でなく重複しない");
                    AssertTrue(Array.IndexOf(NamesFor(item.rarity), item.itemName) >= 0,
                        $"名前が[{item.rarity}]の名前プールにある（{item.itemName}）");

                    rarityCounts[item.rarity]++;

                    AssertEqual(ExpectedBonusCount(item.rarity), item.bonuses.Count, $"[{item.rarity}]のボーナスの数");

                    var types = new HashSet<EquipmentStatType>();
                    var allowed = AllowedTypes(item.rarity);
                    foreach (var bonus in item.bonuses)
                    {
                        AssertTrue(types.Add(bonus.statType), $"[{item.rarity}]同じ種類の重複: {bonus.statType}");
                        AssertTrue(bonus.statType != EquipmentStatType.SenseLevel, "SenseLevelは生成されない");
                        AssertTrue(allowed.Contains(bonus.statType), $"[{item.rarity}]に出ない種類: {bonus.statType}");
                        CheckBonusValue(bonus, item.rarity);
                        seen[item.rarity].Add(bonus.statType);
                    }
                }
            }

            // 4段階のレアリティが全て生成される
            foreach (var kv in rarityCounts)
                AssertTrue(kv.Value > 0, $"[{kv.Key}]が1回も生成されなかった");

            // 出うる種類が実際に出る
            AssertTrue(seen[EquipmentRarity.Common].Contains(EquipmentStatType.AttackFlat), "Common：攻撃力+が出る");
            AssertTrue(seen[EquipmentRarity.Common].Contains(EquipmentStatType.HpFlat), "Common：最大HP+が出うる");
            AssertTrue(seen[EquipmentRarity.Rare].Contains(EquipmentStatType.HpFlat), "Rare：最大HP+が出うる");
            AssertTrue(seen[EquipmentRarity.Rare].Contains(EquipmentStatType.DistanceBonusRate), "Rare：距離ボーナス+が出る");
            AssertTrue(seen[EquipmentRarity.Rare].Contains(EquipmentStatType.DashRangeBonus), "Rare：突進距離+が出る");
            AssertTrue(seen[EquipmentRarity.Epic].Contains(EquipmentStatType.BonusActions), "Epic：行動回数+が出る");
            AssertTrue(seen[EquipmentRarity.Legendary].Contains(EquipmentStatType.BonusActions), "Legendary：行動回数+が出る");
            AssertTrue(seen[EquipmentRarity.Epic].Contains(EquipmentStatType.HpFlat), "Epic：最大HP+が出うる");
            AssertTrue(seen[EquipmentRarity.Legendary].Contains(EquipmentStatType.HpFlat), "Legendary：最大HP+が出うる");
        }

        private static void E_UpgradedHandmade()
        {
            // Common → Rare
            var common = Item("古びた剣", EquipmentRarity.Common, B(EquipmentStatType.AttackFlat, 1));
            for (int i = 0; i < 100; i++)
            {
                var up = BattleEquipmentGenerator.CreateUpgraded(common);
                AssertTrue(up != null, "Commonは上位版を作れる");
                AssertEqual(EquipmentRarity.Rare, up.rarity, "レアリティ+1");
                AssertEqual("魔法の剣", up.itemName, "同じ種類（剣）の上位の名前");
                AssertTrue(up.itemId != common.itemId, "新しいitemId");
                AssertEqual(1, up.bonuses.Count, "Rareのボーナスは1つ（増えない）");
                AssertEqual(EquipmentStatType.AttackFlat, up.bonuses[0].statType, "効果の種類は維持");
                AssertTrue(up.bonuses[0].value >= 1f && up.bonuses[0].value <= 2f, "Rareの範囲で引き直す");
            }
            AssertEqual(EquipmentRarity.Common, common.rarity, "元の装備は書き換えない（レアリティ）");
            AssertEqual(1, common.bonuses.Count, "元の装備は書き換えない（ボーナス数）");

            // Rare → Epic（効果の数が1→2：不足分が1つ追加される）。値は元より下がらない
            var rare = Item("鋼の指輪", EquipmentRarity.Rare, B(EquipmentStatType.AttackFlat, 2));
            var allowedAdded = new HashSet<EquipmentStatType>
            {
                EquipmentStatType.DistanceBonusRate, EquipmentStatType.BonusActions,
                EquipmentStatType.DashRangeBonus, EquipmentStatType.HpFlat
            };
            for (int i = 0; i < 100; i++)
            {
                var up = BattleEquipmentGenerator.CreateUpgraded(rare);
                AssertEqual(EquipmentRarity.Epic, up.rarity, "Rare→Epic");
                AssertEqual("竜鱗の指輪", up.itemName, "指輪の上位の名前");
                AssertEqual(2, up.bonuses.Count, "Epicのボーナスは2つ（1つ追加）");
                AssertEqual(EquipmentStatType.AttackFlat, up.bonuses[0].statType, "元の効果が先頭に維持される");
                AssertTrue(up.bonuses[0].value >= 2f, "値は元より下がらない");
                AssertTrue(allowedAdded.Contains(up.bonuses[1].statType), $"追加された効果は未所持の候補から（{up.bonuses[1].statType}）");
                CheckBonusValue(up.bonuses[1], EquipmentRarity.Epic);
            }

            // Epic → Legendary（2→3）
            var epic = Item("業火の剣", EquipmentRarity.Epic,
                B(EquipmentStatType.AttackFlat, 3), B(EquipmentStatType.DistanceBonusRate, 0.4f));
            for (int i = 0; i < 100; i++)
            {
                var up = BattleEquipmentGenerator.CreateUpgraded(epic);
                AssertEqual(EquipmentRarity.Legendary, up.rarity, "Epic→Legendary");
                AssertEqual("破滅の剣", up.itemName, "剣の最上位の名前");
                AssertEqual(3, up.bonuses.Count, "Legendaryのボーナスは3つ");
                var types = new HashSet<EquipmentStatType>();
                foreach (var b in up.bonuses) AssertTrue(types.Add(b.statType), "種類の重複なし");
                AssertTrue(types.Contains(EquipmentStatType.AttackFlat) && types.Contains(EquipmentStatType.DistanceBonusRate), "元の種類は維持");
                foreach (var b in up.bonuses)
                {
                    if (b.statType == EquipmentStatType.AttackFlat) AssertTrue(b.value >= 3f, "攻撃力+は下がらない");
                    if (b.statType == EquipmentStatType.DistanceBonusRate) AssertTrue(b.value >= 0.4f, "距離ボーナスは下がらない");
                }
            }

            // Legendaryはnull
            var legendary = Item("破滅の剣", EquipmentRarity.Legendary, B(EquipmentStatType.AttackFlat, 3));
            AssertTrue(BattleEquipmentGenerator.CreateUpgraded(legendary) == null, "Legendaryは上位がなくnull");
            AssertTrue(BattleEquipmentGenerator.CreateUpgraded(null) == null, "nullならnull");

            // 名前プールに無い名前なら、上位の名前プールから選ぶ
            var oddName = Item("謎の品", EquipmentRarity.Common, B(EquipmentStatType.AttackFlat, 1));
            for (int i = 0; i < 50; i++)
            {
                var up = BattleEquipmentGenerator.CreateUpgraded(oddName);
                AssertTrue(Array.IndexOf(RareNames, up.itemName) >= 0, "不明な名前は上位の名前プールからのフォールバック");
            }

            // 最大HP+の値も下がらない
            var hpItem = Item("粗末な盾", EquipmentRarity.Common, B(EquipmentStatType.HpFlat, 3));
            for (int i = 0; i < 100; i++)
            {
                var up = BattleEquipmentGenerator.CreateUpgraded(hpItem);
                AssertEqual("鉄壁の盾", up.itemName, "盾の上位の名前");
                AssertTrue(up.bonuses[0].statType == EquipmentStatType.HpFlat && up.bonuses[0].value >= 3f, "最大HP+は下がらない");
            }
        }

        private static void E_UpgradedSweep()
        {
            int checkedCount = 0;
            for (int i = 0; i < 1500; i++)
            {
                var item = BattleEquipmentGenerator.GenerateRandomEquipment(2);
                var up = BattleEquipmentGenerator.CreateUpgraded(item);

                if (item.rarity == EquipmentRarity.Legendary)
                {
                    AssertTrue(up == null, "Legendaryはnull");
                    continue;
                }

                AssertTrue(up != null, $"[{item.rarity}]は上位版を作れる");
                AssertEqual(item.rarity + 1, up.rarity, "レアリティ+1");

                int index = Array.IndexOf(NamesFor(item.rarity), item.itemName);
                AssertTrue(index >= 0, "元の名前が名前プールにある");
                AssertEqual(NamesFor(up.rarity)[index], up.itemName, "名前が同じ種類の上位の名前");

                AssertEqual(ExpectedBonusCount(up.rarity), up.bonuses.Count, $"[{up.rarity}]のボーナスの数");

                var upTypes = new HashSet<EquipmentStatType>();
                foreach (var b in up.bonuses)
                {
                    AssertTrue(upTypes.Add(b.statType), "種類の重複なし");
                    AssertTrue(AllowedTypes(up.rarity).Contains(b.statType), $"[{up.rarity}]に出ない種類: {b.statType}");
                    CheckBonusValue(b, up.rarity);
                }

                foreach (var original in item.bonuses)
                {
                    EquipmentStatBonus match = null;
                    foreach (var b in up.bonuses) if (b.statType == original.statType) match = b;
                    AssertTrue(match != null, $"元の効果 {original.statType} が維持される");
                    AssertTrue(match.value >= original.value - 0.0001f, $"{original.statType} の値が元より下がらない（{original.value}→{match.value}）");
                }

                checkedCount++;
            }
            AssertTrue(checkedCount > 0, "検証した装備が1件以上ある");
        }

        private static void E_FormatBonus()
        {
            foreach (EquipmentStatType type in Enum.GetValues(typeof(EquipmentStatType)))
            {
                string text = BattleEquipmentGenerator.FormatBonus(B(type, 1f));
                AssertTrue(!string.IsNullOrEmpty(text), $"{type} のFormatBonusが空");
            }

            AssertEqual("ATK+2", BattleEquipmentGenerator.FormatBonus(B(EquipmentStatType.AttackFlat, 2f)), "攻撃力+の表記");
            AssertEqual("HP+5", BattleEquipmentGenerator.FormatBonus(B(EquipmentStatType.HpFlat, 5f)), "最大HP+の表記");
            AssertEqual("行動回数+1", BattleEquipmentGenerator.FormatBonus(B(EquipmentStatType.BonusActions, 1f)), "行動回数+の表記");
            AssertEqual("感知+1", BattleEquipmentGenerator.FormatBonus(B(EquipmentStatType.SenseLevel, 1f)), "感知+の表記");
            AssertTrue(BattleEquipmentGenerator.FormatBonus(B(EquipmentStatType.DashRangeBonus, 1f)).Contains("突進距離+1"), "突進距離+の表記");
            AssertTrue(BattleEquipmentGenerator.FormatBonus(B(EquipmentStatType.DistanceBonusRate, 0.5f)).Contains("距離ボーナス+50%"), "距離ボーナス+の表記");
        }

        // ---------------------------------------------------------------
        // F. RunState
        // ---------------------------------------------------------------

        private static EquipmentInstance SimpleItem(string name = "古びた剣")
        {
            return Item(name, EquipmentRarity.Common, B(EquipmentStatType.AttackFlat, 1));
        }

        private const int UnknownRosterId = 9999;

        private static void InitDefaultRoster()
        {
            RunState.InitializeRoster(new[] { PieceType.Knight, PieceType.Rook, PieceType.Bishop, PieceType.Pawn });
        }

        private static int IdOf(PieceType type)
        {
            foreach (var piece in RunState.Roster)
                if (piece.type == type) return piece.id;

            Fail($"名簿に{type}がいない");
            return -1;
        }

        private static int CountDead()
        {
            int n = 0;
            foreach (var piece in RunState.Roster) if (piece.isDead) n++;
            return n;
        }

        private static void F_EquipUnequip()
        {
            InitDefaultRoster();
            int knight = IdOf(PieceType.Knight);
            int rook = IdOf(PieceType.Rook);
            int pawn = IdOf(PieceType.Pawn);

            var a = SimpleItem("A");
            var b = SimpleItem("B");
            RunState.Inventory.Add(a);
            RunState.Inventory.Add(b);

            AssertTrue(RunState.TryEquip(knight, 0, a), "所持品を装備できる");
            AssertEqual(1, RunState.Inventory.Items.Count, "装備すると所持品が減る");
            AssertTrue(ReferenceEquals(RunState.GetEquipped(knight)[0], a), "スロット0に装備される");
            AssertTrue(!RunState.Inventory.Contains(a), "装備した物は所持品にない");

            // 入れ替え：元の装備は所持品に戻る
            AssertTrue(RunState.TryEquip(knight, 0, b), "埋まっているスロットへ入れ替えで装備できる");
            AssertEqual(1, RunState.Inventory.Items.Count, "入れ替えでも所持品の数は変わらない");
            AssertTrue(RunState.Inventory.Contains(a), "外れた装備は所持品に戻る");
            AssertTrue(ReferenceEquals(RunState.GetEquipped(knight)[0], b), "新しい装備に置き換わる");

            // 別のスロット
            AssertTrue(RunState.TryEquip(knight, 2, a), "別のスロットにも装備できる");
            AssertEqual(0, RunState.Inventory.Items.Count, "所持品が空になる");
            AssertEqual(RunState.SlotsPerPiece, RunState.GetEquipped(knight).Count, "スロット数は3");
            AssertTrue(RunState.GetEquipped(knight)[1] == null, "未使用のスロットはnull");

            // 失敗するケース
            var c = SimpleItem("C");
            RunState.Inventory.Add(c);
            AssertTrue(!RunState.TryEquip(knight, 3, c), "範囲外のスロットは失敗（上限）");
            AssertTrue(!RunState.TryEquip(knight, -1, c), "範囲外のスロットは失敗（負）");
            AssertTrue(!RunState.TryEquip(UnknownRosterId, 0, c), "名簿に無いIDには装備できない");
            AssertTrue(!RunState.TryEquip(knight, 1, null), "nullは装備できない");
            AssertTrue(!RunState.TryEquip(knight, 1, SimpleItem("所持していない")), "所持品にない装備は失敗");
            AssertEqual(1, RunState.Inventory.Items.Count, "失敗しても所持品は変わらない");
            AssertTrue(!RunState.TryEquip(rook, 0, b), "既に装備中の物は所持品にないので他の駒へ装備できない");

            // 外す
            AssertTrue(RunState.Unequip(knight, 2), "外せる");
            AssertEqual(2, RunState.Inventory.Items.Count, "外した装備は所持品に戻る");
            AssertTrue(RunState.GetEquipped(knight)[2] == null, "スロットが空になる");
            AssertTrue(!RunState.Unequip(knight, 2), "空きスロットはfalse");
            AssertTrue(!RunState.Unequip(knight, 1), "未使用のスロットはfalse");
            AssertTrue(!RunState.Unequip(knight, 5), "範囲外はfalse");
            AssertTrue(!RunState.Unequip(knight, -1), "負の範囲外はfalse");
            AssertTrue(!RunState.Unequip(UnknownRosterId, 0), "名簿に無いIDはfalse");

            AssertEqual(0, RunState.GetEquipped(UnknownRosterId).Count, "名簿に無いIDの装備一覧は空");

            // 駒ごとに独立している
            var d = SimpleItem("D");
            RunState.Inventory.Add(d);
            AssertTrue(RunState.TryEquip(pawn, 1, d), "ポーンにも装備できる");
            AssertTrue(RunState.GetEquipped(rook)[1] == null, "他の駒のスロットは変わらない");
        }

        private static void F_MarkDead()
        {
            InitDefaultRoster();
            int knight = IdOf(PieceType.Knight);
            int rook = IdOf(PieceType.Rook);

            var a = SimpleItem("A");
            var b = SimpleItem("B");
            var c = SimpleItem("C");
            RunState.Inventory.Add(a);
            RunState.Inventory.Add(b);
            RunState.Inventory.Add(c);
            RunState.TryEquip(knight, 0, a);
            RunState.TryEquip(knight, 2, b);
            RunState.TryEquip(rook, 0, c);
            AssertEqual(0, RunState.Inventory.Items.Count, "前提：全て装備済み");

            RunState.MarkPieceDead(knight);
            AssertTrue(RunState.IsPieceDead(knight), "墓地に入る");
            AssertEqual(2, RunState.Inventory.Items.Count, "装備が所持品に戻る");
            AssertTrue(RunState.Inventory.Contains(a) && RunState.Inventory.Contains(b), "戻ったのは倒れた駒の装備");
            AssertTrue(RunState.GetEquipped(knight)[0] == null && RunState.GetEquipped(knight)[2] == null, "スロットは空になる");
            AssertTrue(ReferenceEquals(RunState.GetEquipped(rook)[0], c), "他の駒の装備は変わらない");
            AssertTrue(!RunState.IsPieceDead(rook), "他の駒は墓地に入らない");

            // 2回目は何も起きない
            RunState.MarkPieceDead(knight);
            AssertEqual(2, RunState.Inventory.Items.Count, "2回目で所持品が増えない");
            AssertEqual(1, CountDead(), "墓地は1体");

            // 名簿に無いID
            RunState.MarkPieceDead(UnknownRosterId);
            AssertTrue(!RunState.IsPieceDead(UnknownRosterId), "名簿に無いIDは墓地に入れられない");
            AssertEqual(1, CountDead(), "墓地は変わらない");
        }

        private static void F_Revive()
        {
            InitDefaultRoster();
            int bishop = IdOf(PieceType.Bishop);
            int rook = IdOf(PieceType.Rook);

            var a = SimpleItem("A");
            var b = SimpleItem("B");
            RunState.Inventory.Add(a);
            RunState.Inventory.Add(b);
            RunState.TryEquip(bishop, 0, a);
            RunState.MarkPieceDead(bishop);   // aは所持品に戻る
            AssertEqual(2, RunState.Inventory.Items.Count, "前提：所持品2つ");

            AssertTrue(!RunState.TryRevive(bishop, null), "nullでは蘇生できない");
            AssertTrue(!RunState.TryRevive(bishop, SimpleItem("所持していない")), "所持品にない装備では蘇生できない");
            AssertTrue(!RunState.TryRevive(rook, a), "墓地にいない駒は蘇生できない");
            AssertTrue(!RunState.TryRevive(UnknownRosterId, a), "名簿に無いIDは蘇生できない");
            AssertTrue(RunState.IsPieceDead(bishop), "失敗しても墓地のまま");
            AssertEqual(2, RunState.Inventory.Items.Count, "失敗しても装備は消費されない");

            AssertTrue(RunState.TryRevive(bishop, a), "装備を消費して蘇生できる");
            AssertTrue(!RunState.IsPieceDead(bishop), "蘇生で墓地から出る");
            AssertEqual(1, RunState.Inventory.Items.Count, "装備が1つだけ消費される");
            AssertTrue(!RunState.Inventory.Contains(a) && RunState.Inventory.Contains(b), "消費されたのは選んだ装備");
            AssertTrue(RunState.GetEquipped(bishop)[0] == null, "蘇生した駒の装備スロットは空");

            // 蘇生後は装備できる
            AssertTrue(RunState.TryEquip(bishop, 0, b), "蘇生した駒には装備できる");
        }

        private static void F_DeadCannotEquip()
        {
            InitDefaultRoster();
            int rook = IdOf(PieceType.Rook);

            RunState.MarkPieceDead(rook);
            var item = SimpleItem();
            RunState.Inventory.Add(item);
            AssertTrue(!RunState.TryEquip(rook, 0, item), "墓地の駒には装備できない");
            AssertTrue(!RunState.Unequip(rook, 0), "墓地の駒の装備を外す操作は失敗");
            AssertEqual(1, RunState.Inventory.Items.Count, "所持品は変わらない");
        }

        private static void F_SkillAcquire()
        {
            AssertEqual(0, RunState.SkillPoints, "初期のスキルポイントは0");
            AssertTrue(!RunState.CanAcquireSkill("sense_1"), "ポイント不足では取得できない");
            AssertTrue(!RunState.TryAcquireSkill("sense_1"), "TryAcquireも失敗");
            AssertEqual(0, RunState.SkillPoints, "失敗してもポイントは変わらない");

            RunState.AddSkillPoints(1);
            AssertTrue(RunState.CanAcquireSkill("sense_1"), "コスト1・前提なしで取得できる");
            AssertTrue(RunState.TryAcquireSkill("sense_1"), "取得できる");
            AssertEqual(0, RunState.SkillPoints, "コストが引かれる");
            AssertTrue(RunState.HasSkill("sense_1"), "取得済みになる");
            AssertTrue(!RunState.CanAcquireSkill("sense_1"), "取得済みは再取得できない");
            AssertTrue(!RunState.TryAcquireSkill("sense_1"), "再取得は失敗");

            // 前提・コスト
            RunState.AddSkillPoints(1);
            AssertTrue(!RunState.CanAcquireSkill("sense_2"), "コスト2に対してポイント1では不足");
            RunState.AddSkillPoints(1);
            AssertTrue(RunState.CanAcquireSkill("sense_2"), "前提を取得済みでポイントも足りれば取得できる");

            // 前提が無いと、ポイントがあっても取得できない
            RunState.AddSkillPoints(100);
            AssertTrue(!RunState.CanAcquireSkill("sense_3"), "前提(sense_2)未取得では取得できない");
            AssertTrue(!RunState.CanAcquireSkill("atk_2"), "前提(atk_1)未取得では取得できない");
            AssertTrue(!RunState.CanAcquireSkill("appraise_2"), "前提(appraise_1)未取得では取得できない");
            int before = RunState.SkillPoints;
            AssertTrue(!RunState.TryAcquireSkill("sense_3"), "TryAcquireも失敗");
            AssertEqual(before, RunState.SkillPoints, "失敗でポイントは変わらない");

            AssertTrue(RunState.TryAcquireSkill("sense_2"), "sense_2を取得");
            AssertTrue(RunState.TryAcquireSkill("sense_3"), "前提を取得したらsense_3を取得できる");
            AssertEqual(before - 2 - 3, RunState.SkillPoints, "コスト2+3が引かれる");

            // 存在しないid・null
            AssertTrue(!RunState.CanAcquireSkill("存在しないスキル"), "存在しないidは取得できない");
            AssertTrue(!RunState.CanAcquireSkill(null), "nullは取得できない");
            AssertTrue(!RunState.HasSkill(null), "HasSkill(null)はfalse");
            AssertTrue(!RunState.HasSkill("存在しないスキル"), "未取得のidはfalse");

            // ポイントは0未満にならない
            RunState.AddSkillPoints(-100000);
            AssertEqual(0, RunState.SkillPoints, "ポイントは0未満にならない");

            // コストはカタログの値と一致する
            RunState.Reset();
            KingSkillCatalog.TryGet("quality_1", out var quality);
            RunState.AddSkillPoints(quality.cost - 1);
            AssertTrue(!RunState.CanAcquireSkill("quality_1"), "コストより1少なければ取得できない");
            RunState.AddSkillPoints(1);
            AssertTrue(RunState.CanAcquireSkill("quality_1"), "コストちょうどで取得できる");
            AssertTrue(RunState.TryAcquireSkill("quality_1"), "取得できる");
            AssertEqual(0, RunState.SkillPoints, "ちょうど使い切る");
            AssertEqual(1, RunState.OwnedSkills.Count, "OwnedSkillsに追加される");
        }

        private static void F_SkillDerived()
        {
            // 初期値
            AssertEqual(0, RunState.GetSenseSkillLevel(), "感知の初期値");
            AssertEqual(0, RunState.GetAppraisalSkillLevel(), "鑑定の初期値");
            AssertEqual(0, RunState.GetSkillAttackBonus(), "攻撃力の初期値");
            AssertEqual(0, RunState.GetSkillPieceHpBonus(), "駒HPの初期値");
            AssertEqual(0, RunState.GetSkillKingHpBonus(), "キングHPの初期値");
            AssertTrue(!RunState.HasPickupDoubleBoostSkill(), "拾得ボーナス強化の初期値");
            AssertEqual(0, RunState.GetSkillDropQualityBonus(), "ドロップ品質の初期値");

            RunState.AddSkillPoints(1000);

            Acquire("sense_1"); AssertEqual(1, RunState.GetSenseSkillLevel(), "感知Lv1");
            Acquire("sense_2"); AssertEqual(2, RunState.GetSenseSkillLevel(), "感知Lv2");
            Acquire("sense_3"); AssertEqual(3, RunState.GetSenseSkillLevel(), "感知Lv3");

            Acquire("appraise_1"); AssertEqual(1, RunState.GetAppraisalSkillLevel(), "鑑定Lv1");
            Acquire("appraise_2"); AssertEqual(2, RunState.GetAppraisalSkillLevel(), "鑑定Lv2");

            Acquire("atk_1"); AssertEqual(1, RunState.GetSkillAttackBonus(), "攻撃強化I：+1");
            Acquire("atk_2"); AssertEqual(2, RunState.GetSkillAttackBonus(), "攻撃強化II：+2");

            Acquire("hp_1"); AssertEqual(3, RunState.GetSkillPieceHpBonus(), "体力強化I：+3");
            Acquire("hp_2"); AssertEqual(6, RunState.GetSkillPieceHpBonus(), "体力強化II：+6");

            Acquire("kinghp_1"); AssertEqual(5, RunState.GetSkillKingHpBonus(), "王の体力I：+5");
            Acquire("kinghp_2"); AssertEqual(10, RunState.GetSkillKingHpBonus(), "王の体力II：+10");

            Acquire("bonus_1"); AssertTrue(RunState.HasPickupDoubleBoostSkill(), "拾得ボーナス強化");
            Acquire("quality_1"); AssertEqual(1, RunState.GetSkillDropQualityBonus(), "良品の予感：+1");

            // Resetで全て戻る
            RunState.Reset();
            AssertEqual(0, RunState.GetSenseSkillLevel(), "Reset後の感知");
            AssertEqual(0, RunState.GetSkillAttackBonus(), "Reset後の攻撃力");
            AssertTrue(!RunState.HasPickupDoubleBoostSkill(), "Reset後の拾得ボーナス強化");
        }

        private static void Acquire(string id)
        {
            AssertTrue(RunState.TryAcquireSkill(id), $"スキル {id} を取得できる");
        }

        private static void F_PawnGrowthAndStats()
        {
            InitDefaultRoster();
            int pawn = IdOf(PieceType.Pawn);
            int knight = IdOf(PieceType.Knight);
            RunState.TryGetRosterPiece(pawn, out var pawnPiece);

            AssertEqual(1, pawnPiece.rank, "初期のrankは1");
            AssertEqual(0, pawnPiece.xp, "初期の経験値は0");

            RunState.SetPieceGrowth(pawn, -5, 0);
            AssertEqual(0, pawnPiece.xp, "経験値は0未満にならない");
            AssertEqual(1, pawnPiece.rank, "rankは1以上");

            RunState.SetPieceGrowth(pawn, 10, 5);
            AssertEqual(10, pawnPiece.xp, "経験値はそのまま");
            AssertEqual(2, pawnPiece.rank, "rankは2以下");

            RunState.SetPieceGrowth(pawn, 7, 1);
            AssertEqual(7, pawnPiece.xp, "経験値7");
            AssertEqual(1, pawnPiece.rank, "rank1");

            RunState.SetPieceGrowth(pawn, 3, -3);
            AssertEqual(1, pawnPiece.rank, "負のrankは1に丸める");

            // 他の駒・名簿に無いIDには影響しない
            RunState.SetPieceGrowth(UnknownRosterId, 50, 2);
            RunState.TryGetRosterPiece(knight, out var knightPiece);
            AssertEqual(0, knightPiece.xp, "他の駒の経験値は変わらない");
            AssertEqual(1, knightPiece.rank, "他の駒のrankは変わらない");

            RunState.RecordVictory(3, 4, 1);
            RunState.RecordVictory(2, 1, 0);
            AssertEqual(2, RunState.FloorsCleared, "クリアした階");
            AssertEqual(5, RunState.EnemiesDefeated, "倒した敵");
            AssertEqual(5, RunState.ItemsCollected, "獲得した装備");
            AssertEqual(1, RunState.PiecesLost, "失った駒");
        }

        private static void F_Placement()
        {
            InitDefaultRoster();
            int knight = IdOf(PieceType.Knight);
            int rook = IdOf(PieceType.Rook);
            int bishop = IdOf(PieceType.Bishop);
            int pawn = IdOf(PieceType.Pawn);

            AssertTrue(!RunState.TryGetLastPlacement(knight, out _), "初期は記憶なし");

            RunState.SavePlacement(new List<KeyValuePair<int, Vector2Int>>
            {
                new KeyValuePair<int, Vector2Int>(knight, V(2, 1)),
                new KeyValuePair<int, Vector2Int>(rook, V(5, 1))
            });
            AssertTrue(RunState.TryGetLastPlacement(knight, out var knightPos), "ナイトの配置を記憶している");
            AssertEqual(V(2, 1), knightPos, "ナイトの配置");
            AssertTrue(RunState.TryGetLastPlacement(rook, out var rookPos), "ルークの配置を記憶している");
            AssertEqual(V(5, 1), rookPos, "ルークの配置");
            AssertTrue(!RunState.TryGetLastPlacement(bishop, out _), "保存していない駒は記憶なし");

            // 置き換え：以前の記憶は消える
            RunState.SavePlacement(new List<KeyValuePair<int, Vector2Int>>
            {
                new KeyValuePair<int, Vector2Int>(bishop, V(3, 2))
            });
            AssertTrue(!RunState.TryGetLastPlacement(knight, out _), "置き換えで以前の記憶は消える");
            AssertTrue(RunState.TryGetLastPlacement(bishop, out var bishopPos), "新しい記憶");
            AssertEqual(V(3, 2), bishopPos, "ビショップの配置");

            // 名簿に無いIDは無視される
            RunState.SavePlacement(new List<KeyValuePair<int, Vector2Int>>
            {
                new KeyValuePair<int, Vector2Int>(UnknownRosterId, V(1, 1))
            });
            AssertTrue(!RunState.TryGetLastPlacement(UnknownRosterId, out _), "名簿に無いIDは記憶しない");
            AssertTrue(!RunState.TryGetLastPlacement(bishop, out _), "置き換えで前の記憶は消える");

            // nullで全消去
            RunState.SavePlacement(new List<KeyValuePair<int, Vector2Int>>
            {
                new KeyValuePair<int, Vector2Int>(bishop, V(3, 2))
            });
            RunState.SavePlacement(null);
            AssertTrue(!RunState.TryGetLastPlacement(bishop, out _), "nullで全て消える");

            // Resetで消える
            RunState.SavePlacement(new List<KeyValuePair<int, Vector2Int>>
            {
                new KeyValuePair<int, Vector2Int>(pawn, V(4, 2))
            });
            RunState.Reset();
            InitDefaultRoster();
            AssertTrue(!RunState.TryGetLastPlacement(IdOf(PieceType.Pawn), out _), "Resetで配置の記憶が消える");
        }

        private static void F_Reset()
        {
            // 状態を変える
            InitDefaultRoster();
            int knight = IdOf(PieceType.Knight);
            int rook = IdOf(PieceType.Rook);

            var item = SimpleItem();
            RunState.Inventory.Add(item);
            var oldInventory = RunState.Inventory;
            RunState.TryEquip(knight, 0, item);
            RunState.MarkPieceDead(rook);
            RunState.SetPieceGrowth(knight, 9, 2);
            RunState.CurrentFloor = 7;
            RunState.NextEncounter = new EncounterPlan(7, null);
            RunState.RecordVictory(3, 3, 1);
            RunState.AddSkillPoints(5);
            RunState.TryAcquireSkill("sense_1");
            int oldSeed = RunState.RunSeed;

            RunState.Reset();

            AssertTrue(!ReferenceEquals(oldInventory, RunState.Inventory), "所持品は新しいインスタンス");
            AssertEqual(0, RunState.Inventory.Items.Count, "所持品が空");
            AssertEqual(0, RunState.Roster.Count, "名簿が空");
            AssertTrue(!RunState.RosterInitialized, "名簿は未初期化に戻る");
            AssertEqual(0, RunState.GetEquipped(knight).Count, "名簿が空なので装備一覧も空");
            AssertTrue(!RunState.IsPieceDead(rook), "墓地の駒がいない");
            AssertEqual(1, RunState.CurrentFloor, "階数は1");
            AssertTrue(RunState.NextEncounter == null, "次の階の計画はnull");
            AssertEqual(0, RunState.FloorsCleared, "クリアした階");
            AssertEqual(0, RunState.EnemiesDefeated, "倒した敵");
            AssertEqual(0, RunState.ItemsCollected, "獲得した装備");
            AssertEqual(0, RunState.PiecesLost, "失った駒");
            AssertEqual(0, RunState.SkillPoints, "スキルポイント");
            AssertEqual(0, RunState.OwnedSkills.Count, "取得済みスキル");

            // 新しい名簿は、装備・墓地・成長が初期状態
            InitDefaultRoster();
            RunState.TryGetRosterPiece(IdOf(PieceType.Knight), out var freshKnight);
            AssertTrue(freshKnight.slots[0] == null, "新しい名簿の装備は空");
            AssertTrue(!freshKnight.isDead, "新しい名簿に墓地の駒はいない");
            AssertEqual(0, freshKnight.xp, "新しい名簿の経験値は0");
            AssertEqual(1, freshKnight.rank, "新しい名簿のrankは1");
            AssertEqual(RunState.SlotsPerPiece, freshKnight.slots.Length, "スロット数は3のまま");

            // 乱数シードが新しく決まる（極めて低い確率で一致しうるため、3回試す）
            bool changed = false;
            for (int i = 0; i < 3 && !changed; i++)
            {
                RunState.Reset();
                changed = RunState.RunSeed != oldSeed;
            }
            AssertTrue(changed, "Resetでランの乱数シードが新しく決まる");
        }

        // ---------------------------------------------------------------
        // M. 名簿（1体ごとの管理）・PlacementController
        // ---------------------------------------------------------------

        private static void M_RosterIndependence()
        {
            RunState.InitializeRoster(new[] { PieceType.Pawn, PieceType.Pawn, PieceType.Knight });
            AssertEqual(3, RunState.Roster.Count, "名簿は3体");
            int p1 = RunState.Roster[0].id;
            int p2 = RunState.Roster[1].id;
            int k = RunState.Roster[2].id;
            AssertEqual(1, p1, "1体目のID");
            AssertEqual(2, p2, "2体目のID");
            AssertEqual(3, k, "3体目のID");
            AssertEqual(PieceType.Pawn, RunState.Roster[0].type, "1体目はポーン");
            AssertEqual(PieceType.Pawn, RunState.Roster[1].type, "2体目もポーン");

            // 装備
            var a = SimpleItem("A");
            var b = SimpleItem("B");
            RunState.Inventory.Add(a);
            RunState.Inventory.Add(b);
            AssertTrue(RunState.TryEquip(p1, 0, a), "1体目のポーンに装備");
            AssertTrue(RunState.TryEquip(p2, 0, b), "2体目のポーンに装備");
            AssertTrue(ReferenceEquals(RunState.GetEquipped(p1)[0], a), "1体目の装備");
            AssertTrue(ReferenceEquals(RunState.GetEquipped(p2)[0], b), "2体目の装備");
            AssertTrue(RunState.GetEquipped(k)[0] == null, "ナイトの装備は空");
            AssertTrue(RunState.Unequip(p1, 0), "1体目の装備を外す");
            AssertTrue(RunState.Inventory.Contains(a), "外した装備は所持品に戻る");
            AssertTrue(ReferenceEquals(RunState.GetEquipped(p2)[0], b), "2体目の装備は残る");
            RunState.TryEquip(p1, 0, a);

            // 墓地：1体目だけが倒れる
            RunState.MarkPieceDead(p1);
            AssertTrue(RunState.IsPieceDead(p1), "1体目は墓地");
            AssertTrue(!RunState.IsPieceDead(p2), "2体目は生存");
            AssertTrue(RunState.Inventory.Contains(a), "1体目の装備は所持品に戻る");
            AssertTrue(ReferenceEquals(RunState.GetEquipped(p2)[0], b), "2体目の装備は残る");
            var c = SimpleItem("C");
            RunState.Inventory.Add(c);
            AssertTrue(!RunState.TryEquip(p1, 1, c), "墓地の1体目には装備できない");
            AssertTrue(RunState.TryEquip(p2, 1, c), "生存している2体目には装備できる");

            // 蘇生：生存している2体目は蘇生できず、1体目だけが蘇生できる
            var d = SimpleItem("D");
            RunState.Inventory.Add(d);
            AssertTrue(!RunState.TryRevive(p2, d), "生存している駒は蘇生できない");
            AssertTrue(RunState.TryRevive(p1, d), "墓地の1体目を蘇生できる");
            AssertTrue(!RunState.IsPieceDead(p1), "1体目が蘇生した");
            AssertTrue(!RunState.Inventory.Contains(d), "装備が1つ消費される");
            AssertTrue(RunState.GetEquipped(p1)[0] == null, "蘇生した駒の装備は空");

            // 配置の記憶
            RunState.SavePlacement(new List<KeyValuePair<int, Vector2Int>>
            {
                new KeyValuePair<int, Vector2Int>(p1, V(1, 1)),
                new KeyValuePair<int, Vector2Int>(p2, V(2, 1))
            });
            AssertTrue(RunState.TryGetLastPlacement(p1, out var pos1) && pos1 == V(1, 1), "1体目の配置");
            AssertTrue(RunState.TryGetLastPlacement(p2, out var pos2) && pos2 == V(2, 1), "2体目の配置");
            AssertTrue(!RunState.TryGetLastPlacement(k, out _), "ナイトは記憶なし");
            RunState.SavePlacement(new List<KeyValuePair<int, Vector2Int>>
            {
                new KeyValuePair<int, Vector2Int>(p2, V(5, 2))
            });
            AssertTrue(!RunState.TryGetLastPlacement(p1, out _), "置き換えで1体目の記憶は消える");
            AssertTrue(RunState.TryGetLastPlacement(p2, out var pos2b) && pos2b == V(5, 2), "2体目の新しい配置");

            // 成長（経験値・ランク）
            RunState.SetPieceGrowth(p1, 12, 2);
            RunState.TryGetRosterPiece(p1, out var piece1);
            RunState.TryGetRosterPiece(p2, out var piece2);
            AssertEqual(12, piece1.xp, "1体目の経験値");
            AssertEqual(2, piece1.rank, "1体目のランク");
            AssertEqual(0, piece2.xp, "2体目の経験値は変わらない");
            AssertEqual(1, piece2.rank, "2体目のランクは変わらない");
            RunState.SetPieceGrowth(p2, 4, 1);
            AssertEqual(12, piece1.xp, "2体目の更新で1体目の経験値は変わらない");
            AssertEqual(2, piece1.rank, "2体目の更新で1体目のランクは変わらない");
            AssertEqual(4, piece2.xp, "2体目の経験値");
        }

        private static void M_RosterReset()
        {
            RunState.InitializeRoster(new[] { PieceType.Knight, PieceType.Rook });
            AssertTrue(RunState.RosterInitialized, "InitializeRosterで初期化済みになる");
            AssertEqual(1, RunState.Roster[0].id, "IDは1から");
            AssertEqual(2, RunState.Roster[1].id, "IDは順に付く");

            var added = RunState.AddToRoster(PieceType.Pawn);
            AssertTrue(added != null, "名簿に追加できる");
            AssertEqual(3, added.id, "追加した駒のID");
            AssertTrue(RunState.TryGetRosterPiece(3, out var found) && ReferenceEquals(found, added), "IDで引ける");
            AssertTrue(!RunState.TryGetRosterPiece(99, out _), "存在しないIDは引けない");

            RunState.Reset();
            AssertEqual(0, RunState.Roster.Count, "Resetで名簿が空になる");
            AssertTrue(!RunState.RosterInitialized, "Resetで未初期化に戻る");

            var first = RunState.AddToRoster(PieceType.Knight);
            AssertEqual(1, first.id, "Resetの後はIDが1から");

            RunState.InitializeRoster(new[] { PieceType.Rook });
            AssertEqual(1, RunState.Roster.Count, "InitializeRosterは名簿を作り直す");
            AssertEqual(1, RunState.Roster[0].id, "作り直した名簿のIDも1から");
            AssertEqual(PieceType.Rook, RunState.Roster[0].type, "作り直した名簿の種類");
        }

        private static void M_RosterInit()
        {
            RunState.InitializeRoster(new[]
            {
                PieceType.Knight, PieceType.Queen, PieceType.King, PieceType.Pawn,
                PieceType.Paladin, PieceType.EliteCavalier
            });

            AssertEqual(3, RunState.Roster.Count, "対象外の種類は無視される");
            AssertEqual(PieceType.Knight, RunState.Roster[0].type, "ナイトは入る");
            AssertEqual(PieceType.Queen, RunState.Roster[1].type, "クイーンは入る");
            AssertEqual(PieceType.Pawn, RunState.Roster[2].type, "ポーンは入る");
            AssertEqual(1, RunState.Roster[0].id, "IDは1");
            AssertEqual(2, RunState.Roster[1].id, "IDは連番");
            AssertEqual(3, RunState.Roster[2].id, "IDは連番（無視した種類は番号を使わない）");
            AssertTrue(RunState.RosterInitialized, "初期化済み");

            AssertTrue(RunState.AddToRoster(PieceType.King) == null, "キングは追加できない");
            AssertTrue(RunState.AddToRoster(PieceType.Paladin) == null, "パラディンは追加できない");
            AssertTrue(RunState.AddToRoster(PieceType.EliteCavalier) == null, "精鋭騎兵は追加できない");
            AssertEqual(3, RunState.Roster.Count, "追加に失敗しても名簿は変わらない");

            var addedQueen = RunState.AddToRoster(PieceType.Queen);
            AssertTrue(addedQueen != null && addedQueen.id == 4, "クイーンは追加できる");
            AssertEqual(4, RunState.Roster.Count, "クイーンを追加すると名簿は4体");

            RunState.InitializeRoster(null);
            AssertEqual(0, RunState.Roster.Count, "nullなら空の名簿");
            AssertTrue(RunState.RosterInitialized, "nullでも初期化済みになる");
        }

        private static void M_RosterNames()
        {
            RunState.InitializeRoster(new[]
            {
                PieceType.Knight, PieceType.Pawn, PieceType.Pawn, PieceType.Rook, PieceType.Bishop
            });

            AssertEqual("ナイト", RosterNames.GetDisplayName(RunState.Roster[0]), "1体だけの種類は番号なし（ナイト）");
            AssertEqual("ポーン(1)", RosterNames.GetDisplayName(RunState.Roster[1]), "2体いる種類は(1)");
            AssertEqual("ポーン(2)", RosterNames.GetDisplayName(RunState.Roster[2]), "2体いる種類は(2)");
            AssertEqual("ルーク", RosterNames.GetDisplayName(RunState.Roster[3]), "ルーク");
            AssertEqual("ビショップ", RosterNames.GetDisplayName(RunState.Roster[4]), "ビショップ");

            // 死亡中の駒も数える（番号が変わらない）
            RunState.MarkPieceDead(RunState.Roster[1].id);
            AssertEqual("ポーン(1)", RosterNames.GetDisplayName(RunState.Roster[1]), "死亡中でも番号は変わらない");
            AssertEqual("ポーン(2)", RosterNames.GetDisplayName(RunState.Roster[2]), "2体目の番号も変わらない");

            // 追加で同じ種類が2体になると、番号が付く
            var secondKnight = RunState.AddToRoster(PieceType.Knight);
            AssertEqual("ナイト(1)", RosterNames.GetDisplayName(RunState.Roster[0]), "ナイトが2体になると(1)");
            AssertEqual("ナイト(2)", RosterNames.GetDisplayName(secondKnight), "追加したナイトは(2)");
            AssertEqual("ルーク", RosterNames.GetDisplayName(RunState.Roster[3]), "他の種類は番号なしのまま");

            AssertEqual("", RosterNames.GetDisplayName(null), "nullは空文字");
            AssertEqual("ナイト", RosterNames.GetTypeName(PieceType.Knight), "駒種の名前（ナイト）");
            AssertEqual("ルーク", RosterNames.GetTypeName(PieceType.Rook), "駒種の名前（ルーク）");
            AssertEqual("ビショップ", RosterNames.GetTypeName(PieceType.Bishop), "駒種の名前（ビショップ）");
            AssertEqual("ポーン", RosterNames.GetTypeName(PieceType.Pawn), "駒種の名前（ポーン）");
            AssertEqual("クイーン", RosterNames.GetTypeName(PieceType.Queen), "駒種の名前（クイーン）");

            // クイーンが1体のときは番号なし。2体になると番号が付く
            var queen = RunState.AddToRoster(PieceType.Queen);
            AssertEqual("クイーン", RosterNames.GetDisplayName(queen), "クイーンが1体なら番号なし");
            var secondQueen = RunState.AddToRoster(PieceType.Queen);
            AssertEqual("クイーン(1)", RosterNames.GetDisplayName(queen), "クイーンが2体なら(1)");
            AssertEqual("クイーン(2)", RosterNames.GetDisplayName(secondQueen), "クイーンが2体なら(2)");
        }

        private static void M_PlacementController()
        {
            var board = new BoardState(8, 8, V(4, 0));
            var king = Player(PieceType.King, 4, 0, 20, 0);
            board.PlacePiece(king);

            // 同じ種類（ポーン）が2体
            var pawnA = Player(PieceType.Pawn, 0, 0, 10, 3);
            var pawnB = Player(PieceType.Pawn, 0, 0, 10, 3);
            var knight = Player(PieceType.Knight, 0, 0, 10, 3);
            var controller = new PlacementController(board, new[] { pawnA, pawnB, knight }, 3);

            AssertEqual(3, controller.PendingInstanceIds.Count, "配置待ちは3体");
            AssertTrue(!controller.IsComplete, "未配置なので完了していない");

            // 片方だけ配置できる
            AssertEqual(PlacementResult.Success, controller.PlacePendingPiece(pawnA.instanceId, V(2, 1)), "ポーンAを配置");
            AssertTrue(board.TryGetPlayerPiece(V(2, 1), out var placedA) && placedA.instanceId == pawnA.instanceId, "配置されたのはポーンA");
            var pending = new List<int>(controller.PendingInstanceIds);
            AssertEqual(2, pending.Count, "配置待ちは2体");
            AssertTrue(!pending.Contains(pawnA.instanceId), "ポーンAは配置待ちから外れる");
            AssertTrue(pending.Contains(pawnB.instanceId), "同じ種類のポーンBはまだ配置待ち");

            // 判定の順序：未登録 → 盤面外 → 自陣外 → 占有
            AssertEqual(PlacementResult.PieceNotPending, controller.PlacePendingPiece(9999, V(100, 100)), "未登録のIDは、場所より先にPieceNotPending");
            AssertEqual(PlacementResult.PieceNotPending, controller.PlacePendingPiece(pawnA.instanceId, V(5, 1)), "配置済みの駒は配置待ちではない");
            AssertEqual(PlacementResult.OutOfBounds, controller.PlacePendingPiece(knight.instanceId, V(-1, 0)), "盤面外");
            AssertEqual(PlacementResult.OutsideDeploymentZone, controller.PlacePendingPiece(knight.instanceId, V(0, 5)), "自陣外");
            AssertEqual(PlacementResult.TileOccupied, controller.PlacePendingPiece(knight.instanceId, V(2, 1)), "占有されている");
            AssertTrue(new List<int>(controller.PendingInstanceIds).Contains(knight.instanceId), "失敗した駒は配置待ちのまま");

            // 全員を配置すると完了
            AssertEqual(PlacementResult.Success, controller.PlacePendingPiece(pawnB.instanceId, V(3, 1)), "ポーンBを配置");
            AssertTrue(!controller.IsComplete, "まだナイトが配置待ち");
            AssertEqual(PlacementResult.Success, controller.PlacePendingPiece(knight.instanceId, V(5, 1)), "ナイトを配置");
            AssertTrue(controller.IsComplete, "全員配置すると完了");
            AssertEqual(0, controller.PendingInstanceIds.Count, "配置待ちは空");

            // 片方だけ取り消せる
            AssertEqual(PlacementResult.Success, controller.RemovePlacedPiece(pawnA.instanceId), "ポーンAの配置を取り消す");
            AssertTrue(!board.TryGetPlayerPiece(V(2, 1), out _), "ポーンAが盤面から消える");
            AssertTrue(board.TryGetPlayerPiece(V(3, 1), out var stillB) && stillB.instanceId == pawnB.instanceId, "同じ種類のポーンBは配置されたまま");
            AssertTrue(new List<int>(controller.PendingInstanceIds).Contains(pawnA.instanceId), "ポーンAは配置待ちに戻る");
            AssertTrue(!controller.IsComplete, "取り消すと完了でなくなる");

            // 取り消した駒は、別のマスへ置き直せる
            AssertEqual(PlacementResult.Success, controller.PlacePendingPiece(pawnA.instanceId, V(6, 2)), "ポーンAを置き直す");
            AssertTrue(board.TryGetPlayerPiece(V(6, 2), out var movedA) && movedA.instanceId == pawnA.instanceId, "置き直したポーンA");
            AssertTrue(controller.IsComplete, "再び完了");

            // 配置待ちの駒・未登録の駒は取り消せない
            controller.RemovePlacedPiece(pawnA.instanceId);
            AssertEqual(PlacementResult.PieceNotPending, controller.RemovePlacedPiece(pawnA.instanceId), "既に配置待ちの駒はPieceNotPending");
            AssertEqual(PlacementResult.PieceNotPending, controller.RemovePlacedPiece(9999), "未登録のIDはPieceNotPending");

            // キングは取り消せない
            AssertEqual(PlacementResult.PieceNotPending, controller.RemovePlacedPiece(king.instanceId), "キングは対象外");
            AssertTrue(board.TryGetPlayerPiece(V(4, 0), out var stillKing) && stillKing.pieceType == PieceType.King, "キングは盤面に残る");
            AssertTrue(!new List<int>(controller.PendingInstanceIds).Contains(king.instanceId), "キングは配置待ちにならない");

            // 自陣の判定
            AssertTrue(controller.IsInDeploymentZone(V(0, 2)), "y=2は自陣");
            AssertTrue(!controller.IsInDeploymentZone(V(0, 3)), "y=3は自陣外");
            AssertTrue(!controller.IsInDeploymentZone(V(-1, 0)), "盤面外は自陣外");
            AssertTrue(!controller.IsInDeploymentZone(V(8, 0)), "盤面外は自陣外（右）");

            // instanceIdが重複していたら、例外にせず先のものを優先する
            var board2 = new BoardState(8, 8, V(4, 0));
            var original = Player(PieceType.Rook, 0, 0, 10, 3);
            var duplicate = original;
            duplicate.maxHp = 99;
            var controller2 = new PlacementController(board2, new[] { original, duplicate }, 3);
            AssertEqual(1, controller2.PendingInstanceIds.Count, "重複したIDは1件にまとまる");
            AssertEqual(PlacementResult.Success, controller2.PlacePendingPiece(original.instanceId, V(1, 1)), "配置できる");
            AssertTrue(board2.TryGetPlayerPiece(V(1, 1), out var placed) && placed.maxHp == 10, "先に渡したスナップショットが優先される");
        }

        // ---------------------------------------------------------------
        // G. KingSkillCatalog
        // ---------------------------------------------------------------

        private static void G_Catalog()
        {
            var ids = new HashSet<string>();
            foreach (var skill in KingSkillCatalog.All)
            {
                AssertTrue(!string.IsNullOrEmpty(skill.id), "idが空でない");
                AssertTrue(ids.Add(skill.id), $"idが重複: {skill.id}");
                AssertTrue(skill.cost > 0, $"{skill.id}：コストが0より大きい");
                AssertTrue(!string.IsNullOrEmpty(skill.displayName), $"{skill.id}：表示名が空");
                AssertTrue(!string.IsNullOrEmpty(skill.description), $"{skill.id}：説明が空");
                AssertTrue(skill.tier >= 1 && skill.tier <= 3, $"{skill.id}：tierは1〜3（UIが3段まで）");
                AssertTrue(skill.prerequisites != null, $"{skill.id}：前提の配列がnullでない");
                AssertTrue(KingSkillCatalog.TryGet(skill.id, out var found) && ReferenceEquals(found, skill), $"{skill.id}：TryGetで引ける");
            }
            AssertTrue(!KingSkillCatalog.TryGet(null, out _), "TryGet(null)はfalse");
            AssertTrue(!KingSkillCatalog.TryGet("存在しない", out _), "存在しないidはfalse");

            // 前提のidが存在する・自分自身を前提にしない
            foreach (var skill in KingSkillCatalog.All)
            {
                foreach (var prerequisite in skill.prerequisites)
                {
                    AssertTrue(ids.Contains(prerequisite), $"{skill.id}：前提 {prerequisite} が存在しない");
                    AssertTrue(prerequisite != skill.id, $"{skill.id}：自分自身を前提にしている");
                }
            }

            // 循環がない（深さ優先探索）
            var state = new Dictionary<string, int>(); // 0=未訪問 1=探索中 2=完了
            foreach (var skill in KingSkillCatalog.All) VisitSkill(skill.id, state);

            // 全てのスキルが、十分なポイントがあれば取得できる（前提の連鎖が詰まらない）
            RunState.Reset();
            RunState.AddSkillPoints(10000);
            int guard = 0;
            bool progress = true;
            while (progress && guard++ < 100)
            {
                progress = false;
                foreach (var skill in KingSkillCatalog.All)
                {
                    if (RunState.CanAcquireSkill(skill.id) && RunState.TryAcquireSkill(skill.id)) progress = true;
                }
            }
            foreach (var skill in KingSkillCatalog.All)
                AssertTrue(RunState.HasSkill(skill.id), $"{skill.id}：十分なポイントがあっても取得できない");
            AssertEqual(KingSkillCatalog.All.Count, RunState.OwnedSkills.Count, "全てのスキルを取得できる");
        }

        private static void VisitSkill(string id, Dictionary<string, int> state)
        {
            state.TryGetValue(id, out int current);
            if (current == 2) return;
            if (current == 1) Fail($"スキルの前提に循環がある（{id}）");

            state[id] = 1;
            KingSkillCatalog.TryGet(id, out var skill);
            foreach (var prerequisite in skill.prerequisites) VisitSkill(prerequisite, state);
            state[id] = 2;
        }

        // ---------------------------------------------------------------
        // H. KeyBindings
        // ---------------------------------------------------------------

        private static void ResetKeyBindingsStatics()
        {
            var method = typeof(KeyBindings).GetMethod("ResetStatics", BindingFlags.NonPublic | BindingFlags.Static);
            if (method == null) Fail("KeyBindings.ResetStatics が見つからない（リフレクション）。KeyBindingsの実装が変わった可能性");
            method.Invoke(null, null);
        }

        /// <summary>
        /// KeyBindingsのテストを、保存データ（PlayerPrefs）を壊さずに実行する。
        /// 前：該当キーを退避して削除し、静的状態をリセット。後：静的状態をリセットして、退避した値を復元する。
        /// </summary>
        private static void WithCleanKeyBindings(Action body)
        {
            bool had = PlayerPrefs.HasKey(KeyBindingsPrefsKey);
            string saved = PlayerPrefs.GetString(KeyBindingsPrefsKey, "");
            try
            {
                ResetKeyBindingsStatics();
                PlayerPrefs.DeleteKey(KeyBindingsPrefsKey);
                body();
            }
            finally
            {
                ResetKeyBindingsStatics();
                if (had) PlayerPrefs.SetString(KeyBindingsPrefsKey, saved);
                else PlayerPrefs.DeleteKey(KeyBindingsPrefsKey);
                PlayerPrefs.Save();
            }
        }

        private static void AssertEntry(KeyBindingEntry entry, Key key, bool shift, string message)
        {
            AssertEqual(key, entry.key, message + "（キー）");
            AssertEqual(shift, entry.shift, message + "（Shift）");
        }

        private static void H_Defaults()
        {
            AssertEntry(KeyBindings.GetBinding(GameAction.MoveUp, 0), Key.UpArrow, false, "上：スロット0");
            AssertEntry(KeyBindings.GetBinding(GameAction.MoveUp, 1), Key.W, false, "上：スロット1");
            AssertEntry(KeyBindings.GetBinding(GameAction.MoveDown, 0), Key.DownArrow, false, "下：スロット0");
            AssertEntry(KeyBindings.GetBinding(GameAction.MoveDown, 1), Key.S, false, "下：スロット1");
            AssertEntry(KeyBindings.GetBinding(GameAction.MoveLeft, 0), Key.LeftArrow, false, "左：スロット0");
            AssertEntry(KeyBindings.GetBinding(GameAction.MoveLeft, 1), Key.A, false, "左：スロット1");
            AssertEntry(KeyBindings.GetBinding(GameAction.MoveRight, 0), Key.RightArrow, false, "右：スロット0");
            AssertEntry(KeyBindings.GetBinding(GameAction.MoveRight, 1), Key.D, false, "右：スロット1");
            AssertEntry(KeyBindings.GetBinding(GameAction.Confirm, 0), Key.Enter, false, "決定：スロット0");
            AssertEntry(KeyBindings.GetBinding(GameAction.Confirm, 1), Key.NumpadEnter, false, "決定：スロット1");
            AssertEntry(KeyBindings.GetBinding(GameAction.Cancel, 0), Key.Escape, false, "キャンセル：スロット0");
            AssertEntry(KeyBindings.GetBinding(GameAction.Cancel, 1), Key.Backspace, false, "キャンセル：スロット1");
            AssertEntry(KeyBindings.GetBinding(GameAction.NextPiece, 0), Key.Tab, false, "次の駒：スロット0");
            AssertEntry(KeyBindings.GetBinding(GameAction.NextPiece, 1), Key.None, false, "次の駒：スロット1は未設定");
            AssertEntry(KeyBindings.GetBinding(GameAction.PrevPiece, 0), Key.Tab, true, "前の駒：Shift+Tab");
            AssertEntry(KeyBindings.GetBinding(GameAction.PrevPiece, 1), Key.None, false, "前の駒：スロット1は未設定");
            AssertEntry(KeyBindings.GetBinding(GameAction.EndTurn, 0), Key.Space, false, "ターン終了：スロット0");
            AssertEntry(KeyBindings.GetBinding(GameAction.EndTurn, 1), Key.None, false, "ターン終了：スロット1は未設定");
            AssertEntry(KeyBindings.GetBinding(GameAction.OpenSettings, 0), Key.F1, false, "設定を開く：スロット0");
            AssertEntry(KeyBindings.GetBinding(GameAction.OpenSettings, 1), Key.None, false, "設定を開く：スロット1は未設定");

            // 範囲外のスロットは未設定として返る
            AssertEntry(KeyBindings.GetBinding(GameAction.MoveUp, 2), Key.None, false, "範囲外のスロット");
            AssertEntry(KeyBindings.GetBinding(GameAction.MoveUp, -1), Key.None, false, "負のスロット");

            // 全ての操作が定義されている
            foreach (GameAction action in Enum.GetValues(typeof(GameAction)))
            {
                AssertTrue(KeyBindings.GetLabel(action) != "未設定", $"{action}：初期設定で1つ以上割り当てがある");
                AssertTrue(!string.IsNullOrEmpty(GameActionInfo.GetDisplayName(action)), $"{action}：表示名がある");
            }
            AssertEqual(2, KeyBindings.SlotCount, "1つの操作につき2スロット");
        }

        private static void H_SetConflict()
        {
            // 既に他の操作が使っているキー（S：下の移動のスロット1）を、別の操作に割り当てる
            var cleared = KeyBindings.Set(GameAction.MoveUp, 1, new KeyBindingEntry(Key.S));
            AssertTrue(cleared.HasValue && cleared.Value == GameAction.MoveDown, "同じ内容を使っていた「下」が解除される");
            AssertEntry(KeyBindings.GetBinding(GameAction.MoveUp, 1), Key.S, false, "上のスロット1にSが入る");
            AssertEntry(KeyBindings.GetBinding(GameAction.MoveDown, 1), Key.None, false, "下のスロット1は未設定になる");
            AssertEntry(KeyBindings.GetBinding(GameAction.MoveDown, 0), Key.DownArrow, false, "下のスロット0は変わらない");

            // Shiftの有無が違えば、別の内容として扱う（Tabは次の駒、Shift+Tabは前の駒）
            var noConflict = KeyBindings.Set(GameAction.EndTurn, 1, new KeyBindingEntry(Key.Tab, false));
            AssertTrue(noConflict.HasValue && noConflict.Value == GameAction.NextPiece, "Tab（Shiftなし）は「次の駒」と衝突して解除する");
            AssertEntry(KeyBindings.GetBinding(GameAction.PrevPiece, 0), Key.Tab, true, "Shift+Tabの「前の駒」は影響を受けない");
            AssertEntry(KeyBindings.GetBinding(GameAction.NextPiece, 0), Key.None, false, "「次の駒」のスロット0は未設定");

            // 同じ操作・同じスロットへの同じ割り当ては衝突しない
            var self = KeyBindings.Set(GameAction.MoveLeft, 0, new KeyBindingEntry(Key.LeftArrow));
            AssertTrue(!self.HasValue, "自分自身は解除されない");
            AssertEntry(KeyBindings.GetBinding(GameAction.MoveLeft, 0), Key.LeftArrow, false, "割り当ては維持される");

            // 同じ操作の別スロットが同じ内容なら、そちらが解除される
            var sameAction = KeyBindings.Set(GameAction.MoveLeft, 1, new KeyBindingEntry(Key.LeftArrow));
            AssertTrue(sameAction.HasValue && sameAction.Value == GameAction.MoveLeft, "同じ操作の別スロットも解除対象");
            AssertEntry(KeyBindings.GetBinding(GameAction.MoveLeft, 0), Key.None, false, "スロット0が解除される");
            AssertEntry(KeyBindings.GetBinding(GameAction.MoveLeft, 1), Key.LeftArrow, false, "スロット1に入る");

            // 無効なキー（Key.None）はそのスロットを未設定にする
            var none = KeyBindings.Set(GameAction.MoveRight, 0, new KeyBindingEntry(Key.None));
            AssertTrue(!none.HasValue, "Key.Noneは何も解除しない");
            AssertEntry(KeyBindings.GetBinding(GameAction.MoveRight, 0), Key.None, false, "スロットが未設定になる");

            // 範囲外のスロットは何も起きない
            var outOfRange = KeyBindings.Set(GameAction.Confirm, 5, new KeyBindingEntry(Key.Q));
            AssertTrue(!outOfRange.HasValue, "範囲外のスロットはnull");
            AssertEntry(KeyBindings.GetBinding(GameAction.Confirm, 0), Key.Enter, false, "他の割り当ては変わらない");

            // Shift付きの割り当て
            KeyBindings.Set(GameAction.OpenSettings, 1, new KeyBindingEntry(Key.F2, true));
            AssertEntry(KeyBindings.GetBinding(GameAction.OpenSettings, 1), Key.F2, true, "Shift+F2を割り当てられる");
        }

        private static void H_ClearReset()
        {
            int changed = 0;
            Action handler = () => changed++;
            KeyBindings.Changed += handler;
            try
            {
                KeyBindings.Clear(GameAction.MoveUp, 0);
                AssertEntry(KeyBindings.GetBinding(GameAction.MoveUp, 0), Key.None, false, "Clearでスロットが未設定になる");
                AssertEntry(KeyBindings.GetBinding(GameAction.MoveUp, 1), Key.W, false, "他のスロットは変わらない");
                AssertEqual(1, changed, "Clearで変更通知が出る");

                KeyBindings.Clear(GameAction.MoveUp, 9);
                AssertEqual(1, changed, "範囲外のClearでは通知しない");

                KeyBindings.Set(GameAction.Confirm, 0, new KeyBindingEntry(Key.Z));
                AssertEqual(2, changed, "Setで変更通知が出る");

                KeyBindings.ResetToDefault();
                AssertEqual(3, changed, "ResetToDefaultで変更通知が出る");
                AssertEntry(KeyBindings.GetBinding(GameAction.MoveUp, 0), Key.UpArrow, false, "初期設定に戻る（上）");
                AssertEntry(KeyBindings.GetBinding(GameAction.Confirm, 0), Key.Enter, false, "初期設定に戻る（決定）");
                AssertEntry(KeyBindings.GetBinding(GameAction.PrevPiece, 0), Key.Tab, true, "初期設定に戻る（前の駒）");
            }
            finally
            {
                KeyBindings.Changed -= handler;
            }
        }

        private static void H_Labels()
        {
            AssertEqual("↑ / W", KeyBindings.GetLabel(GameAction.MoveUp), "上のラベル");
            AssertEqual("Tab", KeyBindings.GetLabel(GameAction.NextPiece), "次の駒のラベル");
            AssertEqual("Shift+Tab", KeyBindings.GetLabel(GameAction.PrevPiece), "前の駒のラベル");
            AssertEqual("Enter / NumpadEnter", KeyBindings.GetLabel(GameAction.Confirm), "決定のラベル");
            AssertEqual("Esc / Backspace", KeyBindings.GetLabel(GameAction.Cancel), "キャンセルのラベル");
            AssertEqual("Space", KeyBindings.GetLabel(GameAction.EndTurn), "ターン終了のラベル");
            AssertEqual("F1", KeyBindings.GetLabel(GameAction.OpenSettings), "設定を開くのラベル");

            AssertEqual("↑↓←→/WSAD", KeyBindings.GetMoveLabel(), "移動のまとめラベル");

            // 未設定
            KeyBindings.Clear(GameAction.EndTurn, 0);
            AssertEqual("未設定", KeyBindings.GetLabel(GameAction.EndTurn), "全て未設定なら「未設定」");
            AssertEqual("未設定", KeyBindings.GetEntryLabel(default), "GetEntryLabel(未設定)");
            AssertEqual("Q", KeyBindings.GetEntryLabel(new KeyBindingEntry(Key.Q)), "GetEntryLabel(Q)");
            AssertEqual("Shift+Q", KeyBindings.GetEntryLabel(new KeyBindingEntry(Key.Q, true)), "GetEntryLabel(Shift+Q)");

            // 数字キーは「Digit」を省く
            KeyBindings.Set(GameAction.OpenSettings, 1, new KeyBindingEntry(Key.Digit1));
            AssertEqual("F1 / 1", KeyBindings.GetLabel(GameAction.OpenSettings), "数字キーは数字だけ表示");

            // 移動が全て未設定なら「未設定」
            foreach (var direction in new[] { GameAction.MoveUp, GameAction.MoveDown, GameAction.MoveLeft, GameAction.MoveRight })
            {
                KeyBindings.Clear(direction, 0);
                KeyBindings.Clear(direction, 1);
            }
            AssertEqual("未設定", KeyBindings.GetMoveLabel(), "移動が全て未設定なら「未設定」");
        }

        private static void H_Persistence()
        {
            KeyBindings.Set(GameAction.MoveUp, 1, new KeyBindingEntry(Key.I));
            KeyBindings.Set(GameAction.PrevPiece, 1, new KeyBindingEntry(Key.Q, true));
            KeyBindings.Clear(GameAction.Cancel, 1);

            // 静的状態を捨てて、PlayerPrefsから読み直す
            ResetKeyBindingsStatics();
            AssertEntry(KeyBindings.GetBinding(GameAction.MoveUp, 1), Key.I, false, "保存した割り当てが復元される");
            AssertEntry(KeyBindings.GetBinding(GameAction.PrevPiece, 1), Key.Q, true, "Shift付きも復元される");
            AssertEntry(KeyBindings.GetBinding(GameAction.Cancel, 1), Key.None, false, "解除した割り当ても復元される");
            AssertEntry(KeyBindings.GetBinding(GameAction.MoveUp, 0), Key.UpArrow, false, "変えていない割り当ても残る");

            // 壊れた保存データは初期設定に戻る（読み込み失敗の警告がConsoleに1件出る）
            PlayerPrefs.SetString(KeyBindingsPrefsKey, "これはJSONではない{");
            ResetKeyBindingsStatics();
            AssertEntry(KeyBindings.GetBinding(GameAction.MoveUp, 1), Key.W, false, "壊れたデータは初期設定にフォールバック");
            AssertEntry(KeyBindings.GetBinding(GameAction.Confirm, 0), Key.Enter, false, "初期設定（決定）");
        }

        // ---------------------------------------------------------------
        // I. DropRules
        // ---------------------------------------------------------------

        private static void I_DropRules()
        {
            AssertEqual(3, DropRules.GetQualityTier(EnemyArchetype.Boss), "ボスの品質は3");
            AssertEqual(1, DropRules.GetQualityTier(EnemyArchetype.Scout), "スカウトの品質は1");
            AssertEqual(3, DropRules.GetQualityTier(EnemyArchetype.Retreater), "逃げる敵の品質は3");

            foreach (EnemyArchetype archetype in Enum.GetValues(typeof(EnemyArchetype)))
            {
                int baseTier = DropRules.GetQualityTier(archetype);
                for (int bonus = 0; bonus <= 10; bonus++)
                {
                    int tier = DropRules.GetBoostedQualityTier(archetype, bonus);
                    AssertTrue(tier <= 3, $"{archetype}+{bonus}：品質は3を超えない（{tier}）");
                    AssertTrue(tier >= baseTier, $"{archetype}+{bonus}：基礎より下がらない");
                    AssertEqual(Mathf.Min(3, baseTier + bonus), tier, $"{archetype}+{bonus}：品質 = min(3, 基礎+加算)");
                }
            }

            AssertEqual(1, DropRules.GetBoostedQualityTier(EnemyArchetype.Scout, 0), "スカウト+0");
            AssertEqual(2, DropRules.GetBoostedQualityTier(EnemyArchetype.Scout, 1), "スカウト+1");
            AssertEqual(3, DropRules.GetBoostedQualityTier(EnemyArchetype.Scout, 2), "スカウト+2");
            AssertEqual(3, DropRules.GetBoostedQualityTier(EnemyArchetype.Boss, 5), "ボス+5も3で頭打ち");
        }
            // ---------------------------------------------------------------
    // J. PieceSnapshotFactory
    // ---------------------------------------------------------------

    private static void J_MaxActions()
    {
        AssertEqual(1, PieceSnapshotFactory.ComputeMaxActions(null), "nullなら1");
        AssertEqual(1, PieceSnapshotFactory.ComputeMaxActions(new Dictionary<string, float>()), "空なら1");
        AssertEqual(2, PieceSnapshotFactory.ComputeMaxActions(Mods(("BonusActions", 1f))), "BonusActions=1なら2");
        AssertEqual(3, PieceSnapshotFactory.ComputeMaxActions(Mods(("BonusActions", 2f))), "BonusActions=2なら3");
        AssertEqual(2, PieceSnapshotFactory.ComputeMaxActions(Mods(("BonusActions", 1.9f))), "小数は切り捨て");
        AssertEqual(1, PieceSnapshotFactory.ComputeMaxActions(Mods(("DistanceBonusRate", 0.5f), ("DashRangeBonus", 1f))), "無関係なキーは影響しない");

        // 生成時のactionsLeft
        var player = Player(PieceType.Knight, 0, 0, 10, 3, Mods(("BonusActions", 1f)));
        AssertEqual(2, player.actionsLeft, "プレイヤー駒のactionsLeft（BonusActions込み）");
        AssertEqual(1, Player(PieceType.Rook, 0, 0, 10, 3).actionsLeft, "プレイヤー駒の通常のactionsLeft");
        AssertEqual(0, Enemy(EnemyArchetype.Scout, 0, 0, 5, 2).actionsLeft, "敵駒のactionsLeftは0");

        // その他の初期値
        var snapshot = Player(PieceType.Pawn, 2, 3, 10, 3);
        AssertEqual(1, snapshot.rank, "rankの初期値は1");
        AssertEqual(V(2, 3), snapshot.position, "position");
        AssertTrue(snapshot.isPlayerSide, "isPlayerSide");
        AssertTrue(snapshot.statModifiers != null, "statModifiersはnullでない");
        AssertEqual(0, snapshot.statusEffects.Count, "状態異常は空");

        // instanceIdは重複しない
        var a = Player(PieceType.Pawn, 0, 0, 1, 1);
        var b = Player(PieceType.Pawn, 0, 0, 1, 1);
        AssertTrue(a.instanceId != b.instanceId, "instanceIdは一意");

        // 状態異常はコピーされる（元のリストの変更が影響しない）
        var source = new List<ActiveStatusEffect>
        {
            new ActiveStatusEffect { type = StatusEffectType.Stun, remainingTurns = 2, magnitude = 0f, appliedTurn = 1 }
        };
        var enemy = PieceSnapshotFactory.Create(PieceType.King, false, V(0, 0), 5, 5, 2, null, source, EnemyArchetype.Boss);
        source[0].remainingTurns = 99;
        source.Add(new ActiveStatusEffect { type = StatusEffectType.Slow, remainingTurns = 1 });
        AssertEqual(1, enemy.statusEffects.Count, "元のリストへの追加は影響しない");
        AssertEqual(2, enemy.statusEffects[0].remainingTurns, "元の要素の変更は影響しない（ディープコピー）");
        AssertEqual(1, enemy.statusEffects[0].appliedTurn, "appliedTurnもコピーされる");
        AssertEqual(EnemyArchetype.Boss, enemy.enemyArchetype, "enemyArchetypeが保持される");
        AssertTrue(enemy.statusEffects is List<ActiveStatusEffect>, "statusEffectsはList<ActiveStatusEffect>の実体");
    }

    // ---------------------------------------------------------------
    // K. 増援
    // ---------------------------------------------------------------

    private static ReinforcementWave Wave(int turn, int count, int hp = 6, int attack = 3, int dropTierBonus = 0)
    {
        var entries = new List<ReinforcementEntry>();
        for (int i = 0; i < count; i++)
            entries.Add(new ReinforcementEntry(EnemyArchetype.Scout, hp, attack, dropTierBonus));
        return new ReinforcementWave(turn, entries);
    }

    private static void AssertWaves(EncounterPlan plan, string label, params (int turn, int count)[] expected)
    {
        AssertEqual(expected.Length, plan.reinforcementWaves.Count, $"{label}：ウェーブ数");
        for (int i = 0; i < expected.Length; i++)
        {
            AssertEqual(expected[i].turn, plan.reinforcementWaves[i].spawnTurn, $"{label}：{i + 1}回目の出現ターン");
            AssertEqual(expected[i].count, plan.reinforcementWaves[i].entries.Count, $"{label}：{i + 1}回目の体数");
        }
    }

    private static int TotalReinforcements(EncounterPlan plan)
    {
        int total = 0;
        foreach (var wave in plan.reinforcementWaves) total += wave.entries.Count;
        return total;
    }

    private static void AssertSameEnemies(EncounterPlan a, EncounterPlan b, string label)
    {
        AssertEqual(a.enemies.Count, b.enemies.Count, $"{label}：初期の敵の数");
        for (int i = 0; i < a.enemies.Count; i++)
        {
            AssertEqual(a.enemies[i].archetype, b.enemies[i].archetype, $"{label}[{i}]：種類");
            AssertEqual(a.enemies[i].position, b.enemies[i].position, $"{label}[{i}]：位置");
            AssertEqual(a.enemies[i].hp, b.enemies[i].hp, $"{label}[{i}]：HP");
            AssertEqual(a.enemies[i].attack, b.enemies[i].attack, $"{label}[{i}]：攻撃力");
        }
    }

    private static void K_PlanCompat()
    {
        // 既存の2引数の呼び出しはそのまま動き、増援は空
        var plain = new EncounterPlan(3, new List<EnemySpawn>());
        AssertTrue(plain.reinforcementWaves != null, "増援のリストはnullでない");
        AssertEqual(0, plain.reinforcementWaves.Count, "増援のリストは空");

        var nullEnemies = new EncounterPlan(2, null);
        AssertEqual(0, nullEnemies.enemies.Count, "敵がnullなら空");
        AssertEqual(0, nullEnemies.reinforcementWaves.Count, "増援もnullなら空");

        var waves = new List<ReinforcementWave> { Wave(4, 2, 9, 4) };
        var withWaves = new EncounterPlan(1, new List<EnemySpawn>(), waves);
        AssertEqual(1, withWaves.reinforcementWaves.Count, "増援のウェーブが保持される");
        AssertEqual(4, withWaves.reinforcementWaves[0].spawnTurn, "出現ターン");
        AssertEqual(2, withWaves.reinforcementWaves[0].entries.Count, "体数");
        AssertEqual(EnemyArchetype.Scout, withWaves.reinforcementWaves[0].entries[0].archetype, "種類");
        AssertEqual(9, withWaves.reinforcementWaves[0].entries[0].hp, "HP");
        AssertEqual(4, withWaves.reinforcementWaves[0].entries[0].attack, "攻撃力");
        AssertEqual(0, withWaves.enemies.Count, "増援はenemies（初期の敵）に含まれない");

        var nullEntries = new ReinforcementWave(5, null);
        AssertEqual(0, nullEntries.entries.Count, "entriesがnullなら空");
    }

    private static void K_GenCounts()
    {
        var s = new EncounterGeneratorSettings();

        AssertWaves(Gen(1, s, false, 1), "1階", (4, 1), (7, 1));
        AssertWaves(Gen(4, s, false, 1), "4階", (4, 1), (7, 1), (10, 1));
        AssertWaves(Gen(5, s, false, 1), "5階（ボス階：ceil(3×0.5)=2体）", (4, 1), (7, 1));
        AssertWaves(Gen(7, s, false, 1), "7階（1回1体・総数4）", (4, 1), (7, 1), (10, 1), (13, 1));
        AssertWaves(Gen(8, s, false, 1), "8階（1回2体・総数4）", (4, 2), (7, 2));
        AssertWaves(Gen(10, s, false, 1), "10階（ボス階：総数5→ceil(2.5)=3体→[2,1]）", (4, 2), (7, 1));
        AssertWaves(Gen(15, s, false, 1), "15階（ラスボス階：総数6→3体→[2,1]）", (4, 2), (7, 1));
        AssertWaves(Gen(19, s, false, 1), "19階（総数8体、各2体）", (4, 2), (7, 2), (10, 2), (13, 2));

        AssertEqual(2, TotalReinforcements(Gen(1, s, false, 1)), "1階の総数");
        AssertEqual(3, TotalReinforcements(Gen(4, s, false, 1)), "4階の総数");
        AssertEqual(2, TotalReinforcements(Gen(5, s, false, 1)), "5階の総数");
        AssertEqual(3, TotalReinforcements(Gen(10, s, false, 1)), "10階の総数");
        AssertEqual(8, TotalReinforcements(Gen(19, s, false, 1)), "19階の総数");

        // 通常階の総数は、上限以内で、階が進んでも減らない
        int previous = 0;
        for (int floor = 1; floor <= 30; floor++)
        {
            var plan = Gen(floor, s, false, 1);
            if (CountOf(plan, EnemyArchetype.Boss) == 1) continue;
            int total = TotalReinforcements(plan);
            AssertTrue(total <= s.reinforcementMaxCount, $"{floor}F：総数は上限以内");
            AssertTrue(total >= previous, $"{floor}F：通常階の総数が減らない");
            previous = total;
        }
    }

    private static void K_GenSettings()
    {
        // 上限
        var capped = new EncounterGeneratorSettings { reinforcementMaxCount = 3 };
        AssertWaves(Gen(19, capped, false, 1), "上限3・19階", (4, 2), (7, 1));
        AssertEqual(3, TotalReinforcements(Gen(29, capped, false, 1)), "上限3：29階でも3体");

        // 増えない（0以下）
        var flat = new EncounterGeneratorSettings { reinforcementIncreaseEveryFloors = 0 };
        AssertWaves(Gen(1, flat, false, 1), "増加なし・1階", (4, 1), (7, 1));
        AssertWaves(Gen(19, flat, false, 1), "増加なし・19階（総数2、1回2体）", (4, 2));
        var negative = new EncounterGeneratorSettings { reinforcementIncreaseEveryFloors = -5 };
        AssertEqual(2, TotalReinforcements(Gen(19, negative, false, 1)), "増加の間隔が負でも増えない");

        // 総数0：増援なし（ボス階も）
        var none = new EncounterGeneratorSettings { reinforcementMaxCount = 0 };
        AssertEqual(0, Gen(1, none, false, 1).reinforcementWaves.Count, "総数0：通常階");
        AssertEqual(0, Gen(5, none, false, 1).reinforcementWaves.Count, "総数0：ボス階も0");
        var noneBase = new EncounterGeneratorSettings { reinforcementBaseCount = 0, reinforcementIncreaseEveryFloors = 0 };
        AssertEqual(0, Gen(5, noneBase, false, 1).reinforcementWaves.Count, "通常階の総数が0ならボス階も0（最低1にならない）");

        // ボス階の割合
        var full = new EncounterGeneratorSettings { bossFloorReinforcementRatio = 1f };
        AssertEqual(3, TotalReinforcements(Gen(5, full, false, 1)), "割合1.0：通常階と同じ3体");
        var small = new EncounterGeneratorSettings { bossFloorReinforcementRatio = 0.1f };
        AssertEqual(1, TotalReinforcements(Gen(5, small, false, 1)), "割合0.1：切り上げで1体");
        var zero = new EncounterGeneratorSettings { bossFloorReinforcementRatio = 0f };
        AssertEqual(1, TotalReinforcements(Gen(5, zero, false, 1)), "割合0：最低1体");

        // タイミング
        var timing = new EncounterGeneratorSettings { reinforcementFirstTurn = 2, reinforcementIntervalTurns = 5 };
        AssertWaves(Gen(4, timing, false, 1), "最初2・間隔5", (2, 1), (7, 1), (12, 1));

        // 1回2体になる階
        var twoFrom1 = new EncounterGeneratorSettings { reinforcementTwoPerWaveFromFloor = 1 };
        AssertWaves(Gen(1, twoFrom1, false, 1), "1階から1回2体", (4, 2));
        var oneAlways = new EncounterGeneratorSettings { reinforcementTwoPerWaveFromFloor = 100 };
        var plan = Gen(19, oneAlways, false, 1);
        AssertEqual(8, plan.reinforcementWaves.Count, "常に1回1体：8ウェーブ");
        AssertEqual(4 + 7 * 3, plan.reinforcementWaves[7].spawnTurn, "最後のウェーブのターン");
    }

    private static void K_GenStats()
    {
        var s = new EncounterGeneratorSettings();

        foreach (bool retreater in new[] { false, true })
        {
            for (int floor = 1; floor <= 30; floor++)
            {
                var plan = Gen(floor, s, retreater, 900 + floor);
                var scout = FirstOf(plan, EnemyArchetype.Scout);
                for (int k = 0; k < plan.reinforcementWaves.Count; k++)
                {
                    foreach (var entry in plan.reinforcementWaves[k].entries)
                    {
                        AssertEqual(EnemyArchetype.Scout, entry.archetype, $"{floor}F：増援はスカウト");

                        // 1回目（k=0）のウェーブは、その階のスカウトと同じ。2回目以降はK_GenWaveScalingで検証する
                        if (k == 0)
                        {
                            AssertEqual(scout.hp, entry.hp, $"{floor}F：1回目の増援のHPはその階のスカウトと同じ");
                            AssertEqual(scout.attack, entry.attack, $"{floor}F：1回目の増援の攻撃力はその階のスカウトと同じ");
                        }
                    }
                }
            }
        }

        // 具体例：7階のスカウトはHP12・攻撃力5（1回目）
        var floor7 = Gen(7, s, false, 1);
        AssertEqual(12, floor7.reinforcementWaves[0].entries[0].hp, "7階の増援のHP=6+6");
        AssertEqual(5, floor7.reinforcementWaves[0].entries[0].attack, "7階の増援の攻撃力=3+2");
    }

    private static void K_GenDeterminism()
    {
        var withReinforcements = new EncounterGeneratorSettings();
        var without = new EncounterGeneratorSettings { reinforcementMaxCount = 0 };

        foreach (int seed in new[] { 1, 77, 12345 })
        {
            for (int floor = 1; floor <= 30; floor++)
            {
                var a = Gen(floor, withReinforcements, true, seed);
                var b = Gen(floor, without, true, seed);
                var again = Gen(floor, withReinforcements, true, seed);

                // 増援の有無で、初期の敵の構成・配置が変わらない（増援でrngを消費しない）
                AssertSameEnemies(a, b, $"{floor}F(seed{seed}) 増援あり/なし");
                AssertEqual(0, b.reinforcementWaves.Count, $"{floor}F：総数0なら増援なし");

                // 同じ入力なら同じ結果
                AssertSameEnemies(a, again, $"{floor}F(seed{seed}) 2回生成");
                AssertEqual(a.reinforcementWaves.Count, again.reinforcementWaves.Count, $"{floor}F：ウェーブ数");
                for (int i = 0; i < a.reinforcementWaves.Count; i++)
                {
                    AssertEqual(a.reinforcementWaves[i].spawnTurn, again.reinforcementWaves[i].spawnTurn, $"{floor}F[{i}]：出現ターン");
                    AssertEqual(a.reinforcementWaves[i].entries.Count, again.reinforcementWaves[i].entries.Count, $"{floor}F[{i}]：体数");
                }
            }
        }
    }

    private static void AssertWaveValues(EncounterPlan plan, string label, int perWave, int[] hp, int[] attack, int[] bonus)
    {
        AssertEqual(hp.Length, plan.reinforcementWaves.Count, $"{label}：ウェーブ数");
        for (int k = 0; k < hp.Length; k++)
        {
            var entries = plan.reinforcementWaves[k].entries;
            if (perWave > 0) AssertEqual(perWave, entries.Count, $"{label}：{k + 1}回目の体数");
            foreach (var entry in entries)
            {
                AssertEqual(hp[k], entry.hp, $"{label}：{k + 1}回目のHP");
                AssertEqual(attack[k], entry.attack, $"{label}：{k + 1}回目の攻撃力");
                AssertEqual(bonus[k], entry.dropTierBonus, $"{label}：{k + 1}回目のdropTierBonus");
            }
        }
    }

    private static void K_GenWaveScaling()
    {
        var s = new EncounterGeneratorSettings();

        // 7階：スカウトHP12・攻撃力5。4ウェーブ、1回1体
        var floor7 = Gen(7, s, false, 1);
        AssertEqual(12, FirstOf(floor7, EnemyArchetype.Scout).hp, "前提：7階のスカウトHP");
        AssertEqual(5, FirstOf(floor7, EnemyArchetype.Scout).attack, "前提：7階のスカウト攻撃力");
        AssertWaveValues(floor7, "7階", 1, new[] { 12, 14, 17, 19 }, new[] { 5, 5, 6, 6 }, new[] { 0, 0, 1, 1 });

        // 19階：スカウトHP24・攻撃力9。4ウェーブ、1回2体（同じウェーブの2体は同じ値）
        var floor19 = Gen(19, s, false, 1);
        AssertEqual(24, FirstOf(floor19, EnemyArchetype.Scout).hp, "前提：19階のスカウトHP");
        AssertEqual(9, FirstOf(floor19, EnemyArchetype.Scout).attack, "前提：19階のスカウト攻撃力");
        AssertWaveValues(floor19, "19階", 2, new[] { 24, 29, 34, 38 }, new[] { 9, 9, 10, 10 }, new[] { 0, 0, 1, 1 });

        // HPの増加率0：全ウェーブのHPがスカウトと同じ
        var noHp = new EncounterGeneratorSettings { reinforcementHpGrowthPerWave = 0f };
        AssertWaveValues(Gen(7, noHp, false, 1), "HP増加0", 1, new[] { 12, 12, 12, 12 }, new[] { 5, 5, 6, 6 }, new[] { 0, 0, 1, 1 });

        // 攻撃力の増加間隔0：全ウェーブの攻撃力がスカウトと同じ
        var noAtk = new EncounterGeneratorSettings { reinforcementAttackIncreaseEveryWaves = 0 };
        AssertWaveValues(Gen(7, noAtk, false, 1), "攻撃力増加なし", 1, new[] { 12, 14, 17, 19 }, new[] { 5, 5, 5, 5 }, new[] { 0, 0, 1, 1 });

        // ドロップ品質の加算：FromWave=0は全て0、FromWave=1・Bonus=2は全て2、FromWave=2は2回目以降だけ1
        var noDrop = new EncounterGeneratorSettings { reinforcementDropTierBonusFromWave = 0 };
        AssertWaveValues(Gen(7, noDrop, false, 1), "ドロップ加算なし", 1, new[] { 12, 14, 17, 19 }, new[] { 5, 5, 6, 6 }, new[] { 0, 0, 0, 0 });
        var allTwo = new EncounterGeneratorSettings { reinforcementDropTierBonusFromWave = 1, reinforcementDropTierBonus = 2 };
        AssertWaveValues(Gen(7, allTwo, false, 1), "FromWave=1・Bonus=2", 1, new[] { 12, 14, 17, 19 }, new[] { 5, 5, 6, 6 }, new[] { 2, 2, 2, 2 });
        var fromTwo = new EncounterGeneratorSettings { reinforcementDropTierBonusFromWave = 2 };
        AssertWaveValues(Gen(7, fromTwo, false, 1), "FromWave=2", 1, new[] { 12, 14, 17, 19 }, new[] { 5, 5, 6, 6 }, new[] { 0, 1, 1, 1 });

        // 段階の設定を変えても、初期の敵の構成・配置と、増援の総数・出現ターンは変わらない
        var variants = new[]
        {
            noHp, noAtk, noDrop, allTwo, fromTwo,
            new EncounterGeneratorSettings
            {
                reinforcementHpGrowthPerWave = 0.5f,
                reinforcementAttackIncreaseEveryWaves = 1,
                reinforcementAttackIncreaseAmount = 3,
                reinforcementDropTierBonusFromWave = 1,
                reinforcementDropTierBonus = 3
            }
        };
        foreach (int seed in new[] { 1, 77, 12345 })
        {
            for (int floor = 1; floor <= 30; floor++)
            {
                var baseline = Gen(floor, s, true, seed);
                foreach (var variant in variants)
                {
                    var other = Gen(floor, variant, true, seed);
                    AssertSameEnemies(baseline, other, $"{floor}F(seed{seed}) 段階の設定違い");
                    AssertEqual(baseline.reinforcementWaves.Count, other.reinforcementWaves.Count, $"{floor}F：ウェーブ数");
                    for (int i = 0; i < baseline.reinforcementWaves.Count; i++)
                    {
                        AssertEqual(baseline.reinforcementWaves[i].spawnTurn, other.reinforcementWaves[i].spawnTurn, $"{floor}F[{i}]：出現ターン");
                        AssertEqual(baseline.reinforcementWaves[i].entries.Count, other.reinforcementWaves[i].entries.Count, $"{floor}F[{i}]：体数");
                    }
                }
            }
        }
    }

    private static void K_SchedDropBonus()
    {
        var board = NewBoardWithKing(20);
        var scheduler = new ReinforcementScheduler(new[] { Wave(1, 1, 6, 3, 0), Wave(2, 1, 6, 3, 1) }, 8, 8, 5);

        board.AdvanceTurn(); // 1
        var first = scheduler.SpawnDue(board);
        AssertEqual(1, first.Count, "1回目の体が出現する");
        board.AdvanceTurn(); // 2
        var second = scheduler.SpawnDue(board);
        AssertEqual(1, second.Count, "2回目の体が出現する");

        AssertEqual(0, scheduler.GetDropTierBonus(first[0].instanceId), "bonus 0 の体は0");
        AssertEqual(1, scheduler.GetDropTierBonus(second[0].instanceId), "bonus 1 の体は1");
        AssertEqual(0, scheduler.GetDropTierBonus(-999), "未知のIDは0");

        // CancelAllでは記録を消さない
        scheduler.CancelAll();
        AssertEqual(1, scheduler.GetDropTierBonus(second[0].instanceId), "CancelAllの後も記録は残る");
        AssertEqual(0, scheduler.GetDropTierBonus(first[0].instanceId), "CancelAllの後もbonus 0 は0");
    }

    private static void K_ControllerDropTier()
    {
        // 最上段(y=7)を、(3,7)だけ空けて味方で埋める。spawnRows=1なので、増援は必ず(3,7)に出る
        var board = NewBoardWithKing(20);
        board.PlacePiece(Player(PieceType.Rook, 3, 3, 10, 3));
        for (int x = 0; x < 8; x++)
        {
            if (x == 3) continue;
            board.PlacePiece(Player(PieceType.Knight, x, 7, 10, 3));
        }
        // 初期の敵：ルークに隣接して動かない位置（下方向に攻撃できる）
        board.PlacePiece(Enemy(EnemyArchetype.Scout, 3, 2, 3, 2));

        var scheduler = new ReinforcementScheduler(new[] { Wave(1, 1, 3, 2, 1) }, 8, 8, 5, 1);

        var extraTiers = new List<int>();
        var rules = new Dictionary<PieceType, IMovementAttackRule> { { PieceType.Rook, new RookLineRule() } };
        var patterns = new Dictionary<PieceType, PieceMovementPatternSO> { { PieceType.Rook, NewRookPattern(0f) } };
        var controller = new BattleTurnController(
            board, NewProcessor(3), rules, patterns, new PawnGrowthRules(),
            inventory: null,
            dropGenerator: (archetype, extraTier) =>
            {
                extraTiers.Add(extraTier);
                return SimpleItem("ドロップ");
            });
        controller.Reinforcements = scheduler;

        // 1回目のターン終了で、増援が(3,7)に出現する
        controller.EndPlayerTurn();
        AssertEqual(1, controller.LastSpawnedReinforcements.Count, "増援が出現する");
        AssertEqual(V(3, 7), controller.LastSpawnedReinforcements[0].position, "増援は(3,7)に出現する");
        AssertEqual(0, extraTiers.Count, "まだドロップ生成は呼ばれていない");

        // 増援を倒す：extraTier=1
        AssertEqual(ActionResult.Success, controller.ExecuteAttack(V(3, 3), V(3, 7), out var outcome1), "増援への攻撃が成功する");
        AssertTrue(outcome1.targetDefeated, "増援を倒す");
        AssertEqual(1, extraTiers.Count, "ドロップ生成が1回呼ばれる");
        AssertEqual(1, extraTiers[0], "増援のドロップ品質の加算（1）が渡る");
        AssertEqual(BattlePhase.PlayerTurn, controller.CurrentPhase, "初期の敵が残っているので勝利ではない");

        // 初期の敵を倒す：extraTier=0
        controller.EndPlayerTurn();
        AssertEqual(ActionResult.Success, controller.ExecuteAttack(V(3, 3), V(3, 2), out var outcome2), "初期の敵への攻撃が成功する");
        AssertTrue(outcome2.targetDefeated, "初期の敵を倒す");
        AssertEqual(2, extraTiers.Count, "ドロップ生成が2回呼ばれる");
        AssertEqual(0, extraTiers[1], "初期の敵のドロップ品質の加算は0");
        AssertEqual(BattlePhase.Victory, controller.CurrentPhase, "全滅で勝利");

        // 増援なし（Reinforcements=null）でも、加算0で呼ばれる
        var board2 = NewBoardWithKing(20);
        board2.PlacePiece(Player(PieceType.Rook, 3, 3, 10, 3));
        board2.PlacePiece(Enemy(EnemyArchetype.Scout, 3, 5, 3, 2));
        var extra2 = new List<int>();
        var plain = new BattleTurnController(
            board2, NewProcessor(3), rules, patterns, new PawnGrowthRules(),
            inventory: null,
            dropGenerator: (archetype, extraTier) => { extra2.Add(extraTier); return SimpleItem("ドロップ"); });
        plain.ExecuteAttack(V(3, 3), V(3, 5), out _);
        AssertEqual(1, extra2.Count, "増援なし：ドロップ生成が1回呼ばれる");
        AssertEqual(0, extra2[0], "増援なし：加算は0");
    }

    private static void K_SchedPeekTiming()
    {
        var board = NewBoardWithKing(20);
        var scheduler = new ReinforcementScheduler(new[] { Wave(3, 2) }, 8, 8, 11);

        AssertTrue(scheduler.HasPending, "未出現の増援がある");
        AssertEqual(3, scheduler.NextSpawnTurn, "次の出現ターン");
        AssertEqual(2, scheduler.RemainingUnits, "未出現の体数");

        AssertTrue(!scheduler.PeekWarning(board).HasValue, "Turn0：まだ予告しない");
        board.AdvanceTurn(); // 1
        AssertTrue(!scheduler.PeekWarning(board).HasValue, "Turn1：まだ予告しない");
        board.AdvanceTurn(); // 2

        var warning = scheduler.PeekWarning(board);
        AssertTrue(warning.HasValue, "Turn2：出現の1ターン前に予告する");
        AssertEqual(3, warning.Value.spawnTurn, "予告の出現ターン");
        AssertEqual(2, warning.Value.cells.Count, "予告のマスは2つ");

        AssertEqual(0, scheduler.SpawnDue(board).Count, "Turn2：まだ出現しない");
        AssertEqual(2, scheduler.RemainingUnits, "出現していないので体数は変わらない");

        board.AdvanceTurn(); // 3
        AssertTrue(!scheduler.PeekWarning(board).HasValue, "Turn3：次のターンの予定がなければ予告なし");
    }

    private static void K_SchedPeekCells()
    {
        // 最上段・2段目（y=7,6）の16マスのうち、10マスを埋めて、空き6マスだけから選ばれることを確認する
        var board = NewBoardWithKing(20);
        for (int x = 0; x < 8; x++) board.PlacePiece(Enemy(EnemyArchetype.Scout, x, 7, 5, 2));
        for (int x = 0; x < 2; x++) board.PlacePiece(Enemy(EnemyArchetype.Scout, x, 6, 5, 2));

        var scheduler = new ReinforcementScheduler(new[] { Wave(1, 6) }, 8, 8, 5);
        var warning = scheduler.PeekWarning(board);
        AssertTrue(warning.HasValue, "予告がある");
        AssertSetEqual(new[] { V(2, 6), V(3, 6), V(4, 6), V(5, 6), V(6, 6), V(7, 6) }, warning.Value.cells, "空きマスだけが選ばれる");

        // 再呼び出しで同じマス（順序も同じ）
        var again = scheduler.PeekWarning(board);
        AssertEqual(warning.Value.cells.Count, again.Value.cells.Count, "再呼び出しのマスの数");
        for (int i = 0; i < warning.Value.cells.Count; i++)
            AssertEqual(warning.Value.cells[i], again.Value.cells[i], $"再呼び出しで同じマス[{i}]");

        // 盤面が空なら、最上段・2段目の中から重複なく選ばれる
        var empty = NewBoardWithKing(20);
        var scheduler2 = new ReinforcementScheduler(new[] { Wave(1, 5) }, 8, 8, 9);
        var w2 = scheduler2.PeekWarning(empty);
        var seen = new HashSet<Vector2Int>();
        foreach (var cell in w2.Value.cells)
        {
            AssertTrue(cell.y == 6 || cell.y == 7, $"最上段・2段目の中（{cell}）");
            AssertTrue(cell.x >= 0 && cell.x < 8, "盤面内");
            AssertTrue(!empty.IsOccupied(cell), "空きマス");
            AssertTrue(seen.Add(cell), "重複しない");
        }
        AssertEqual(5, w2.Value.cells.Count, "必要数だけ選ばれる");

        // 空きマスが必要数より少ないときは、ある分だけ
        var crowded = NewBoardWithKing(20);
        for (int x = 0; x < 8; x++)
        {
            crowded.PlacePiece(Enemy(EnemyArchetype.Scout, x, 7, 5, 2));
            if (x != 3) crowded.PlacePiece(Enemy(EnemyArchetype.Scout, x, 6, 5, 2));
        }
        var scheduler3 = new ReinforcementScheduler(new[] { Wave(1, 3) }, 8, 8, 9);
        var w3 = scheduler3.PeekWarning(crowded);
        AssertTrue(w3.HasValue, "空きが1つでも予告する");
        AssertSetEqual(new[] { V(3, 6) }, w3.Value.cells, "空きは(3,6)だけ");
    }

    private static void K_SchedSpawn()
    {
        var board = NewBoardWithKing(20);
        var scheduler = new ReinforcementScheduler(new[] { Wave(1, 2, 9, 4) }, 8, 8, 5);

        var warning = scheduler.PeekWarning(board);
        AssertTrue(warning.HasValue, "予告がある");
        AssertEqual(0, scheduler.SpawnDue(board).Count, "Turn0：出現しない");

        board.AdvanceTurn(); // 1
        var spawned = scheduler.SpawnDue(board);
        AssertEqual(2, spawned.Count, "2体が出現する");

        // 予告のマスと実際の出現マスが一致する
        AssertSetEqual(warning.Value.cells, new[] { spawned[0].position, spawned[1].position }, "予告と実際の出現が同じマス");

        var ids = new HashSet<int>();
        foreach (var piece in spawned)
        {
            AssertTrue(!piece.isPlayerSide, "敵側");
            AssertEqual(EnemyArchetype.Scout, piece.enemyArchetype, "スカウト");
            AssertEqual(9, piece.currentHp, "HP");
            AssertEqual(9, piece.maxHp, "最大HP");
            AssertEqual(4, piece.attack, "攻撃力");
            AssertTrue(ids.Add(piece.instanceId), "instanceIdは一意");
            AssertTrue(board.TryGetEnemyPiece(piece.position, out var onBoard), "盤面に出現している");
            AssertEqual(piece.instanceId, onBoard.instanceId, "盤面の駒のid");
        }

        AssertTrue(!scheduler.HasPending, "全て出現したので未出現なし");
        AssertEqual(0, scheduler.RemainingUnits, "残り0体");
        AssertEqual(-1, scheduler.NextSpawnTurn, "次の出現ターンは-1");
        AssertTrue(!scheduler.PeekWarning(board).HasValue, "予告なし");
        AssertEqual(0, scheduler.SpawnDue(board).Count, "2回目は何も出ない");

        // 複数ウェーブ
        var board2 = NewBoardWithKing(20);
        var scheduler2 = new ReinforcementScheduler(new[] { Wave(2, 1), Wave(4, 2) }, 8, 8, 7);
        board2.AdvanceTurn(); // 1
        AssertEqual(0, scheduler2.SpawnDue(board2).Count, "Turn1：出現なし");
        board2.AdvanceTurn(); // 2
        AssertEqual(1, scheduler2.SpawnDue(board2).Count, "Turn2：1体");
        AssertEqual(2, scheduler2.RemainingUnits, "残り2体");
        AssertEqual(4, scheduler2.NextSpawnTurn, "次はTurn4");
        board2.AdvanceTurn(); // 3
        AssertEqual(0, scheduler2.SpawnDue(board2).Count, "Turn3：出現なし");
        board2.AdvanceTurn(); // 4
        AssertEqual(2, scheduler2.SpawnDue(board2).Count, "Turn4：2体");
        AssertTrue(!scheduler2.HasPending, "全て出現");
    }

    private static void K_SchedOccupied()
    {
        var board = NewBoardWithKing(20);
        var scheduler = new ReinforcementScheduler(new[] { Wave(1, 1) }, 8, 8, 3);

        var warning = scheduler.PeekWarning(board);
        var reserved = warning.Value.cells[0];

        // 予告のマスを、味方が占有する
        board.PlacePiece(Player(PieceType.Knight, reserved.x, reserved.y, 10, 3));
        board.AdvanceTurn();

        var spawned = scheduler.SpawnDue(board);
        AssertEqual(1, spawned.Count, "別のマスへ出現する");
        AssertTrue(spawned[0].position != reserved, "予告のマスとは別のマス");
        AssertTrue(spawned[0].position.y == 6 || spawned[0].position.y == 7, "最上段・2段目の中");
        AssertTrue(board.TryGetEnemyPiece(spawned[0].position, out _), "盤面に出現している");
        AssertTrue(board.TryGetPlayerPiece(reserved, out _), "占有していた味方はそのまま");
    }

    private static void K_SchedPeekFollowsOccupied()
    {
        var board = NewBoardWithKing(20);
        var scheduler = new ReinforcementScheduler(new[] { Wave(1, 2) }, 8, 8, 5);

        var first = scheduler.PeekWarning(board);
        AssertTrue(first.HasValue, "予告がある");
        AssertEqual(2, first.Value.cells.Count, "予告のマスは2つ");
        var c0 = first.Value.cells[0];
        var c1 = first.Value.cells[1];

        // 予告のマスc0に、味方を置く
        board.PlacePiece(Player(PieceType.Knight, c0.x, c0.y, 10, 3));

        var second = scheduler.PeekWarning(board);
        AssertTrue(second.HasValue, "再度の予告がある");
        AssertEqual(2, second.Value.cells.Count, "予告のマスは2つのまま");
        var secondCells = new List<Vector2Int>(second.Value.cells);
        AssertTrue(!secondCells.Contains(c0), "占有されたマスは予告から外れる");
        AssertTrue(secondCells.Contains(c1), "占有されていないマスは予告に残る");
        var seen = new HashSet<Vector2Int>();
        foreach (var cell in secondCells)
        {
            AssertTrue(cell.y == 6 || cell.y == 7, $"最上段・2段目の中（{cell}）");
            AssertTrue(cell.x >= 0 && cell.x < 8, "盤面内");
            AssertTrue(!board.IsOccupied(cell), $"空きマス（{cell}）");
            AssertTrue(seen.Add(cell), "重複しない");
        }

        // 盤面が変わらなければ、同じマスが同じ順序で返る
        var third = scheduler.PeekWarning(board);
        AssertEqual(secondCells.Count, third.Value.cells.Count, "3回目のマスの数");
        for (int i = 0; i < secondCells.Count; i++)
            AssertEqual(secondCells[i], third.Value.cells[i], $"直前と同じ順序で同じマス[{i}]");

        // 実際の出現マスは、直前の予告と一致する
        board.AdvanceTurn();
        var spawned = scheduler.SpawnDue(board);
        AssertEqual(2, spawned.Count, "2体が出現する");
        AssertSetEqual(secondCells, new[] { spawned[0].position, spawned[1].position }, "出現マスが直前の予告と一致");

        // 別のケース：最後の予告の後に、敵の移動などで埋まった場合は、出現時に別のマスへ出る
        var board2 = NewBoardWithKing(20);
        var scheduler2 = new ReinforcementScheduler(new[] { Wave(1, 2) }, 8, 8, 5);
        var warning2 = scheduler2.PeekWarning(board2);
        var blocked = warning2.Value.cells[0];
        board2.PlacePiece(Enemy(EnemyArchetype.Retreater, blocked.x, blocked.y, 4, 1));

        board2.AdvanceTurn();
        var spawned2 = scheduler2.SpawnDue(board2);
        AssertEqual(2, spawned2.Count, "2体が出現する");
        AssertTrue(spawned2[0].position != blocked && spawned2[1].position != blocked, "占有されたマスには出現しない");
        AssertTrue(spawned2[0].position != spawned2[1].position, "2体の位置は異なる");
        AssertTrue(board2.TryGetEnemyPiece(blocked, out var occupant) && occupant.enemyArchetype == EnemyArchetype.Retreater,
            "占有していた敵はそのまま");
    }

    private static void K_SchedDelay()
    {
        // 最上段・2段目を全て埋める
        var board = NewBoardWithKing(20);
        for (int x = 0; x < 8; x++)
        {
            board.PlacePiece(Enemy(EnemyArchetype.Scout, x, 7, 5, 2));
            board.PlacePiece(Enemy(EnemyArchetype.Scout, x, 6, 5, 2));
        }

        var scheduler = new ReinforcementScheduler(new[] { Wave(1, 2) }, 8, 8, 4);

        AssertTrue(!scheduler.PeekWarning(board).HasValue, "空きが無いので予告するマスが無い");
        board.AdvanceTurn(); // 1
        AssertEqual(0, scheduler.SpawnDue(board).Count, "空きが無ければ出現しない");
        AssertTrue(scheduler.HasPending, "捨てられずに残る");
        AssertEqual(2, scheduler.RemainingUnits, "体数は減らない");
        AssertEqual(2, scheduler.NextSpawnTurn, "次のターンへ持ち越される");

        // 1マス空ける：次のターンに1体だけ出る
        board.RemovePiece(false, V(2, 7));
        board.AdvanceTurn(); // 2
        var second = scheduler.SpawnDue(board);
        AssertEqual(1, second.Count, "空いたマスに1体だけ出現する");
        AssertEqual(V(2, 7), second[0].position, "空いたマスに出る");
        AssertEqual(1, scheduler.RemainingUnits, "残り1体");
        AssertEqual(3, scheduler.NextSpawnTurn, "残りはさらに次のターンへ");

        // もう1マス空ける
        board.RemovePiece(false, V(5, 6));
        board.AdvanceTurn(); // 3
        var third = scheduler.SpawnDue(board);
        AssertEqual(1, third.Count, "最後の1体が出現する");
        AssertEqual(V(5, 6), third[0].position, "空いたマスに出る");
        AssertTrue(!scheduler.HasPending, "全て出現した");

        // 遅延した体は、予告の対象になる（次のターンの予告に含まれる）
        var board2 = NewBoardWithKing(20);
        for (int x = 0; x < 8; x++)
        {
            board2.PlacePiece(Enemy(EnemyArchetype.Scout, x, 7, 5, 2));
            board2.PlacePiece(Enemy(EnemyArchetype.Scout, x, 6, 5, 2));
        }
        var scheduler2 = new ReinforcementScheduler(new[] { Wave(1, 1) }, 8, 8, 4);
        board2.AdvanceTurn(); // 1
        scheduler2.SpawnDue(board2);                 // 空きが無く遅延（出現は2へ）
        board2.RemovePiece(false, V(0, 6));          // 空きができた
        var warning = scheduler2.PeekWarning(board2); // turn1+1=2
        AssertTrue(warning.HasValue, "遅延した体が予告に含まれる");
        AssertEqual(2, warning.Value.spawnTurn, "遅延後の出現ターン");
        AssertSetEqual(new[] { V(0, 6) }, warning.Value.cells, "空いたマスが予告される");
    }

    private static void K_SchedCancel()
    {
        var board = NewBoardWithKing(20);
        var scheduler = new ReinforcementScheduler(new[] { Wave(2, 1), Wave(5, 2) }, 8, 8, 6);
        AssertTrue(scheduler.HasPending, "取り消す前は未出現がある");
        AssertEqual(3, scheduler.RemainingUnits, "3体");

        board.AdvanceTurn(); // 1
        AssertTrue(scheduler.PeekWarning(board).HasValue, "取り消す前は予告がある");

        scheduler.CancelAll();
        AssertTrue(!scheduler.HasPending, "取り消すとHasPendingはfalse");
        AssertEqual(0, scheduler.RemainingUnits, "残り0体");
        AssertEqual(-1, scheduler.NextSpawnTurn, "次の出現ターンは-1");
        AssertTrue(!scheduler.PeekWarning(board).HasValue, "予告なし");

        int enemiesBefore = new List<Vector2Int>(board.GetAllEnemyPiecePositionsOrdered()).Count;
        for (int i = 0; i < 6; i++)
        {
            board.AdvanceTurn();
            AssertEqual(0, scheduler.SpawnDue(board).Count, $"取り消した後はTurn{board.CurrentTurn}でも何も出ない");
        }
        AssertEqual(enemiesBefore, new List<Vector2Int>(board.GetAllEnemyPiecePositionsOrdered()).Count, "盤面に敵が増えない");
    }

    private static List<Vector2Int> RunSchedulerForPositions(int seed, int rows = 2)
    {
        var board = NewBoardWithKing(20);
        board.PlacePiece(Enemy(EnemyArchetype.Scout, 3, 7, 5, 2));
        var scheduler = new ReinforcementScheduler(new[] { Wave(1, 3), Wave(2, 2) }, 8, 8, seed, rows);

        var positions = new List<Vector2Int>();
        var peek = scheduler.PeekWarning(board);
        foreach (var cell in peek.Value.cells) positions.Add(cell);

        for (int turn = 1; turn <= 2; turn++)
        {
            board.AdvanceTurn();
            foreach (var piece in scheduler.SpawnDue(board)) positions.Add(piece.position);
            var next = scheduler.PeekWarning(board);
            if (next.HasValue) foreach (var cell in next.Value.cells) positions.Add(cell);
        }
        return positions;
    }

    private static void K_SchedDeterministic()
    {
        var a = RunSchedulerForPositions(42);
        var b = RunSchedulerForPositions(42);
        AssertEqual(a.Count, b.Count, "同じseed：結果の数");
        for (int i = 0; i < a.Count; i++) AssertEqual(a[i], b[i], $"同じseedで同じ結果[{i}]");

        // 別のseedでは、結果が変わりうる（20個のseedの全てが同じになる確率は無視できる）
        bool differs = false;
        for (int seed = 1; seed <= 20 && !differs; seed++)
        {
            var other = RunSchedulerForPositions(seed);
            for (int i = 0; i < Math.Min(a.Count, other.Count); i++)
                if (a[i] != other[i]) { differs = true; break; }
        }
        AssertTrue(differs, "seedが違えば出現マスも変わりうる");

        // spawnRows=1：最上段だけ
        var board = NewBoardWithKing(20);
        var oneRow = new ReinforcementScheduler(new[] { Wave(1, 3) }, 8, 8, 1, 1);
        foreach (var cell in oneRow.PeekWarning(board).Value.cells)
            AssertEqual(7, cell.y, "spawnRows=1：最上段だけ");

        // ウェーブがnull・空のとき
        var none = new ReinforcementScheduler(null, 8, 8, 1);
        AssertTrue(!none.HasPending, "nullなら増援なし");
        AssertEqual(-1, none.NextSpawnTurn, "nullなら次の出現ターンは-1");
        AssertTrue(!none.PeekWarning(board).HasValue, "nullなら予告なし");
        AssertEqual(0, none.SpawnDue(board).Count, "nullなら出現なし");
        var empty = new ReinforcementScheduler(new List<ReinforcementWave>(), 8, 8, 1);
        AssertTrue(!empty.HasPending, "空なら増援なし");
    }

    private static BattleTurnController NewController(BoardState board, int kingDamage, ReinforcementScheduler scheduler)
    {
        var rules = new Dictionary<PieceType, IMovementAttackRule>
        {
            { PieceType.Rook, new RookLineRule() }
        };
        var patterns = new Dictionary<PieceType, PieceMovementPatternSO>
        {
            { PieceType.Rook, NewRookPattern(0f) }
        };
        var controller = new BattleTurnController(board, NewProcessor(kingDamage), rules, patterns, new PawnGrowthRules());
        controller.Reinforcements = scheduler;
        return controller;
    }

    private static void K_ControllerSpawn()
    {
        var board = NewBoardWithKing(20);
        board.PlacePiece(Player(PieceType.Rook, 0, 0, 10, 3));
        board.PlacePiece(Enemy(EnemyArchetype.Scout, 7, 7, 10, 2));
        var scheduler = new ReinforcementScheduler(new[] { Wave(2, 1, 9, 4) }, 8, 8, 3);
        var controller = NewController(board, 3, scheduler);

        AssertEqual(0, controller.LastSpawnedReinforcements.Count, "開始時は空");

        controller.EndPlayerTurn();
        AssertEqual(BattlePhase.PlayerTurn, controller.CurrentPhase, "プレイヤーターンに戻る");
        AssertEqual(1, board.CurrentTurn, "Turn1");
        AssertEqual(0, controller.LastSpawnedReinforcements.Count, "1回目のターン終了では出現しない");
        AssertTrue(scheduler.HasPending, "まだ未出現");

        controller.EndPlayerTurn();
        AssertEqual(2, board.CurrentTurn, "Turn2");
        AssertEqual(1, controller.LastSpawnedReinforcements.Count, "2回目のターン終了で出現する");
        var spawned = controller.LastSpawnedReinforcements[0];
        AssertTrue(board.TryGetEnemyPiece(spawned.position, out var onBoard), "盤面に出現している");
        AssertEqual(spawned.instanceId, onBoard.instanceId, "盤面の駒のid");
        AssertEqual(9, onBoard.maxHp, "HP");
        AssertEqual(4, onBoard.attack, "攻撃力");
        AssertTrue(!scheduler.HasPending, "全て出現した");

        controller.EndPlayerTurn();
        AssertEqual(0, controller.LastSpawnedReinforcements.Count, "EndPlayerTurnの冒頭で空になる");

        // 増援なし（Reinforcements=null）の従来の動作
        var board2 = NewBoardWithKing(20);
        board2.PlacePiece(Enemy(EnemyArchetype.Scout, 7, 7, 10, 2));
        var plain = NewController(board2, 3, null);
        plain.EndPlayerTurn();
        AssertEqual(BattlePhase.PlayerTurn, plain.CurrentPhase, "増援なしでも通常どおり進む");
        AssertEqual(0, plain.LastSpawnedReinforcements.Count, "増援なしでは空");
    }

    private static void K_ControllerDefeat()
    {
        // キングに隣接する敵がいて、キングが倒れる
        var board = NewBoardWithKing(3);
        board.PlacePiece(Enemy(EnemyArchetype.Scout, 5, 1, 5, 2));
        var scheduler = new ReinforcementScheduler(new[] { Wave(1, 1) }, 8, 8, 3);
        var controller = NewController(board, 3, scheduler);

        controller.EndPlayerTurn();
        AssertEqual(BattlePhase.Defeat, controller.CurrentPhase, "キングが倒れて敗北");
        AssertEqual(DefeatReason.KingDefeated, controller.DefeatReason, "敗北の理由");
        AssertEqual(0, controller.LastSpawnedReinforcements.Count, "敗北ではSpawnDueを呼ばない");
        AssertEqual(1, scheduler.RemainingUnits, "増援は出現していない");
        AssertEqual(0, board.CurrentTurn, "ターンは進まない");
    }

    private static void K_ControllerVictory()
    {
        // 1. 敵が残っていれば、勝利にならず、増援も取り消されない
        var board1 = NewBoardWithKing(20);
        board1.PlacePiece(Player(PieceType.Rook, 3, 3, 10, 3));
        board1.PlacePiece(Enemy(EnemyArchetype.Scout, 3, 5, 3, 2));
        board1.PlacePiece(Enemy(EnemyArchetype.Scout, 6, 6, 10, 2));
        var scheduler1 = new ReinforcementScheduler(new[] { Wave(5, 2) }, 8, 8, 1);
        var controller1 = NewController(board1, 3, scheduler1);

        AssertEqual(ActionResult.Success, controller1.ExecuteAttack(V(3, 3), V(3, 5), out var outcome1), "攻撃が成功する");
        AssertTrue(outcome1.targetDefeated, "敵を倒す");
        AssertEqual(BattlePhase.PlayerTurn, controller1.CurrentPhase, "盤面に敵が残っていれば勝利にならない");
        AssertTrue(scheduler1.HasPending, "増援は取り消されない");
        AssertEqual(2, scheduler1.RemainingUnits, "未出現は2体のまま");
        AssertEqual(1, controller1.DefeatedEnemyCount, "倒した敵は1体");

        // 2. 盤面の敵を全滅させると、未出現の増援は取り消されて勝利になる
        var board2 = NewBoardWithKing(20);
        board2.PlacePiece(Player(PieceType.Rook, 3, 3, 10, 3));
        board2.PlacePiece(Enemy(EnemyArchetype.Scout, 3, 5, 3, 2));
        var scheduler2 = new ReinforcementScheduler(new[] { Wave(5, 2) }, 8, 8, 1);
        var controller2 = NewController(board2, 3, scheduler2);

        AssertEqual(ActionResult.Success, controller2.ExecuteAttack(V(3, 3), V(3, 5), out var outcome2), "攻撃が成功する");
        AssertTrue(outcome2.targetDefeated, "最後の敵を倒す");
        AssertEqual(BattlePhase.Victory, controller2.CurrentPhase, "全滅で勝利");
        AssertTrue(!scheduler2.HasPending, "未出現の増援は取り消される");
        AssertEqual(0, scheduler2.RemainingUnits, "残り0体");
        AssertTrue(!scheduler2.PeekWarning(board2).HasValue, "予告もなくなる");
        AssertEqual(1, controller2.DefeatedEnemyCount, "倒した敵は1体");
        AssertEqual(0, controller2.LootLedger.Collected.Count, "ドロップ生成器なしなら戦利品は0");

        // 3. 増援なし（Reinforcements=null）の従来の勝利
        var board3 = NewBoardWithKing(20);
        board3.PlacePiece(Player(PieceType.Rook, 3, 3, 10, 3));
        board3.PlacePiece(Enemy(EnemyArchetype.Scout, 3, 5, 3, 2));
        var controller3 = NewController(board3, 3, null);
        controller3.ExecuteAttack(V(3, 3), V(3, 5), out _);
        AssertEqual(BattlePhase.Victory, controller3.CurrentPhase, "増援なしでも勝利する");
        AssertEqual(1, controller3.DefeatedEnemyCount, "倒した敵は1体");
    }

    // ---------------------------------------------------------------
    // L. 新しい敵の種類（突撃兵・弓兵）
    // ---------------------------------------------------------------

    private static EncounterPlan GenNew(int floor, EncounterGeneratorSettings settings, bool retreater, int seed)
    {
        return Gen(floor, settings, retreater, seed, 8, 8, true);
    }

    private static BoardState NewOpenBoard()
    {
        return new BoardState(12, 12, V(11, 11));
    }

    private static Vector2Int SimulateAssault(BoardState board, Vector2Int start, Vector2Int target, int steps)
    {
        var current = start;
        for (int i = 0; i < steps; i++)
        {
            if (Cheb(current, target) <= 1) break;
            var next = NearestPieceMoveHelper.BfsFindNextStep(current, target, board);
            if (!next.HasValue) break;
            current = next.Value;
        }
        return current;
    }

    private static void L_ArcherTargeting()
    {
        var from = V(6, 6);

        // 8方向それぞれで、距離3は見つかり、距離4は見つからない
        foreach (var dir in ArcherTargeting.Directions)
        {
            var near = NewOpenBoard();
            var pos3 = from + dir * 3;
            near.PlacePiece(Player(PieceType.Knight, pos3.x, pos3.y, 5, 3));
            AssertTrue(ArcherTargeting.TryFindTarget(near, from, 3, out var found), $"方向{dir}：距離3で見つかる");
            AssertEqual(pos3, found, $"方向{dir}：見つかった位置");

            var far = NewOpenBoard();
            var pos4 = from + dir * 4;
            far.PlacePiece(Player(PieceType.Knight, pos4.x, pos4.y, 5, 3));
            AssertTrue(!ArcherTargeting.TryFindTarget(far, from, 3, out _), $"方向{dir}：距離4は見つからない");
            AssertTrue(ArcherTargeting.TryFindTarget(far, from, 4, out var found4), $"方向{dir}：射程4なら距離4で見つかる");
            AssertEqual(pos4, found4, $"方向{dir}：射程4で見つかった位置");
        }

        // 射線上の最初の駒が味方側なら、それが対象（その先の駒は候補にならない）
        var first = NewOpenBoard();
        first.PlacePiece(Player(PieceType.Knight, 6, 7, 9, 3));
        first.PlacePiece(Player(PieceType.Rook, 6, 8, 1, 3));
        AssertTrue(ArcherTargeting.TryFindTarget(first, from, 3, out var firstTarget), "最初の味方駒が見つかる");
        AssertEqual(V(6, 7), firstTarget, "射線上の最初の駒が対象");

        // 最初の駒が敵側なら遮られる
        var blocked = NewOpenBoard();
        blocked.PlacePiece(Enemy(EnemyArchetype.Scout, 6, 7, 5, 2));
        blocked.PlacePiece(Player(PieceType.Knight, 6, 8, 1, 3));
        AssertTrue(!ArcherTargeting.TryFindTarget(blocked, from, 3, out _), "敵側の駒に遮られる");

        // ignorePosのマスは、遮蔽として無視される
        AssertTrue(ArcherTargeting.TryFindTarget(blocked, from, 3, out var ignored, V(6, 7)), "ignorePosの敵は遮蔽にならない");
        AssertEqual(V(6, 8), ignored, "ignorePosの先の味方駒が対象");

        // ignorePosのマスにいる味方駒は、対象にならない
        var ignoredPlayer = NewOpenBoard();
        ignoredPlayer.PlacePiece(Player(PieceType.Knight, 6, 7, 5, 3));
        AssertTrue(!ArcherTargeting.TryFindTarget(ignoredPlayer, from, 3, out _, V(6, 7)), "ignorePosの駒は対象にならない");

        // キングと他の駒が両方いれば、キング
        var kingBoard = new BoardState(12, 12, V(9, 6));
        kingBoard.PlacePiece(Player(PieceType.King, 9, 6, 20, 0));
        kingBoard.PlacePiece(Player(PieceType.Knight, 6, 8, 1, 3));
        AssertTrue(ArcherTargeting.TryFindTarget(kingBoard, from, 3, out var kingTarget), "キングと駒が射程内");
        AssertEqual(V(9, 6), kingTarget, "HPが低い駒がいてもキングを優先");

        // キング以外はHP最小
        var lowest = NewOpenBoard();
        lowest.PlacePiece(Player(PieceType.Knight, 6, 8, 5, 3));
        lowest.PlacePiece(Player(PieceType.Rook, 3, 6, 2, 3));
        lowest.PlacePiece(Player(PieceType.Bishop, 8, 8, 7, 3));
        AssertTrue(ArcherTargeting.TryFindTarget(lowest, from, 3, out var lowestTarget), "複数の候補");
        AssertEqual(V(3, 6), lowestTarget, "HPが最も低い駒");

        // 同値は座標順（x→y）で先の駒
        var tie = NewOpenBoard();
        tie.PlacePiece(Player(PieceType.Knight, 6, 8, 4, 3));
        tie.PlacePiece(Player(PieceType.Rook, 3, 6, 4, 3));
        AssertTrue(ArcherTargeting.TryFindTarget(tie, from, 3, out var tieTarget), "同値の候補");
        AssertEqual(V(3, 6), tieTarget, "同値は座標順で先の駒");

        // 候補がなければfalse
        AssertTrue(!ArcherTargeting.TryFindTarget(NewOpenBoard(), from, 3, out _), "駒がなければfalse");

        // 盤面外で止まる（例外を出さず、範囲外の駒を探さない）
        var edge = NewOpenBoard();
        edge.PlacePiece(Player(PieceType.Knight, 8, 10, 5, 3));
        AssertTrue(ArcherTargeting.TryFindTarget(edge, V(10, 10), 5, out var edgeTarget), "盤面の端からでも探せる");
        AssertEqual(V(8, 10), edgeTarget, "端からの対象");
        var corner = NewOpenBoard();
        corner.PlacePiece(Player(PieceType.Knight, 0, 3, 5, 3));
        AssertTrue(ArcherTargeting.TryFindTarget(corner, V(0, 0), 3, out var cornerTarget), "角からでも探せる");
        AssertEqual(V(0, 3), cornerTarget, "角からの対象");
        AssertTrue(!ArcherTargeting.TryFindTarget(NewOpenBoard(), V(0, 0), 20, out _), "射程が盤面より大きくても例外にならない");

        // 隣接の判定
        var adjacent = NewOpenBoard();
        adjacent.PlacePiece(Player(PieceType.Knight, 5, 5, 5, 3));
        adjacent.PlacePiece(Enemy(EnemyArchetype.Scout, 9, 9, 5, 2));
        AssertTrue(ArcherTargeting.IsAdjacentToPlayerPiece(adjacent, V(4, 4)), "斜めに隣接");
        AssertTrue(ArcherTargeting.IsAdjacentToPlayerPiece(adjacent, V(5, 6)), "縦に隣接");
        AssertTrue(ArcherTargeting.IsAdjacentToPlayerPiece(adjacent, V(6, 6)), "斜めに隣接（右上）");
        AssertTrue(!ArcherTargeting.IsAdjacentToPlayerPiece(adjacent, V(7, 5)), "距離2は隣接でない");
        AssertTrue(!ArcherTargeting.IsAdjacentToPlayerPiece(adjacent, V(5, 5)), "自分のマスは隣接に含めない");
        AssertTrue(!ArcherTargeting.IsAdjacentToPlayerPiece(adjacent, V(8, 9)), "敵側の駒は数えない");

        var kingAdjacent = new BoardState(12, 12, V(2, 2));
        kingAdjacent.PlacePiece(Player(PieceType.King, 2, 2, 10, 0));
        AssertTrue(ArcherTargeting.IsAdjacentToPlayerPiece(kingAdjacent, V(3, 3)), "キングにも隣接する");
    }

    private static void L_ArcherMoveRule()
    {
        var rule = new ArcherMoveRule();
        var pattern = NewSO<ArcherMovementPatternSO>();
        pattern.attackRange = 3;

        // 射線が通っていれば動かない（パターンがnullでも既定の射程3）
        var board = NewBoardWithKing(20);
        var inLine = Enemy(EnemyArchetype.Archer, 4, 3, 5, 2);
        board.PlacePiece(inLine);
        AssertTrue(!rule.DetermineMoveDestination(inLine, board, pattern).HasValue, "射線が通っていれば動かない");
        AssertTrue(!rule.DetermineMoveDestination(inLine, board, null).HasValue, "パターンnull：既定の射程3で動かない");

        // 射線が通っていなければ、射線の通るマスへ動く（(7,3)から斜めにキングへ届く）
        var board2 = NewBoardWithKing(20);
        var offLine = Enemy(EnemyArchetype.Archer, 6, 4, 5, 2);
        board2.PlacePiece(offLine);
        var step = rule.DetermineMoveDestination(offLine, board2, pattern);
        AssertTrue(step.HasValue, "射線の通るマスへ動く");
        AssertEqual(V(7, 3), step.Value, "射線の通るマス");

        // 味方駒に隣接しないマスを優先する（先に見つかる隣接マス(3,4)・(4,4)より、(4,3)を選ぶ）
        var board3 = new BoardState(8, 8, V(0, 0));
        board3.PlacePiece(Player(PieceType.Knight, 4, 5, 5, 3));
        board3.PlacePiece(Player(PieceType.Rook, 7, 2, 5, 3));
        var archer3 = Enemy(EnemyArchetype.Archer, 3, 3, 5, 2);
        board3.PlacePiece(archer3);
        var step3 = rule.DetermineMoveDestination(archer3, board3, pattern);
        AssertTrue(step3.HasValue, "動く");
        AssertTrue(step3.Value != V(3, 4), "隣接するマスより、隣接しないマスを優先する");
        AssertEqual(V(4, 3), step3.Value, "隣接しないマスのうち、方向の順で最初のマス");

        // 隣接するマスしかなければ、その最初のマス（射程1：撃てるのは隣接するマスだけ）
        var pattern1 = NewSO<ArcherMovementPatternSO>();
        pattern1.attackRange = 1;
        var board4 = new BoardState(8, 8, V(0, 0));
        board4.PlacePiece(Player(PieceType.Knight, 5, 4, 5, 3));
        var archer4 = Enemy(EnemyArchetype.Archer, 3, 3, 5, 2);
        board4.PlacePiece(archer4);
        var step4 = rule.DetermineMoveDestination(archer4, board4, pattern1);
        AssertTrue(step4.HasValue, "動く");
        AssertEqual(V(4, 4), step4.Value, "隣接するマスしかなければ、その最初のマス");

        // 射線の通るマスが無ければ、近づく一歩（味方駒に隣接する一歩は、射線の通るマスとして先に選ばれるため、
        // 「その一歩が隣接ならnull」の分岐は実際には通らない）
        var board5 = NewBoardWithKing(20);
        var far = Enemy(EnemyArchetype.Archer, 7, 7, 5, 2);
        board5.PlacePiece(far);
        var expected = NearestPieceMoveHelper.BfsFindNextStep(V(7, 7), V(4, 0), board5);
        var approach = rule.DetermineMoveDestination(far, board5, pattern);
        AssertTrue(approach.HasValue, "近づく一歩がある");
        AssertEqual(expected.Value, approach.Value, "最も近い駒へ向かう一歩");
        AssertEqual(1, Cheb(approach.Value, V(7, 7)), "1マスだけ動く");
        AssertTrue(!ArcherTargeting.IsAdjacentToPlayerPiece(board5, approach.Value), "味方駒に隣接しない");

        // 味方側の駒がいなければnull
        var empty = new BoardState(8, 8, V(4, 0));
        var lonely = Enemy(EnemyArchetype.Archer, 4, 4, 5, 2);
        empty.PlacePiece(lonely);
        AssertTrue(!rule.DetermineMoveDestination(lonely, empty, pattern).HasValue, "味方側の駒がいなければnull");
    }

    private static void L_AssaultMoveRule()
    {
        var rule = new AssaultMoveRule();
        var pattern = NewSO<AssaultMovementPatternSO>();
        pattern.moveSteps = 2;

        // 2マス進む（パターンがnullでも既定の2）
        var board = NewBoardWithKing(20);
        var enemy = Enemy(EnemyArchetype.Assault, 4, 5, 10, 3);
        board.PlacePiece(enemy);
        var expected = SimulateAssault(board, V(4, 5), V(4, 0), 2);
        var moved = rule.DetermineMoveDestination(enemy, board, pattern);
        AssertTrue(moved.HasValue, "進む");
        AssertEqual(expected, moved.Value, "2マス進んだ位置");
        AssertEqual(2, Cheb(moved.Value, V(4, 5)), "ちょうど2マス進む");
        AssertEqual(expected, rule.DetermineMoveDestination(enemy, board, null).Value, "パターンnull：既定の2マス");

        // 目標に隣接した時点で止まる
        var board2 = NewBoardWithKing(20);
        var near = Enemy(EnemyArchetype.Assault, 4, 2, 10, 3);
        board2.PlacePiece(near);
        var stopped = rule.DetermineMoveDestination(near, board2, pattern);
        AssertTrue(stopped.HasValue, "1マス進む");
        AssertEqual(1, Cheb(stopped.Value, V(4, 2)), "1マスだけ進む");
        AssertEqual(1, Cheb(stopped.Value, V(4, 0)), "キングに隣接して止まる");

        // 既に隣接していればnull
        var board3 = NewBoardWithKing(20);
        var adjacent = Enemy(EnemyArchetype.Assault, 4, 1, 10, 3);
        board3.PlacePiece(adjacent);
        AssertTrue(!rule.DetermineMoveDestination(adjacent, board3, pattern).HasValue, "既に隣接していれば動かない");

        // キングを除くHP最小の駒を狙う
        var board4 = NewBoardWithKing(20);
        board4.PlacePiece(Player(PieceType.Knight, 1, 1, 8, 3));
        board4.PlacePiece(Player(PieceType.Rook, 7, 1, 2, 3));
        var chaser = Enemy(EnemyArchetype.Assault, 4, 1, 10, 3);
        board4.PlacePiece(chaser);
        var toRook = rule.DetermineMoveDestination(chaser, board4, pattern);
        AssertTrue(toRook.HasValue && toRook.Value.x >= 5, "HPが最も低いルークへ向かう");
        AssertEqual(1, Cheb(toRook.Value, V(7, 1)), "ルークに隣接する");

        // HPが同じなら座標順で先の駒
        var board5 = NewBoardWithKing(20);
        board5.PlacePiece(Player(PieceType.Knight, 1, 1, 5, 3));
        board5.PlacePiece(Player(PieceType.Rook, 7, 1, 5, 3));
        var chaser5 = Enemy(EnemyArchetype.Assault, 4, 1, 10, 3);
        board5.PlacePiece(chaser5);
        var toKnight = rule.DetermineMoveDestination(chaser5, board5, pattern);
        AssertTrue(toKnight.HasValue && toKnight.Value.x <= 3, "同値は座標順で先のナイトへ向かう");
        AssertEqual(1, Cheb(toKnight.Value, V(1, 1)), "ナイトに隣接する");

        // キングはHPが最も低くても、キング以外がいればそちらを狙う
        var board6 = NewBoardWithKing(1);
        board6.PlacePiece(Player(PieceType.Knight, 4, 6, 20, 3));
        var chaser6 = Enemy(EnemyArchetype.Assault, 4, 4, 10, 3);
        board6.PlacePiece(chaser6);
        var toKnight6 = rule.DetermineMoveDestination(chaser6, board6, pattern);
        AssertTrue(toKnight6.HasValue, "進む");
        AssertEqual(1, Cheb(toKnight6.Value, V(4, 6)), "キングではなくナイトへ向かう");

        // moveStepsで歩数が変わる
        var board7 = NewBoardWithKing(20);
        var walker = Enemy(EnemyArchetype.Assault, 4, 6, 10, 3);
        board7.PlacePiece(walker);
        var pattern1 = NewSO<AssaultMovementPatternSO>();
        pattern1.moveSteps = 1;
        var pattern3 = NewSO<AssaultMovementPatternSO>();
        pattern3.moveSteps = 3;
        var one = rule.DetermineMoveDestination(walker, board7, pattern1);
        var three = rule.DetermineMoveDestination(walker, board7, pattern3);
        AssertEqual(SimulateAssault(board7, V(4, 6), V(4, 0), 1), one.Value, "moveSteps=1");
        AssertEqual(1, Cheb(one.Value, V(4, 6)), "1マス進む");
        AssertEqual(SimulateAssault(board7, V(4, 6), V(4, 0), 3), three.Value, "moveSteps=3");
        AssertEqual(3, Cheb(three.Value, V(4, 6)), "3マス進む");

        var board8 = NewBoardWithKing(20);
        var close = Enemy(EnemyArchetype.Assault, 4, 2, 10, 3);
        board8.PlacePiece(close);
        AssertEqual(1, Cheb(rule.DetermineMoveDestination(close, board8, pattern3).Value, V(4, 2)), "moveSteps=3でも、隣接したら止まる");

        // 経路が駒で塞がれていれば迂回する
        var board9 = NewBoardWithKing(20);
        board9.PlacePiece(Enemy(EnemyArchetype.Scout, 3, 2, 5, 2));
        board9.PlacePiece(Enemy(EnemyArchetype.Scout, 4, 2, 5, 2));
        board9.PlacePiece(Enemy(EnemyArchetype.Scout, 5, 2, 5, 2));
        var detour = Enemy(EnemyArchetype.Assault, 4, 3, 10, 3);
        board9.PlacePiece(detour);
        var around = rule.DetermineMoveDestination(detour, board9, pattern);
        AssertTrue(around.HasValue, "迂回して進む");
        AssertTrue(!board9.IsOccupied(around.Value), "駒のいるマスには進まない");
        AssertEqual(2, Cheb(around.Value, V(4, 3)), "2マス進む");
        AssertEqual(2, Cheb(around.Value, V(4, 0)), "迂回して、キングまで距離2");

        // 進めなければnull
        var board10 = NewBoardWithKing(20);
        board10.PlacePiece(Enemy(EnemyArchetype.Scout, 1, 0, 5, 2));
        board10.PlacePiece(Enemy(EnemyArchetype.Scout, 0, 1, 5, 2));
        board10.PlacePiece(Enemy(EnemyArchetype.Scout, 1, 1, 5, 2));
        var trapped = Enemy(EnemyArchetype.Assault, 0, 0, 10, 3);
        board10.PlacePiece(trapped);
        AssertTrue(!rule.DetermineMoveDestination(trapped, board10, pattern).HasValue, "囲まれていて進めなければnull");

        // 味方側の駒がいなければnull
        var empty = new BoardState(8, 8, V(4, 0));
        var lonely = Enemy(EnemyArchetype.Assault, 4, 4, 10, 3);
        empty.PlacePiece(lonely);
        AssertTrue(!rule.DetermineMoveDestination(lonely, empty, pattern).HasValue, "味方側の駒がいなければnull");
    }

    private static EnemyTurnProcessor NewMixedProcessor(int kingDamage, int archerRange = 3)
    {
        var archer = NewSO<ArcherMovementPatternSO>();
        archer.kingDamage = kingDamage;
        archer.attackRange = archerRange;
        var assault = NewSO<AssaultMovementPatternSO>();
        assault.kingDamage = kingDamage;
        assault.moveSteps = 2;
        var scout = NewSO<ChaseNearestMovementPatternSO>();
        scout.kingDamage = kingDamage;

        var rules = new Dictionary<EnemyArchetype, IEnemyMoveRule>
        {
            { EnemyArchetype.Archer, new ArcherMoveRule() },
            { EnemyArchetype.Assault, new AssaultMoveRule() },
            { EnemyArchetype.Scout, new ChaseNearestMoveRule() }
        };
        var patterns = new Dictionary<EnemyArchetype, EnemyMovementPatternSO>
        {
            { EnemyArchetype.Archer, archer },
            { EnemyArchetype.Assault, assault },
            { EnemyArchetype.Scout, scout }
        };
        return new EnemyTurnProcessor(rules, patterns);
    }

    private static void L_EnemyTurnArcher()
    {
        // 射程3のキングを撃つ
        var board = NewBoardWithKing(20);
        board.PlacePiece(Enemy(EnemyArchetype.Archer, 4, 3, 5, 2));
        var result = NewMixedProcessor(3).Process(board);
        board.TryGetPlayerPiece(V(4, 0), out var king);
        AssertEqual(17, king.currentHp, "キングが kingDamage(3) を受ける");
        AssertEqual(1, result.actions.Count, "行動は1件");
        AssertTrue(result.actions[0].attackedKing, "キングを撃った");
        AssertEqual(3, result.actions[0].damage, "ダメージはkingDamage");
        AssertEqual(V(4, 0), result.actions[0].targetPosition.Value, "対象はキングのマス");
        AssertTrue(!result.actions[0].moveDestination.HasValue, "射線が通っているので動かない");
        AssertTrue(board.TryGetEnemyPiece(V(4, 3), out _), "弓兵は元の位置のまま");

        // キングを撃って倒す
        var board1 = NewBoardWithKing(3);
        board1.PlacePiece(Enemy(EnemyArchetype.Archer, 4, 3, 5, 2));
        var result1 = NewMixedProcessor(3).Process(board1);
        AssertTrue(result1.kingDefeated, "キングが倒れる");
        AssertTrue(result1.actions[0].targetDefeated, "記録にも倒れたと残る");

        // 射線上の味方駒を撃つ（ダメージ＝敵の攻撃力）
        var board2 = NewBoardWithKing(20);
        board2.PlacePiece(Player(PieceType.Knight, 4, 4, 8, 3));
        board2.PlacePiece(Enemy(EnemyArchetype.Archer, 4, 6, 5, 2));
        var result2 = NewMixedProcessor(3).Process(board2);
        board2.TryGetPlayerPiece(V(4, 4), out var knight);
        AssertEqual(6, knight.currentHp, "ナイトのHPが攻撃力(2)分減る");
        AssertTrue(!result2.actions[0].attackedKing, "キングは撃たない");
        AssertEqual(V(4, 4), result2.actions[0].targetPosition.Value, "対象マスが記録に残る");
        AssertEqual(2, result2.actions[0].damage, "攻撃力が記録に残る");
        AssertTrue(!result2.actions[0].targetDefeated, "倒していない");
        board2.TryGetPlayerPiece(V(4, 0), out var king2);
        AssertEqual(20, king2.currentHp, "キングのHPは変わらない");

        // 間に敵がいると撃てず、移動だけになる
        var board3 = NewBoardWithKing(20);
        board3.PlacePiece(Player(PieceType.Knight, 4, 3, 8, 3));
        var stun = new[] { new ActiveStatusEffect { type = StatusEffectType.Stun, remainingTurns = 3 } };
        board3.PlacePiece(Enemy(EnemyArchetype.Scout, 4, 5, 5, 2, stun)); // 動かない遮蔽
        board3.PlacePiece(Enemy(EnemyArchetype.Archer, 4, 6, 5, 2));
        var result3 = NewMixedProcessor(3).Process(board3);
        var archerAction = result3.actions[result3.actions.Count - 1]; // 座標順で最後（(4,6)）
        AssertTrue(archerAction.moveDestination.HasValue, "撃てないので移動する");
        AssertTrue(!archerAction.targetPosition.HasValue, "撃っていない");
        board3.TryGetPlayerPiece(V(4, 3), out var knight3);
        AssertEqual(8, knight3.currentHp, "ナイトのHPは変わらない");

        // スタン中は何もしない
        var board4 = NewBoardWithKing(20);
        board4.PlacePiece(Enemy(EnemyArchetype.Archer, 4, 3, 5, 2, stun));
        var result4 = NewMixedProcessor(3).Process(board4);
        AssertTrue(result4.actions[0].wasStunned, "スタンされている");
        AssertTrue(!result4.actions[0].attackedKing, "撃たない");
        board4.TryGetPlayerPiece(V(4, 0), out var king4);
        AssertEqual(20, king4.currentHp, "キングのHPは変わらない");

        // スロウで移動を飛ばした場合も、射線が通っていれば撃つ
        var slow = new[] { new ActiveStatusEffect { type = StatusEffectType.Slow, remainingTurns = 5, magnitude = 1f, appliedTurn = 0 } };
        var board5 = NewBoardWithKing(20);
        board5.PlacePiece(Enemy(EnemyArchetype.Archer, 4, 3, 5, 2, slow));
        var result5 = NewMixedProcessor(3).Process(board5);
        AssertTrue(!result5.actions[0].moveDestination.HasValue, "移動しない");
        AssertTrue(result5.actions[0].attackedKing, "スロウでも射線が通っていれば撃つ");
        board5.TryGetPlayerPiece(V(4, 0), out var king5);
        AssertEqual(17, king5.currentHp, "キングのHPが減る");

        // スロウで移動を飛ばすと、射線の通らない位置からは撃てない
        var board6 = NewBoardWithKing(20);
        board6.PlacePiece(Enemy(EnemyArchetype.Archer, 6, 4, 5, 2, slow));
        var result6 = NewMixedProcessor(3).Process(board6);
        AssertTrue(!result6.actions[0].moveDestination.HasValue, "スロウで移動を飛ばす");
        AssertTrue(!result6.actions[0].targetPosition.HasValue, "射線が通らないので撃たない");

        // 駒が撃破され、全滅の判定が機能する
        var board7 = NewBoardWithKing(20);
        board7.PlacePiece(Player(PieceType.Knight, 4, 4, 2, 3));
        board7.PlacePiece(Enemy(EnemyArchetype.Archer, 4, 6, 5, 5));
        var result7 = NewMixedProcessor(3).Process(board7);
        AssertTrue(result7.actions[0].targetDefeated, "駒を撃破した");
        AssertTrue(!board7.TryGetPlayerPiece(V(4, 4), out _), "撃破された駒は盤面から消える");
        AssertEqual(1, board7.Graveyard.Count, "墓地に入る");
        AssertTrue(result7.allPiecesDefeated, "味方駒が全滅した");
        AssertTrue(!result7.kingDefeated, "キングは無事");

        // 突撃兵が2マス動いたあと、隣接する駒を攻撃する
        var board8 = NewBoardWithKing(20);
        board8.PlacePiece(Player(PieceType.Knight, 4, 3, 5, 3));
        board8.PlacePiece(Enemy(EnemyArchetype.Assault, 4, 6, 10, 3));
        var result8 = NewMixedProcessor(3).Process(board8);
        var assaultAction = result8.actions[0];
        AssertTrue(assaultAction.moveDestination.HasValue, "突撃兵が動く");
        AssertEqual(1, Cheb(assaultAction.moveDestination.Value, V(4, 3)), "2マス進んで、ナイトに隣接する");
        AssertEqual(V(4, 3), assaultAction.targetPosition.Value, "隣接したナイトを攻撃する");
        AssertEqual(3, assaultAction.damage, "ダメージは攻撃力");
        board8.TryGetPlayerPiece(V(4, 3), out var knight8);
        AssertEqual(2, knight8.currentHp, "ナイトのHPが減る");
    }

    private static EnemySpawn FindFirst(EncounterPlan plan, EnemyArchetype archetype)
    {
        return FirstOf(plan, archetype);
    }

    private static List<ReinforcementEntry> FlattenReinforcements(EncounterPlan plan)
    {
        var list = new List<ReinforcementEntry>();
        foreach (var wave in plan.reinforcementWaves) list.AddRange(wave.entries);
        return list;
    }

    private static void AssertReinforcementEntry(ReinforcementEntry entry, EnemyArchetype archetype,
        int hp, int attack, int bonus, string label)
    {
        AssertEqual(archetype, entry.archetype, $"{label}：種類");
        AssertEqual(hp, entry.hp, $"{label}：HP");
        AssertEqual(attack, entry.attack, $"{label}：攻撃力");
        AssertEqual(bonus, entry.dropTierBonus, $"{label}：dropTierBonus");
    }

    private static void L_GenComposition()
    {
        var s = new EncounterGeneratorSettings();

        // 1〜2階は全てスカウト
        foreach (int floor in new[] { 1, 2 })
        {
            var plan = GenNew(floor, s, false, 1);
            AssertEqual(0, CountOf(plan, EnemyArchetype.Assault), $"{floor}階：突撃兵なし");
            AssertEqual(0, CountOf(plan, EnemyArchetype.Archer), $"{floor}階：弓兵なし");
            AssertEqual(2, CountOf(plan, EnemyArchetype.Scout), $"{floor}階：スカウト2体");
        }

        // 3階：スカウト枠3体 → 突撃兵1体・スカウト2体
        var floor3 = GenNew(3, s, false, 1);
        AssertEqual(1, CountOf(floor3, EnemyArchetype.Assault), "3階：突撃兵1体");
        AssertEqual(0, CountOf(floor3, EnemyArchetype.Archer), "3階：弓兵なし");
        AssertEqual(2, CountOf(floor3, EnemyArchetype.Scout), "3階：スカウト2体");

        // 5階（ボス階）：ボス＋弓兵1・突撃兵1・スカウト1（弓兵が先頭の枠）
        var oldFloor5 = Gen(5, s, false, 1);
        var floor5 = GenNew(5, s, false, 1);
        AssertEqual(4, floor5.enemies.Count, "5階：敵は4体");
        AssertEqual(EnemyArchetype.Boss, floor5.enemies[0].archetype, "5階：ボスが先頭");
        AssertEqual(EnemyArchetype.Archer, floor5.enemies[1].archetype, "5階：弓兵が最初のスカウト枠");
        AssertEqual(EnemyArchetype.Assault, floor5.enemies[2].archetype, "5階：次が突撃兵");
        AssertEqual(EnemyArchetype.Scout, floor5.enemies[3].archetype, "5階：残りはスカウト");

        // HP・攻撃力（5階のスカウトはHP10・攻撃力4）
        var scout5 = FindFirst(oldFloor5, EnemyArchetype.Scout);
        AssertEqual(10, scout5.hp, "前提：5階のスカウトHP");
        AssertEqual(4, scout5.attack, "前提：5階のスカウト攻撃力");
        AssertEqual(7, FindFirst(floor5, EnemyArchetype.Assault).hp, "突撃兵のHP=round(10×0.7)");
        AssertEqual(5, FindFirst(floor5, EnemyArchetype.Assault).attack, "突撃兵の攻撃力=4+1");
        AssertEqual(6, FindFirst(floor5, EnemyArchetype.Archer).hp, "弓兵のHP=round(10×0.6)");
        AssertEqual(4, FindFirst(floor5, EnemyArchetype.Archer).attack, "弓兵の攻撃力=4+0");
        AssertEqual(10, FindFirst(floor5, EnemyArchetype.Scout).hp, "残りのスカウトのHPは変わらない");
        AssertEqual(4, FindFirst(floor5, EnemyArchetype.Scout).attack, "残りのスカウトの攻撃力は変わらない");

        // 19階（スカウト枠5体）：弓兵2・突撃兵2・スカウト1。弓兵が先頭の枠（敵陣の最上段）
        var floor19 = GenNew(19, s, false, 1);
        AssertEqual(5, floor19.enemies.Count, "19階：敵は5体");
        AssertEqual(2, CountOf(floor19, EnemyArchetype.Archer), "19階：弓兵2体");
        AssertEqual(2, CountOf(floor19, EnemyArchetype.Assault), "19階：突撃兵2体");
        AssertEqual(1, CountOf(floor19, EnemyArchetype.Scout), "19階：スカウト1体");
        AssertEqual(EnemyArchetype.Archer, floor19.enemies[0].archetype, "19階：先頭は弓兵");
        AssertEqual(EnemyArchetype.Archer, floor19.enemies[1].archetype, "19階：2番目も弓兵");
        AssertEqual(EnemyArchetype.Assault, floor19.enemies[2].archetype, "19階：3番目は突撃兵");
        AssertEqual(EnemyArchetype.Assault, floor19.enemies[3].archetype, "19階：4番目も突撃兵");
        AssertEqual(EnemyArchetype.Scout, floor19.enemies[4].archetype, "19階：最後はスカウト");
        AssertEqual(7, floor19.enemies[0].position.y, "弓兵は敵陣の最上段");
        AssertEqual(7, floor19.enemies[1].position.y, "弓兵は敵陣の最上段");
        AssertEqual(17, FindFirst(floor19, EnemyArchetype.Assault).hp, "19階の突撃兵HP=round(24×0.7)");
        AssertEqual(10, FindFirst(floor19, EnemyArchetype.Assault).attack, "19階の突撃兵攻撃力=9+1");
        AssertEqual(14, FindFirst(floor19, EnemyArchetype.Archer).hp, "19階の弓兵HP=round(24×0.6)");
        AssertEqual(9, FindFirst(floor19, EnemyArchetype.Archer).attack, "19階の弓兵攻撃力=9");

        // スカウトは最低1体残る
        for (int floor = 1; floor <= 30; floor++)
        {
            foreach (int seed in new[] { 1, 2, 3 })
            {
                var plan = GenNew(floor, s, true, seed);
                AssertTrue(CountOf(plan, EnemyArchetype.Scout) >= 1, $"{floor}階(seed{seed})：スカウトが1体以上残る");
            }
        }

        // allowAssault=false／allowArcher=false
        var noAssault = EncounterGenerator.Generate(19, 8, 8, s, 10, 4, 6, 3, false, 1, allowAssault: false, allowArcher: true);
        AssertEqual(0, CountOf(noAssault, EnemyArchetype.Assault), "allowAssault=false：突撃兵なし");
        AssertEqual(2, CountOf(noAssault, EnemyArchetype.Archer), "allowAssault=false：弓兵は出る");
        AssertEqual(3, CountOf(noAssault, EnemyArchetype.Scout), "allowAssault=false：スカウトが残りの枠");
        var noArcher = EncounterGenerator.Generate(19, 8, 8, s, 10, 4, 6, 3, false, 1, allowAssault: true, allowArcher: false);
        AssertEqual(0, CountOf(noArcher, EnemyArchetype.Archer), "allowArcher=false：弓兵なし");
        AssertEqual(2, CountOf(noArcher, EnemyArchetype.Assault), "allowArcher=false：突撃兵は出る");

        // FromFloorが0以下なら出ない／指定した階から出る
        var noAssaultFloor = new EncounterGeneratorSettings { assaultFromFloor = 0 };
        AssertEqual(0, CountOf(GenNew(19, noAssaultFloor, false, 1), EnemyArchetype.Assault), "assaultFromFloor=0：突撃兵なし");
        var noArcherFloor = new EncounterGeneratorSettings { archerFromFloor = 0 };
        AssertEqual(0, CountOf(GenNew(19, noArcherFloor, false, 1), EnemyArchetype.Archer), "archerFromFloor=0：弓兵なし");
        var lateAssault = new EncounterGeneratorSettings { assaultFromFloor = 10 };
        AssertEqual(0, CountOf(GenNew(9, lateAssault, false, 1), EnemyArchetype.Assault), "assaultFromFloor=10：9階は出ない");
        AssertTrue(CountOf(GenNew(10, lateAssault, false, 1), EnemyArchetype.Assault) >= 1, "assaultFromFloor=10：10階から出る");

        // 新しい種類の有無で、初期の敵の位置と、増援の総数・出現ターンは変わらない（種類・HP・攻撃力だけが変わる）
        foreach (int seed in new[] { 1, 77, 12345 })
        {
            for (int floor = 1; floor <= 30; floor++)
            {
                var off = Gen(floor, s, true, seed);
                var on = GenNew(floor, s, true, seed);
                AssertEqual(off.enemies.Count, on.enemies.Count, $"{floor}F(seed{seed})：敵の数");
                for (int i = 0; i < off.enemies.Count; i++)
                {
                    AssertEqual(off.enemies[i].position, on.enemies[i].position, $"{floor}F[{i}]：位置");

                    if (off.enemies[i].archetype != EnemyArchetype.Scout)
                    {
                        // ボス・逃げる敵は変わらない
                        AssertEqual(off.enemies[i].archetype, on.enemies[i].archetype, $"{floor}F[{i}]：種類");
                        AssertEqual(off.enemies[i].hp, on.enemies[i].hp, $"{floor}F[{i}]：HP");
                        AssertEqual(off.enemies[i].attack, on.enemies[i].attack, $"{floor}F[{i}]：攻撃力");
                    }
                }

                AssertEqual(off.reinforcementWaves.Count, on.reinforcementWaves.Count, $"{floor}F：増援のウェーブ数");
                for (int i = 0; i < off.reinforcementWaves.Count; i++)
                {
                    AssertEqual(off.reinforcementWaves[i].spawnTurn, on.reinforcementWaves[i].spawnTurn, $"{floor}F[{i}]：出現ターン");
                    AssertEqual(off.reinforcementWaves[i].entries.Count, on.reinforcementWaves[i].entries.Count, $"{floor}F[{i}]：体数");
                }
            }
        }

        // 増援の種類の並び：u=0:スカウト, 1:突撃兵, 2:スカウト, 3:弓兵, 4:スカウト, 5:突撃兵, 6:スカウト, 7:弓兵
        // 19階（スカウトHP24・攻撃力9。突撃兵の基礎HP17・攻撃力10、弓兵の基礎HP14・攻撃力9）。
        // 各体のHP・攻撃力・dropTierBonusは、その種類の基礎値にウェーブの段階制を適用した値（1回2体：k=u/2）
        var r19 = FlattenReinforcements(floor19);
        AssertEqual(8, r19.Count, "19階：増援は8体");
        AssertReinforcementEntry(r19[0], EnemyArchetype.Scout, 24, 9, 0, "19階 u0");
        AssertReinforcementEntry(r19[1], EnemyArchetype.Assault, 17, 10, 0, "19階 u1");
        AssertReinforcementEntry(r19[2], EnemyArchetype.Scout, 29, 9, 0, "19階 u2");
        AssertReinforcementEntry(r19[3], EnemyArchetype.Archer, 17, 9, 0, "19階 u3");
        AssertReinforcementEntry(r19[4], EnemyArchetype.Scout, 34, 10, 1, "19階 u4");
        AssertReinforcementEntry(r19[5], EnemyArchetype.Assault, 24, 11, 1, "19階 u5");
        AssertReinforcementEntry(r19[6], EnemyArchetype.Scout, 38, 10, 1, "19階 u6");
        AssertReinforcementEntry(r19[7], EnemyArchetype.Archer, 22, 10, 1, "19階 u7");

        // 7階（スカウトHP12・攻撃力5。突撃兵の基礎HP8・攻撃力6、弓兵の基礎HP7・攻撃力5。1回1体：k=u）
        var r7 = FlattenReinforcements(GenNew(7, s, false, 1));
        AssertEqual(4, r7.Count, "7階：増援は4体");
        AssertReinforcementEntry(r7[0], EnemyArchetype.Scout, 12, 5, 0, "7階 u0");
        AssertReinforcementEntry(r7[1], EnemyArchetype.Assault, 10, 6, 0, "7階 u1");
        AssertReinforcementEntry(r7[2], EnemyArchetype.Scout, 17, 6, 1, "7階 u2");
        AssertReinforcementEntry(r7[3], EnemyArchetype.Archer, 11, 6, 1, "7階 u3");

        // 無効にした種類は、スカウトに戻る（段階制はスカウトの基礎値に対して適用される）
        var r19NoAssault = FlattenReinforcements(noAssault);
        AssertReinforcementEntry(r19NoAssault[1], EnemyArchetype.Scout, 24, 9, 0, "突撃兵なし u1");
        AssertReinforcementEntry(r19NoAssault[3], EnemyArchetype.Archer, 17, 9, 0, "突撃兵なし u3");
        AssertReinforcementEntry(r19NoAssault[5], EnemyArchetype.Scout, 34, 10, 1, "突撃兵なし u5");
        var r19NoArcher = FlattenReinforcements(noArcher);
        AssertReinforcementEntry(r19NoArcher[3], EnemyArchetype.Scout, 29, 9, 0, "弓兵なし u3");
        AssertReinforcementEntry(r19NoArcher[7], EnemyArchetype.Scout, 38, 10, 1, "弓兵なし u7");
    }

    private static void L_NamesAndDrops()
    {
        AssertEqual("突撃兵", EnemyNames.GetDisplayName(EnemyArchetype.Assault, 3, 5, 15), "突撃兵の表示名");
        AssertEqual("弓兵", EnemyNames.GetDisplayName(EnemyArchetype.Archer, 3, 5, 15), "弓兵の表示名");
        AssertEqual("突撃兵", EnemyNames.GetDisplayName(EnemyArchetype.Assault, 5, 5, 15), "ボス階でも突撃兵の表示名は同じ");
        AssertEqual("スカウト", EnemyNames.GetDisplayName(EnemyArchetype.Scout, 3, 5, 15), "スカウトの表示名は変わらない");
        AssertEqual("逃げる敵", EnemyNames.GetDisplayName(EnemyArchetype.Retreater, 3, 5, 15), "逃げる敵の表示名は変わらない");

        AssertEqual(2, DropRules.GetQualityTier(EnemyArchetype.Assault), "突撃兵のドロップ品質");
        AssertEqual(2, DropRules.GetQualityTier(EnemyArchetype.Archer), "弓兵のドロップ品質");
        AssertEqual(1, DropRules.GetQualityTier(EnemyArchetype.Scout), "スカウトのドロップ品質は変わらない");
        AssertEqual(3, DropRules.GetQualityTier(EnemyArchetype.Boss), "ボスのドロップ品質は変わらない");
        AssertEqual(3, DropRules.GetBoostedQualityTier(EnemyArchetype.Assault, 1), "突撃兵+1は3");
        AssertEqual(3, DropRules.GetBoostedQualityTier(EnemyArchetype.Archer, 5), "弓兵は上限3");
        AssertEqual(2, DropRules.GetBoostedQualityTier(EnemyArchetype.Archer, 0), "弓兵+0は2");

        // 既存の値は変わらない
        AssertEqual(0, (int)EnemyArchetype.Boss, "Bossの値");
        AssertEqual(1, (int)EnemyArchetype.Scout, "Scoutの値");
        AssertEqual(2, (int)EnemyArchetype.Retreater, "Retreaterの値");
        AssertEqual(3, (int)EnemyArchetype.Assault, "Assaultの値");
        AssertEqual(4, (int)EnemyArchetype.Archer, "Archerの値");
    }


    // ---------------------------------------------------------------
    // N. クイーン
    // ---------------------------------------------------------------

    private static QueenMovementPatternSO NewQueenPattern(int moveRange)
    {
        var pattern = NewSO<QueenMovementPatternSO>();
        pattern.moveRange = moveRange; // CreateInstanceではReset()が呼ばれないため、明示的に設定する
        return pattern;
    }

    private static void N_QueenRange()
    {
        var rule = new QueenLineRule();
        var board = new BoardState(8, 8, V(4, 0));
        var queen = Player(PieceType.Queen, 3, 3, 16, 5);

        // 射程3：8方向×3マス
        var range3 = rule.GetMovableTiles(queen, board, NewQueenPattern(3));
        AssertEqual(24, range3.Count, "moveRange=3：24マス");
        AssertEqual(24, new HashSet<Vector2Int>(range3).Count, "moveRange=3：重複なし");
        AssertTrue(range3.Contains(V(6, 3)) && !range3.Contains(V(7, 3)), "右は3マスまで");
        AssertTrue(range3.Contains(V(6, 6)) && !range3.Contains(V(7, 7)), "右上は3マスまで");
        AssertTrue(!range3.Contains(V(3, 3)), "自分のマスは含まない");
        AssertTrue(!range3.Contains(V(5, 4)), "L字（クイーンの動きではない）は含まない");

        // 射程1：隣接8マス
        var range1 = rule.GetMovableTiles(queen, board, NewQueenPattern(1));
        AssertSetEqual(new[]
        {
            V(4, 3), V(2, 3), V(3, 4), V(3, 2), V(4, 4), V(4, 2), V(2, 4), V(2, 2)
        }, range1, "moveRange=1：隣接8マス");

        // 無制限（0）：右4・左3・上4・下3・右上4・右下3・左上3・左下3 = 27マス
        var unlimited = rule.GetMovableTiles(queen, board, NewQueenPattern(0));
        AssertEqual(27, unlimited.Count, "moveRange=0：27マス");
        AssertEqual(27, new HashSet<Vector2Int>(unlimited).Count, "moveRange=0：重複なし");
        AssertTrue(unlimited.Contains(V(7, 3)) && unlimited.Contains(V(7, 7)) && unlimited.Contains(V(0, 0)), "盤面の端まで届く");

        // 隅（0,0）で射程3：右3・上3・右上3 = 9マス
        var corner = Player(PieceType.Queen, 0, 0, 16, 5);
        var cornerTiles = rule.GetMovableTiles(corner, board, NewQueenPattern(3));
        AssertEqual(9, cornerTiles.Count, "隅：9マス");
        AssertTrue(cornerTiles.Contains(V(3, 0)) && cornerTiles.Contains(V(0, 3)) && cornerTiles.Contains(V(3, 3)), "隅からの射線");

        // 敵がいなければ攻撃対象なし
        AssertEqual(0, rule.GetAttackableTiles(queen, board, NewQueenPattern(3)).Count, "敵がいなければ攻撃対象なし");
    }

    private static void N_QueenBlocking()
    {
        var rule = new QueenLineRule();
        var pattern = NewQueenPattern(3);
        var queen = Player(PieceType.Queen, 3, 3, 16, 5);

        // 味方が射線上にあれば、そこで止まる（その駒のマスとその先は、移動・攻撃の対象外）
        var board = new BoardState(8, 8, V(4, 0));
        board.PlacePiece(Player(PieceType.Rook, 3, 5, 10, 3));        // 上：距離2に味方
        board.PlacePiece(Enemy(EnemyArchetype.Scout, 3, 6, 5, 2));    // 味方の先の敵（遮られる）
        board.PlacePiece(Enemy(EnemyArchetype.Scout, 5, 3, 5, 2));    // 右：距離2に敵
        board.PlacePiece(Enemy(EnemyArchetype.Scout, 3, 0, 5, 2));    // 下：距離3に敵

        var movable = rule.GetMovableTiles(queen, board, pattern);
        var attackable = rule.GetAttackableTiles(queen, board, pattern);

        AssertTrue(movable.Contains(V(3, 4)), "上：味方の手前のマスへは移動できる");
        AssertTrue(!movable.Contains(V(3, 5)) && !movable.Contains(V(3, 6)), "上：味方のマスとその先へは移動できない");
        AssertTrue(!attackable.Contains(V(3, 5)) && !attackable.Contains(V(3, 6)), "上：味方のマスとその先の敵は攻撃できない");

        // 敵が射線上にあれば、手前までが移動可能で、その敵が攻撃可能（その先は対象外）
        AssertTrue(movable.Contains(V(4, 3)), "右：敵の手前のマスへは移動できる");
        AssertTrue(!movable.Contains(V(5, 3)) && !movable.Contains(V(6, 3)), "右：敵のマスとその先へは移動できない");
        AssertTrue(attackable.Contains(V(5, 3)), "右：敵を攻撃できる");

        // 距離3（射程内）の敵は攻撃できる
        AssertTrue(movable.Contains(V(3, 2)) && movable.Contains(V(3, 1)) && !movable.Contains(V(3, 0)), "下：敵の手前までが移動可能");
        AssertTrue(attackable.Contains(V(3, 0)), "下：距離3の敵を攻撃できる");
        AssertEqual(2, attackable.Count, "攻撃対象は右と下の敵だけ");

        // 射程の外（距離4）の敵は攻撃できない
        var far = new BoardState(8, 8, V(4, 0));
        far.PlacePiece(Enemy(EnemyArchetype.Scout, 7, 3, 5, 2));
        AssertEqual(0, rule.GetAttackableTiles(queen, far, pattern).Count, "距離4の敵は攻撃できない");
        AssertEqual(1, rule.GetAttackableTiles(queen, far, NewQueenPattern(4)).Count, "射程4なら攻撃できる");
        AssertEqual(1, rule.GetAttackableTiles(queen, far, NewQueenPattern(0)).Count, "無制限なら攻撃できる");

        // 8方向すべてで、敵を攻撃できる
        var directions = new[]
        {
            V(1, 0), V(-1, 0), V(0, 1), V(0, -1), V(1, 1), V(1, -1), V(-1, 1), V(-1, -1)
        };
        foreach (var dir in directions)
        {
            var single = new BoardState(8, 8, V(4, 0));
            var enemyPos = V(3, 3) + dir * 2;
            single.PlacePiece(Enemy(EnemyArchetype.Scout, enemyPos.x, enemyPos.y, 5, 2));

            AssertSetEqual(new[] { enemyPos }, rule.GetAttackableTiles(queen, single, pattern), $"方向{dir}：敵を攻撃できる");
            var tiles = rule.GetMovableTiles(queen, single, pattern);
            AssertTrue(tiles.Contains(V(3, 3) + dir), $"方向{dir}：手前のマスへ移動できる");
            AssertTrue(!tiles.Contains(enemyPos), $"方向{dir}：敵のマスへは移動できない");
        }
    }

    private static void N_QueenAttack()
    {
        var rule = new QueenLineRule();
        var board = new BoardState(8, 8, V(4, 0));
        var pattern = NewQueenPattern(3);
        var attacker = Player(PieceType.Queen, 3, 3, 16, 5);

        var survivor = Enemy(EnemyArchetype.Scout, 5, 3, 10, 2);
        var outcome = rule.ExecuteAttack(attacker, survivor, board, pattern);
        AssertEqual(5, outcome.damage, "ダメージ＝攻撃力");
        AssertTrue(!outcome.targetDefeated, "HP10に5ダメージでは倒れない");
        AssertTrue(!outcome.KnockbackOccurred, "吹き飛ばしは発生しない");
        AssertTrue(!outcome.PursuitMoveAvailable, "追撃移動は発生しない");
        AssertTrue(!outcome.ChainCollisionOccurred, "連鎖衝突は発生しない");
        AssertEqual(0, outcome.appliedEffects.Count, "状態異常の定義がなければ付与なし");

        // HPが攻撃力以下の敵は倒れる
        AssertTrue(rule.ExecuteAttack(attacker, Enemy(EnemyArchetype.Scout, 5, 3, 5, 2), board, pattern).targetDefeated, "HP5に5ダメージで倒れる");
        AssertTrue(rule.ExecuteAttack(attacker, Enemy(EnemyArchetype.Scout, 5, 3, 4, 2), board, pattern).targetDefeated, "HP4に5ダメージで倒れる");
        AssertTrue(!rule.ExecuteAttack(attacker, Enemy(EnemyArchetype.Scout, 5, 3, 6, 2), board, pattern).targetDefeated, "HP6に5ダメージでは倒れない");

        // 倒しても、吹き飛ばし・追撃移動は発生しない
        var killing = rule.ExecuteAttack(attacker, Enemy(EnemyArchetype.Scout, 5, 3, 1, 2), board, pattern);
        AssertTrue(killing.targetDefeated, "倒す");
        AssertTrue(!killing.KnockbackOccurred && !killing.PursuitMoveAvailable, "倒しても吹き飛ばし・追撃移動はない");

        // 攻撃力が変わればダメージも変わる
        var strong = Player(PieceType.Queen, 3, 3, 16, 9);
        AssertEqual(9, rule.ExecuteAttack(strong, survivor, board, pattern).damage, "攻撃力9ならダメージ9");

        // patternのonHitEffectsに状態異常を設定すると、appliedEffectsに含まれる
        pattern.onHitEffects.Add(new OnHitStatusEffect { type = StatusEffectType.Slow, duration = 2, magnitude = 1f });
        var withEffect = rule.ExecuteAttack(attacker, survivor, board, pattern);
        AssertEqual(1, withEffect.appliedEffects.Count, "状態異常が付与される");
        AssertEqual(StatusEffectType.Slow, withEffect.appliedEffects[0].type, "付与される種類");
        AssertEqual(2, withEffect.appliedEffects[0].duration, "付与ターン数");
    }

    private static BattleTurnController NewQueenController(BoardState board)
    {
        var rules = new Dictionary<PieceType, IMovementAttackRule> { { PieceType.Queen, new QueenLineRule() } };
        var patterns = new Dictionary<PieceType, PieceMovementPatternSO> { { PieceType.Queen, NewQueenPattern(3) } };
        return new BattleTurnController(board, NewProcessor(3), rules, patterns, new PawnGrowthRules());
    }

    private static void N_QueenController()
    {
        // 移動
        var board = NewBoardWithKing(20);
        board.PlacePiece(Player(PieceType.Queen, 3, 3, 16, 5));
        board.PlacePiece(Enemy(EnemyArchetype.Scout, 3, 5, 5, 2));
        var controller = NewQueenController(board);

        var movable = controller.GetMovableTiles(V(3, 3));
        AssertEqual(BattlePhase.PlayerTurn, controller.CurrentPhase, "プレイヤーターンから始まる");
        AssertTrue(movable.Contains(V(3, 4)), "上へ移動できる");
        AssertTrue(!movable.Contains(V(3, 5)), "敵のマスへは移動できない");
        AssertTrue(movable.Contains(V(6, 6)) && movable.Contains(V(0, 0)), "斜めへも移動できる");
        AssertSetEqual(new[] { V(3, 5) }, controller.GetAttackableTiles(V(3, 3)), "攻撃できるのは射線上の敵");

        AssertEqual(ActionResult.InvalidTarget, controller.ExecuteMove(V(3, 3), V(3, 5)), "敵のマスへの移動は不可");
        AssertEqual(ActionResult.InvalidTarget, controller.ExecuteMove(V(3, 3), V(4, 5)), "L字の移動は不可");
        AssertEqual(ActionResult.Success, controller.ExecuteMove(V(3, 3), V(5, 5)), "斜めに移動できる");
        AssertTrue(board.TryGetPlayerPiece(V(5, 5), out var moved) && moved.pieceType == PieceType.Queen, "クイーンが移動先にいる");
        AssertTrue(!board.TryGetPlayerPiece(V(3, 3), out _), "移動元から消える");
        AssertEqual(ActionResult.NoActionsLeft, controller.ExecuteMove(V(5, 5), V(5, 4)), "行動回数を使い切ると移動できない");
        AssertEqual(0, controller.GetMovableTiles(V(3, 3)).Count, "駒のいないマスの移動範囲は空");

        // 攻撃して、最後の敵を倒して勝利
        var board2 = NewBoardWithKing(20);
        board2.PlacePiece(Player(PieceType.Queen, 3, 3, 16, 5));
        board2.PlacePiece(Enemy(EnemyArchetype.Scout, 3, 5, 5, 2));
        var controller2 = NewQueenController(board2);

        AssertEqual(ActionResult.InvalidTarget, controller2.ExecuteAttack(V(3, 3), V(6, 3), out _), "敵のいないマスは攻撃できない");
        AssertEqual(ActionResult.Success, controller2.ExecuteAttack(V(3, 3), V(3, 5), out var outcome), "攻撃できる");
        AssertEqual(5, outcome.damage, "ダメージ＝攻撃力");
        AssertTrue(outcome.targetDefeated, "敵を倒す");
        AssertTrue(!board2.TryGetEnemyPiece(V(3, 5), out _), "倒した敵は盤面から消える");
        AssertEqual(BattlePhase.Victory, controller2.CurrentPhase, "最後の敵を倒して勝利");
        AssertEqual(1, controller2.DefeatedEnemyCount, "倒した敵は1体");

        // 倒せない攻撃では勝利にならない／攻撃後は行動できない
        var board3 = NewBoardWithKing(20);
        board3.PlacePiece(Player(PieceType.Queen, 3, 3, 16, 5));
        board3.PlacePiece(Enemy(EnemyArchetype.Scout, 3, 5, 12, 2));
        var controller3 = NewQueenController(board3);
        AssertEqual(ActionResult.Success, controller3.ExecuteAttack(V(3, 3), V(3, 5), out var outcome3), "攻撃できる");
        AssertTrue(!outcome3.targetDefeated, "倒せない");
        AssertTrue(board3.TryGetEnemyPiece(V(3, 5), out var damaged) && damaged.currentHp == 7, "敵のHPが減る");
        AssertEqual(BattlePhase.PlayerTurn, controller3.CurrentPhase, "敵が残っていれば勝利にならない");
        AssertEqual(ActionResult.NoActionsLeft, controller3.ExecuteAttack(V(3, 3), V(3, 5), out _), "行動回数を使い切ると攻撃できない");
    }

    // ---------------------------------------------------------------
    // O. コインと売却
    // ---------------------------------------------------------------

    private static void O_EconomySettings()
    {
        var s = new EconomySettings();

        // 敵の撃破で得るコイン（既定値）
        AssertEqual(10, s.GetKillCoins(EnemyArchetype.Boss), "ボスの撃破コイン");
        AssertEqual(2, s.GetKillCoins(EnemyArchetype.Scout), "スカウトの撃破コイン");
        AssertEqual(5, s.GetKillCoins(EnemyArchetype.Retreater), "逃げる敵の撃破コイン");
        AssertEqual(3, s.GetKillCoins(EnemyArchetype.Assault), "突撃兵の撃破コイン");
        AssertEqual(3, s.GetKillCoins(EnemyArchetype.Archer), "弓兵の撃破コイン");

        // 売却価格（既定値）
        AssertEqual(3, s.GetSellPrice(EquipmentRarity.Common), "Commonの売却価格");
        AssertEqual(8, s.GetSellPrice(EquipmentRarity.Rare), "Rareの売却価格");
        AssertEqual(20, s.GetSellPrice(EquipmentRarity.Epic), "Epicの売却価格");
        AssertEqual(50, s.GetSellPrice(EquipmentRarity.Legendary), "Legendaryの売却価格");

        // 階のクリアで得るコイン（既定値）
        AssertEqual(6, s.GetFloorClearCoins(1, false), "1階のクリア：5+1");
        AssertEqual(20, s.GetFloorClearCoins(5, true), "5階（ボス階）のクリア：5+5+10");
        AssertEqual(30, s.GetFloorClearCoins(15, true), "15階（ボス階）のクリア：5+15+10");
        AssertEqual(12, s.GetFloorClearCoins(7, false), "7階のクリア：5+7");

        // 負の値は0として扱う
        var negative = new EconomySettings
        {
            scoutKillCoins = -1, assaultKillCoins = -2, archerKillCoins = -3, retreaterKillCoins = -4, bossKillCoins = -5,
            sellCommon = -1, sellRare = -2, sellEpic = -3, sellLegendary = -4,
            floorClearBase = -5, floorClearPerFloor = -1, bossFloorClearBonus = -10
        };
        foreach (EnemyArchetype archetype in Enum.GetValues(typeof(EnemyArchetype)))
            AssertEqual(0, negative.GetKillCoins(archetype), $"負の値：{archetype}の撃破コインは0");
        foreach (EquipmentRarity rarity in Enum.GetValues(typeof(EquipmentRarity)))
            AssertEqual(0, negative.GetSellPrice(rarity), $"負の値：{rarity}の売却価格は0");
        AssertEqual(0, negative.GetFloorClearCoins(1, false), "負の値：階のクリアは0（通常階）");
        AssertEqual(0, negative.GetFloorClearCoins(5, true), "負の値：階のクリアは0（ボス階）");

        // 値を変えると反映される
        var custom = new EconomySettings
        {
            scoutKillCoins = 7, assaultKillCoins = 8, archerKillCoins = 9, retreaterKillCoins = 11, bossKillCoins = 40,
            sellCommon = 1, sellRare = 2, sellEpic = 4, sellLegendary = 9,
            floorClearBase = 2, floorClearPerFloor = 3, bossFloorClearBonus = 100
        };
        AssertEqual(7, custom.GetKillCoins(EnemyArchetype.Scout), "変更：スカウト");
        AssertEqual(8, custom.GetKillCoins(EnemyArchetype.Assault), "変更：突撃兵");
        AssertEqual(9, custom.GetKillCoins(EnemyArchetype.Archer), "変更：弓兵");
        AssertEqual(11, custom.GetKillCoins(EnemyArchetype.Retreater), "変更：逃げる敵");
        AssertEqual(40, custom.GetKillCoins(EnemyArchetype.Boss), "変更：ボス");
        AssertEqual(1, custom.GetSellPrice(EquipmentRarity.Common), "変更：Common");
        AssertEqual(2, custom.GetSellPrice(EquipmentRarity.Rare), "変更：Rare");
        AssertEqual(4, custom.GetSellPrice(EquipmentRarity.Epic), "変更：Epic");
        AssertEqual(9, custom.GetSellPrice(EquipmentRarity.Legendary), "変更：Legendary");
        AssertEqual(2 + 3 * 4, custom.GetFloorClearCoins(4, false), "変更：4階のクリア");
        AssertEqual(2 + 3 * 5 + 100, custom.GetFloorClearCoins(5, true), "変更：5階（ボス階）のクリア");
    }

    private static void O_RunStateCoins()
    {
        AssertEqual(0, RunState.Coins, "初期のコインは0");

        RunState.AddCoins(10);
        AssertEqual(10, RunState.Coins, "加算");
        RunState.AddCoins(-3);
        AssertEqual(7, RunState.Coins, "負の値で減る");
        RunState.AddCoins(-100);
        AssertEqual(0, RunState.Coins, "0未満にならない");
        RunState.AddCoins(0);
        AssertEqual(0, RunState.Coins, "0を加えても変わらない");

        // 消費
        RunState.AddCoins(5);
        AssertTrue(RunState.TrySpendCoins(3), "足りれば消費できる");
        AssertEqual(2, RunState.Coins, "消費で減る");
        AssertTrue(!RunState.TrySpendCoins(3), "足りなければ消費できない");
        AssertEqual(2, RunState.Coins, "失敗しても変わらない");
        AssertTrue(!RunState.TrySpendCoins(0), "0以下の額は消費できない（0）");
        AssertTrue(!RunState.TrySpendCoins(-1), "0以下の額は消費できない（負）");
        AssertEqual(2, RunState.Coins, "0以下の額で変わらない");
        AssertTrue(RunState.TrySpendCoins(2), "ちょうど全額は消費できる");
        AssertEqual(0, RunState.Coins, "全額消費で0");
        AssertTrue(!RunState.TrySpendCoins(1), "0のときは消費できない");

        // Resetで0に戻る
        RunState.AddCoins(99);
        RunState.Reset();
        AssertEqual(0, RunState.Coins, "Resetで0に戻る");
    }

    private static void O_RunStateSell()
    {
        InitDefaultRoster();
        int knight = IdOf(PieceType.Knight);

        // 所持品の物は売れる
        var a = SimpleItem("A");
        RunState.Inventory.Add(a);
        AssertTrue(RunState.TrySellItem(a, 5), "所持品の物は売れる");
        AssertTrue(!RunState.Inventory.Contains(a), "売った物は所持品から消える");
        AssertEqual(0, RunState.Inventory.Items.Count, "所持品が空になる");
        AssertEqual(5, RunState.Coins, "価格分コインが増える");

        // 同じ物は2回売れない
        AssertTrue(!RunState.TrySellItem(a, 5), "同じ物は2回売れない");
        AssertEqual(5, RunState.Coins, "2回目でコインは増えない");

        // 所持品にない物・null・負の価格は失敗して変化なし
        var notOwned = SimpleItem("所持していない");
        AssertTrue(!RunState.TrySellItem(notOwned, 5), "所持品にない物は売れない");
        AssertTrue(!RunState.TrySellItem(null, 5), "nullは売れない");
        var b = SimpleItem("B");
        RunState.Inventory.Add(b);
        AssertTrue(!RunState.TrySellItem(b, -1), "負の価格は失敗する");
        AssertTrue(RunState.Inventory.Contains(b), "負の価格で所持品は変わらない");
        AssertEqual(1, RunState.Inventory.Items.Count, "所持品の数も変わらない");
        AssertEqual(5, RunState.Coins, "失敗でコインは変わらない");

        // 装備中の物は売れない。外して所持品に戻せば売れる
        AssertTrue(RunState.TryEquip(knight, 0, b), "装備する");
        AssertTrue(!RunState.TrySellItem(b, 3), "装備中の物は売れない");
        AssertTrue(ReferenceEquals(RunState.GetEquipped(knight)[0], b), "失敗しても装備したまま");
        AssertEqual(5, RunState.Coins, "装備中の売却失敗でコインは変わらない");
        AssertTrue(RunState.Unequip(knight, 0), "装備を外す");
        AssertTrue(RunState.TrySellItem(b, 3), "外して所持品に戻せば売れる");
        AssertEqual(8, RunState.Coins, "価格分コインが増える");
        AssertEqual(0, RunState.Inventory.Items.Count, "所持品が空になる");

        // 価格0でも売れる（物は消え、コインは変わらない）
        var c = SimpleItem("C");
        RunState.Inventory.Add(c);
        AssertTrue(RunState.TrySellItem(c, 0), "価格0でも売れる");
        AssertEqual(8, RunState.Coins, "価格0でコインは変わらない");
        AssertTrue(!RunState.Inventory.Contains(c), "価格0でも所持品から消える");
    }

    private static BoardState NewCoinBoard()
    {
        var board = NewBoardWithKing(20);
        board.PlacePiece(Player(PieceType.Rook, 3, 3, 10, 3));
        return board;
    }

    private static void O_ControllerCoins()
    {
        var settings = new EconomySettings();

        // 種類ごとの値だけ増える
        var expectedByArchetype = new[]
        {
            (EnemyArchetype.Boss, 10), (EnemyArchetype.Scout, 2), (EnemyArchetype.Retreater, 5),
            (EnemyArchetype.Assault, 3), (EnemyArchetype.Archer, 3)
        };
        foreach (var (archetype, expected) in expectedByArchetype)
        {
            var board = NewCoinBoard();
            board.PlacePiece(Enemy(archetype, 3, 5, 3, 2));
            var controller = NewController(board, 3, null);
            controller.CoinReward = a => settings.GetKillCoins(a);
            AssertEqual(0, controller.CoinsEarned, $"{archetype}：開始時は0");

            AssertEqual(ActionResult.Success, controller.ExecuteAttack(V(3, 3), V(3, 5), out var outcome), $"{archetype}：攻撃が成功する");
            AssertTrue(outcome.targetDefeated, $"{archetype}：倒す");
            AssertEqual(expected, controller.CoinsEarned, $"{archetype}：撃破で得るコイン");
        }

        // CoinRewardがnullなら0のまま
        var nullBoard = NewCoinBoard();
        nullBoard.PlacePiece(Enemy(EnemyArchetype.Boss, 3, 5, 3, 2));
        var nullController = NewController(nullBoard, 3, null);
        AssertTrue(nullController.CoinReward == null, "CoinRewardは初期はnull");
        nullController.ExecuteAttack(V(3, 3), V(3, 5), out var nullOutcome);
        AssertTrue(nullOutcome.targetDefeated, "nullでも倒せる");
        AssertEqual(0, nullController.CoinsEarned, "CoinRewardがnullなら0のまま");

        // 負の値を返しても減らない（0として扱う）
        var negBoard = NewCoinBoard();
        negBoard.PlacePiece(Enemy(EnemyArchetype.Scout, 3, 5, 3, 2));
        var negController = NewController(negBoard, 3, null);
        negController.CoinReward = a => -5;
        negController.ExecuteAttack(V(3, 3), V(3, 5), out _);
        AssertEqual(0, negController.CoinsEarned, "負の報酬は0として扱う");

        // 倒していない攻撃（ダメージのみ）では増えない
        var hitBoard = NewCoinBoard();
        hitBoard.PlacePiece(Enemy(EnemyArchetype.Scout, 3, 5, 10, 2));
        var hitController = NewController(hitBoard, 3, null);
        hitController.CoinReward = a => settings.GetKillCoins(a);
        hitController.ExecuteAttack(V(3, 3), V(3, 5), out var hitOutcome);
        AssertTrue(!hitOutcome.targetDefeated, "倒していない");
        AssertEqual(0, hitController.CoinsEarned, "倒していない攻撃ではコインが増えない");

        // 複数の撃破で積み上がる
        var multiBoard = NewBoardWithKing(20);
        multiBoard.PlacePiece(Player(PieceType.Rook, 3, 3, 10, 3));
        multiBoard.PlacePiece(Player(PieceType.Rook, 6, 3, 10, 3));
        multiBoard.PlacePiece(Enemy(EnemyArchetype.Scout, 3, 5, 3, 2));
        multiBoard.PlacePiece(Enemy(EnemyArchetype.Archer, 6, 5, 3, 2));
        multiBoard.PlacePiece(Enemy(EnemyArchetype.Boss, 0, 7, 30, 2));
        var multi = NewController(multiBoard, 3, null);
        multi.CoinReward = a => settings.GetKillCoins(a);
        multi.ExecuteAttack(V(3, 3), V(3, 5), out _);
        AssertEqual(2, multi.CoinsEarned, "1体目：スカウト+2");
        multi.ExecuteAttack(V(6, 3), V(6, 5), out _);
        AssertEqual(5, multi.CoinsEarned, "2体目：弓兵+3で累計5");

        // 増援（ReinforcementSchedulerで出現させた敵）を倒したときも同じ
        var board2 = NewBoardWithKing(20);
        board2.PlacePiece(Player(PieceType.Rook, 3, 3, 10, 3));
        for (int x = 0; x < 8; x++)
        {
            if (x == 3) continue;
            board2.PlacePiece(Player(PieceType.Knight, x, 7, 10, 3));
        }
        board2.PlacePiece(Enemy(EnemyArchetype.Scout, 3, 2, 3, 2));
        var waves = new List<ReinforcementWave>
        {
            new ReinforcementWave(1, new List<ReinforcementEntry> { new ReinforcementEntry(EnemyArchetype.Archer, 3, 2, 0) })
        };
        var scheduler = new ReinforcementScheduler(waves, 8, 8, 5, 1);
        var reinforced = NewController(board2, 3, scheduler);
        reinforced.CoinReward = a => settings.GetKillCoins(a);

        reinforced.EndPlayerTurn();
        AssertEqual(1, reinforced.LastSpawnedReinforcements.Count, "増援が出現する");
        AssertEqual(V(3, 7), reinforced.LastSpawnedReinforcements[0].position, "増援は(3,7)に出現する");
        AssertEqual(0, reinforced.CoinsEarned, "出現しただけではコインは増えない");

        AssertEqual(ActionResult.Success, reinforced.ExecuteAttack(V(3, 3), V(3, 7), out var reinforcedOutcome), "増援への攻撃が成功する");
        AssertTrue(reinforcedOutcome.targetDefeated, "増援を倒す");
        AssertEqual(3, reinforced.CoinsEarned, "増援（弓兵）の撃破で得るコイン");
        AssertEqual(BattlePhase.PlayerTurn, reinforced.CurrentPhase, "初期の敵が残っているので勝利ではない");
    }

    // ---------------------------------------------------------------
    // P. 出撃枠
    // ---------------------------------------------------------------

    private static void InitFullRoster()
    {
        RunState.InitializeRoster(new[]
        {
            PieceType.Queen, PieceType.Knight, PieceType.Rook, PieceType.Bishop, PieceType.Pawn
        });
    }

    private static bool IsDeployedType(PieceType type)
    {
        RunState.TryGetRosterPiece(IdOf(type), out var piece);
        return piece.isDeployed;
    }

    private static void P_DeploymentInit()
    {
        InitFullRoster();
        AssertTrue(!RunState.DeploymentInitialized, "初期は未初期化");
        AssertEqual(0, RunState.DeploymentSlots, "初期の枠は0");
        AssertEqual(0, RunState.DeployedCount, "初期は出撃なし");
        foreach (var piece in RunState.Roster) AssertTrue(!piece.isDeployed, "名簿の駒の既定は控え");

        RunState.InitializeDeployment(3);
        AssertTrue(RunState.DeploymentInitialized, "初期化済みになる");
        AssertEqual(3, RunState.DeploymentSlots, "枠は3");
        AssertEqual(3, RunState.DeployedCount, "出撃は3体");
        AssertEqual(5, RunState.LivingCount, "生存は5体");
        AssertTrue(IsDeployedType(PieceType.Queen), "クイーンは出撃");
        AssertTrue(IsDeployedType(PieceType.Knight), "ナイトは出撃");
        AssertTrue(IsDeployedType(PieceType.Rook), "ルークは出撃");
        AssertTrue(!IsDeployedType(PieceType.Bishop), "ビショップは控え");
        AssertTrue(!IsDeployedType(PieceType.Pawn), "ポーンは控え");

        // 範囲外の枠は1〜8に丸まる
        RunState.InitializeDeployment(0);
        AssertEqual(1, RunState.DeploymentSlots, "0は1に丸まる");
        AssertEqual(1, RunState.DeployedCount, "枠1なら出撃は1体");
        RunState.InitializeDeployment(-5);
        AssertEqual(1, RunState.DeploymentSlots, "負は1に丸まる");
        RunState.InitializeDeployment(9);
        AssertEqual(RunState.MaxDeploymentSlots, RunState.DeploymentSlots, "9は上限に丸まる");
        AssertEqual(8, RunState.DeploymentSlots, "上限は8");
        AssertEqual(5, RunState.DeployedCount, "枠が名簿より多ければ全員が出撃");

        // 再度の初期化で、前の出撃状態は残らない
        RunState.InitializeDeployment(2);
        AssertEqual(2, RunState.DeployedCount, "再初期化で出撃は2体");
        AssertTrue(!IsDeployedType(PieceType.Rook), "再初期化でルークは控え");

        // 死亡中の駒は出撃にならず、次の生存している駒が埋める
        RunState.Reset();
        InitFullRoster();
        RunState.MarkPieceDead(IdOf(PieceType.Queen));
        RunState.InitializeDeployment(3);
        AssertTrue(!IsDeployedType(PieceType.Queen), "死亡中のクイーンは出撃でない");
        AssertTrue(IsDeployedType(PieceType.Knight), "ナイトが出撃");
        AssertTrue(IsDeployedType(PieceType.Rook), "ルークが出撃");
        AssertTrue(IsDeployedType(PieceType.Bishop), "ビショップが出撃（死亡中の分を埋める）");
        AssertTrue(!IsDeployedType(PieceType.Pawn), "ポーンは控え");
        AssertEqual(3, RunState.DeployedCount, "出撃は3体");
        AssertEqual(4, RunState.LivingCount, "生存は4体");

        // 枠が名簿の数より多いとき：全員が出撃
        RunState.Reset();
        RunState.InitializeRoster(new[] { PieceType.Queen, PieceType.Knight, PieceType.Rook });
        RunState.InitializeDeployment(8);
        AssertEqual(3, RunState.DeployedCount, "3体とも出撃");
        foreach (var piece in RunState.Roster) AssertTrue(piece.isDeployed, "全員が出撃");
    }

    private static void P_TrySetDeployed()
    {
        InitFullRoster();
        RunState.InitializeDeployment(3);
        int queen = IdOf(PieceType.Queen);
        int knight = IdOf(PieceType.Knight);
        int rook = IdOf(PieceType.Rook);
        int bishop = IdOf(PieceType.Bishop);
        int pawn = IdOf(PieceType.Pawn);

        // 枠がいっぱいのとき、控えを出撃にすると失敗
        AssertTrue(!RunState.TrySetDeployed(bishop, true), "枠がいっぱいなら出撃にできない");
        AssertTrue(!RunState.IsDeployed(bishop), "失敗して変化なし");
        AssertEqual(3, RunState.DeployedCount, "出撃は3体のまま");

        // 出撃を控えにして、空いた枠に別の駒を出撃にできる
        AssertTrue(RunState.TrySetDeployed(knight, false), "出撃中のナイトを控えにできる");
        AssertTrue(!RunState.IsDeployed(knight), "ナイトは控え");
        AssertEqual(2, RunState.DeployedCount, "出撃は2体");
        AssertTrue(RunState.TrySetDeployed(bishop, true), "空いた枠にビショップを出撃にできる");
        AssertTrue(RunState.IsDeployed(bishop), "ビショップは出撃");
        AssertEqual(3, RunState.DeployedCount, "出撃は3体");

        // 既に出撃中を出撃にする・控えを控えにするのは失敗
        AssertTrue(!RunState.TrySetDeployed(queen, true), "既に出撃中の駒を出撃にするのは失敗");
        AssertTrue(!RunState.TrySetDeployed(pawn, false), "控えの駒を控えにするのは失敗");
        AssertTrue(!RunState.TrySetDeployed(knight, false), "控えのナイトを控えにするのは失敗");
        AssertEqual(3, RunState.DeployedCount, "失敗で出撃数は変わらない");

        // 最後の1体は控えにできない
        RunState.InitializeDeployment(2);
        AssertEqual(2, RunState.DeployedCount, "前提：出撃は2体");
        AssertTrue(RunState.TrySetDeployed(queen, false), "2体のとき1体は控えにできる");
        AssertEqual(1, RunState.DeployedCount, "出撃は1体");
        AssertTrue(!RunState.TrySetDeployed(knight, false), "最後の1体は控えにできない");
        AssertTrue(RunState.IsDeployed(knight), "最後の1体は出撃のまま");
        AssertEqual(1, RunState.DeployedCount, "出撃は1体のまま");

        RunState.InitializeDeployment(1);
        AssertTrue(!RunState.TrySetDeployed(queen, false), "枠1：最後の1体は控えにできない");

        // 死亡中の駒は出撃にできない（枠に空きがあっても）
        RunState.InitializeDeployment(3);
        RunState.MarkPieceDead(pawn);
        RunState.TrySetDeployed(rook, false);
        AssertTrue(RunState.DeployedCount < RunState.DeploymentSlots, "前提：枠に空きがある");
        AssertTrue(!RunState.TrySetDeployed(pawn, true), "死亡中の駒は出撃にできない");
        AssertTrue(!RunState.IsDeployed(pawn), "死亡中の駒は出撃でない");

        // 名簿にないID
        AssertTrue(!RunState.TrySetDeployed(UnknownRosterId, true), "名簿にないIDは出撃にできない");
        AssertTrue(!RunState.TrySetDeployed(UnknownRosterId, false), "名簿にないIDは控えにできない");
        AssertTrue(!RunState.IsDeployed(UnknownRosterId), "名簿にないIDは出撃でない");
    }

    private static void P_DeploymentDeathRevive()
    {
        InitFullRoster();
        RunState.InitializeDeployment(3);
        int knight = IdOf(PieceType.Knight);
        int bishop = IdOf(PieceType.Bishop);

        // 死亡で出撃が外れる
        RunState.MarkPieceDead(knight);
        AssertTrue(RunState.IsPieceDead(knight), "ナイトは墓地");
        AssertTrue(!RunState.IsDeployed(knight), "墓地のナイトは出撃でない");
        RunState.TryGetRosterPiece(knight, out var knightPiece);
        AssertTrue(!knightPiece.isDeployed, "isDeployedがfalseになる");
        AssertEqual(2, RunState.DeployedCount, "出撃が1体減る");
        AssertEqual(4, RunState.LivingCount, "生存も1体減る");

        // 空きがある状態で蘇生すると出撃になる
        var sacrifice1 = SimpleItem("A");
        RunState.Inventory.Add(sacrifice1);
        AssertTrue(RunState.TryRevive(knight, sacrifice1), "蘇生できる");
        AssertTrue(!RunState.IsPieceDead(knight), "蘇生した");
        AssertTrue(RunState.IsDeployed(knight), "空きがあれば出撃になる");
        AssertEqual(3, RunState.DeployedCount, "出撃は3体");

        // 空きがない状態で蘇生すると控えのまま（蘇生はされている）
        RunState.MarkPieceDead(knight);
        AssertTrue(RunState.TrySetDeployed(bishop, true), "空いた枠にビショップを出撃にする");
        AssertEqual(3, RunState.DeployedCount, "出撃は3体（枠いっぱい）");

        var sacrifice2 = SimpleItem("B");
        RunState.Inventory.Add(sacrifice2);
        AssertTrue(RunState.TryRevive(knight, sacrifice2), "枠がいっぱいでも蘇生できる");
        AssertTrue(!RunState.IsPieceDead(knight), "蘇生はされている");
        AssertTrue(!RunState.IsDeployed(knight), "枠がいっぱいなら控えのまま");
        RunState.TryGetRosterPiece(knight, out knightPiece);
        AssertTrue(!knightPiece.isDeployed, "isDeployedはfalse");
        AssertEqual(3, RunState.DeployedCount, "出撃は3体のまま");
        AssertEqual(5, RunState.LivingCount, "生存は5体");
    }

    private static void P_DeploymentSlots()
    {
        RunState.InitializeRoster(new[] { PieceType.Queen, PieceType.Knight });
        RunState.InitializeDeployment(1);
        int knight = IdOf(PieceType.Knight);
        AssertEqual(1, RunState.DeployedCount, "前提：出撃は1体");
        AssertTrue(!RunState.IsDeployed(knight), "前提：ナイトは控え");

        // 枠が増えても、控えの駒は自動で出撃にならない
        RunState.AddDeploymentSlots(1);
        AssertEqual(2, RunState.DeploymentSlots, "枠が1増える");
        AssertTrue(!RunState.IsDeployed(knight), "枠が増えても控えの駒は自動で出撃にならない");
        AssertEqual(1, RunState.DeployedCount, "出撃は1体のまま");

        // 0・負は無視
        RunState.AddDeploymentSlots(0);
        AssertEqual(2, RunState.DeploymentSlots, "0は無視");
        RunState.AddDeploymentSlots(-3);
        AssertEqual(2, RunState.DeploymentSlots, "負は無視");

        // AddToRoster：空きがあれば出撃、なければ控え
        var pawn = RunState.AddToRoster(PieceType.Pawn);
        AssertTrue(pawn != null && pawn.isDeployed, "空きがあれば出撃");
        AssertEqual(2, RunState.DeployedCount, "出撃は2体");
        var rook = RunState.AddToRoster(PieceType.Rook);
        AssertTrue(rook != null && !rook.isDeployed, "空きがなければ控え");
        AssertEqual(2, RunState.DeployedCount, "出撃は2体のまま");
        AssertEqual(4, RunState.LivingCount, "生存は4体");

        // 上限
        RunState.AddDeploymentSlots(100);
        AssertEqual(RunState.MaxDeploymentSlots, RunState.DeploymentSlots, "上限はMaxDeploymentSlots");
        RunState.AddDeploymentSlots(1);
        AssertEqual(RunState.MaxDeploymentSlots, RunState.DeploymentSlots, "上限を超えない");

        // 未初期化のときのAddToRosterは控え（既定）
        RunState.Reset();
        RunState.InitializeRoster(new[] { PieceType.Queen });
        AssertTrue(!RunState.DeploymentInitialized, "前提：出撃枠は未初期化");
        var added = RunState.AddToRoster(PieceType.Knight);
        AssertTrue(added != null && !added.isDeployed, "未初期化のAddToRosterは控え");
        AssertEqual(0, RunState.DeployedCount, "出撃は0体");

        // InitializeRosterで作り直しても、DeploymentInitializedはfalseに戻らない（isDeployedは全て控え）
        RunState.InitializeDeployment(2);
        RunState.InitializeRoster(new[] { PieceType.Queen, PieceType.Knight });
        AssertTrue(RunState.DeploymentInitialized, "InitializeRosterで出撃枠の初期化済みは戻らない");
        AssertEqual(2, RunState.DeploymentSlots, "枠も保持される");
        AssertEqual(0, RunState.DeployedCount, "作り直した名簿は全て控え");
    }

    private static void P_CanStartBattle()
    {
        // 生存している駒が0体：true
        AssertEqual(0, RunState.LivingCount, "前提：名簿は空");
        AssertTrue(RunState.CanStartBattle, "生存している駒が0体ならtrue");

        // 出撃が0体で、生存している駒がいる：false
        RunState.InitializeRoster(new[] { PieceType.Queen, PieceType.Knight });
        AssertEqual(0, RunState.DeployedCount, "前提：出撃は0体");
        AssertEqual(2, RunState.LivingCount, "前提：生存は2体");
        AssertTrue(!RunState.CanStartBattle, "出撃が0体で生存している駒がいればfalse");

        // 出撃中が1体以上：true
        RunState.InitializeDeployment(1);
        AssertTrue(RunState.CanStartBattle, "出撃中が1体以上ならtrue");

        // 出撃中の駒が倒れて、控えの生存している駒だけが残る：false
        int queen = IdOf(PieceType.Queen);
        int knight = IdOf(PieceType.Knight);
        RunState.MarkPieceDead(queen);
        AssertEqual(0, RunState.DeployedCount, "出撃は0体");
        AssertEqual(1, RunState.LivingCount, "生存は1体");
        AssertTrue(!RunState.CanStartBattle, "控えだけが生存していればfalse");

        // 控えを出撃にすればtrue
        AssertTrue(RunState.TrySetDeployed(knight, true), "控えのナイトを出撃にする");
        AssertTrue(RunState.CanStartBattle, "出撃にすればtrue");

        // 全滅：true
        RunState.MarkPieceDead(knight);
        AssertEqual(0, RunState.LivingCount, "生存は0体");
        AssertTrue(RunState.CanStartBattle, "生存している駒が0体ならtrue");
    }

    private static void P_DeploymentReset()
    {
        InitFullRoster();
        RunState.InitializeDeployment(5);
        AssertEqual(5, RunState.DeploymentSlots, "前提：枠は5");
        AssertTrue(RunState.DeploymentInitialized, "前提：初期化済み");

        RunState.Reset();
        AssertEqual(0, RunState.DeploymentSlots, "Resetで枠は0");
        AssertTrue(!RunState.DeploymentInitialized, "Resetで未初期化に戻る");
        AssertEqual(0, RunState.DeployedCount, "Resetで出撃は0体");
        AssertEqual(0, RunState.Roster.Count, "Resetで名簿は空");
    }

    // ---------------------------------------------------------------
    // Q. 市場
    // ---------------------------------------------------------------

    private static string DescribeMarket(MarketState market)
    {
        var sb = new System.Text.StringBuilder();
        foreach (var offer in market.offers)
        {
            sb.Append(offer.kind).Append('|').Append(offer.price).Append('|');
            if (offer.kind == MarketOfferKind.Piece) sb.Append(offer.pieceType);
            if (offer.item != null)
            {
                sb.Append(offer.item.itemName).Append('|').Append(offer.item.rarity);
                foreach (var bonus in offer.item.bonuses)
                    sb.Append('|').Append(bonus.statType).Append(':').Append(bonus.value);
            }
            sb.Append(';');
        }
        return sb.ToString();
    }

    private static void Q_MarketSettings()
    {
        var s = new MarketSettings();

        AssertEqual(50, s.GetPiecePrice(PieceType.Knight), "ナイトの価格");
        AssertEqual(80, s.GetPiecePrice(PieceType.Rook), "ルークの価格");
        AssertEqual(50, s.GetPiecePrice(PieceType.Bishop), "ビショップの価格");
        AssertEqual(30, s.GetPiecePrice(PieceType.Pawn), "ポーンの価格");
        AssertEqual(150, s.GetPiecePrice(PieceType.Queen), "クイーンの価格");

        AssertEqual(3, s.GetPieceWeight(PieceType.Knight), "ナイトの重み");
        AssertEqual(2, s.GetPieceWeight(PieceType.Rook), "ルークの重み");
        AssertEqual(3, s.GetPieceWeight(PieceType.Bishop), "ビショップの重み");
        AssertEqual(3, s.GetPieceWeight(PieceType.Pawn), "ポーンの重み");
        AssertEqual(1, s.GetPieceWeight(PieceType.Queen), "クイーンの重み");

        AssertEqual(8, s.GetEquipmentPrice(EquipmentRarity.Common), "Commonの購入価格");
        AssertEqual(20, s.GetEquipmentPrice(EquipmentRarity.Rare), "Rareの購入価格");
        AssertEqual(50, s.GetEquipmentPrice(EquipmentRarity.Epic), "Epicの購入価格");
        AssertEqual(120, s.GetEquipmentPrice(EquipmentRarity.Legendary), "Legendaryの購入価格");

        AssertEqual(10, s.GetRerollCost(0), "入れ替え0回のコスト");
        AssertEqual(20, s.GetRerollCost(1), "入れ替え1回のコスト");
        AssertEqual(40, s.GetRerollCost(3), "入れ替え3回のコスト");

        AssertEqual(3, s.GetPieceOfferCount(), "駒の数の既定");
        AssertEqual(4, s.GetEquipmentOfferCount(), "装備の数の既定");
        AssertEqual(2, s.GetEquipmentQualityTier(), "品質Tierの既定");

        // 対象外の駒種は価格0・重み0
        foreach (var type in new[] { PieceType.King, PieceType.Paladin, PieceType.EliteCavalier })
        {
            AssertEqual(0, s.GetPiecePrice(type), $"{type}の価格は0");
            AssertEqual(0, s.GetPieceWeight(type), $"{type}の重みは0");
        }

        // 負の値は0
        var negative = new MarketSettings
        {
            priceKnight = -1, priceRook = -2, priceBishop = -3, pricePawn = -4, priceQueen = -5,
            weightKnight = -1, weightRook = -2, weightBishop = -3, weightPawn = -4, weightQueen = -5,
            buyCommon = -1, buyRare = -2, buyEpic = -3, buyLegendary = -4,
            rerollBaseCost = -5, rerollCostStep = -10
        };
        foreach (var type in new[] { PieceType.Knight, PieceType.Rook, PieceType.Bishop, PieceType.Pawn, PieceType.Queen })
        {
            AssertEqual(0, negative.GetPiecePrice(type), $"負の値：{type}の価格は0");
            AssertEqual(0, negative.GetPieceWeight(type), $"負の値：{type}の重みは0");
        }
        foreach (EquipmentRarity rarity in Enum.GetValues(typeof(EquipmentRarity)))
            AssertEqual(0, negative.GetEquipmentPrice(rarity), $"負の値：{rarity}の購入価格は0");
        AssertEqual(0, negative.GetRerollCost(0), "負の値：入れ替えコスト0回");
        AssertEqual(0, negative.GetRerollCost(2), "負の値：入れ替えコスト2回");

        // 数の丸め
        var big = new MarketSettings { pieceOfferCount = 99, equipmentOfferCount = 99, equipmentQualityTier = 9 };
        AssertEqual(5, big.GetPieceOfferCount(), "駒の数の上限は5");
        AssertEqual(8, big.GetEquipmentOfferCount(), "装備の数の上限は8");
        AssertEqual(3, big.GetEquipmentQualityTier(), "品質Tierの上限は3");
        var small = new MarketSettings { pieceOfferCount = -1, equipmentOfferCount = -1, equipmentQualityTier = 0 };
        AssertEqual(0, small.GetPieceOfferCount(), "駒の数の下限は0");
        AssertEqual(0, small.GetEquipmentOfferCount(), "装備の数の下限は0");
        AssertEqual(1, small.GetEquipmentQualityTier(), "品質Tierの下限は1");
    }

    private static void Q_MarketGenerator()
    {
        var s = new MarketSettings();
        var allowed = new HashSet<PieceType>
        {
            PieceType.Knight, PieceType.Rook, PieceType.Bishop, PieceType.Pawn, PieceType.Queen
        };

        var market = MarketGenerator.Generate(s, 3, 12345, 0);
        AssertEqual(3, market.floor, "floor");
        AssertEqual(0, market.rerollCount, "rerollCount");
        AssertEqual(7, market.offers.Count, "駒3体＋装備4個");

        var seenTypes = new HashSet<PieceType>();
        for (int i = 0; i < 3; i++)
        {
            var offer = market.offers[i];
            AssertEqual(MarketOfferKind.Piece, offer.kind, $"{i}番目は駒");
            AssertTrue(allowed.Contains(offer.pieceType), "対象の駒種");
            AssertTrue(seenTypes.Add(offer.pieceType), "駒の種類が重ならない");
            AssertEqual(s.GetPiecePrice(offer.pieceType), offer.price, "駒の価格");
            AssertTrue(!offer.sold, "最初は売り切れでない");
            AssertTrue(offer.item == null, "駒にitemはない");
        }
        for (int i = 3; i < 7; i++)
        {
            var offer = market.offers[i];
            AssertEqual(MarketOfferKind.Equipment, offer.kind, $"{i}番目は装備");
            AssertTrue(offer.item != null, "装備のitem");
            AssertEqual(s.GetEquipmentPrice(offer.item.rarity), offer.price, "装備の価格はレアリティで決まる");
            AssertTrue(!offer.sold, "最初は売り切れでない");
        }

        // 同じ引数なら同じ品揃え
        string first = DescribeMarket(market);
        AssertEqual(first, DescribeMarket(MarketGenerator.Generate(s, 3, 12345, 0)), "同じ引数で同じ品揃え");
        // 他の乱数の消費があっても変わらない
        UnityEngine.Random.InitState(99);
        UnityEngine.Random.value.ToString();
        AssertEqual(first, DescribeMarket(MarketGenerator.Generate(s, 3, 12345, 0)), "乱数の状態に左右されない");

        // 引数を変えると変わる
        bool floorDiffers = false, seedDiffers = false, rerollDiffers = false;
        for (int k = 1; k <= 12; k++)
        {
            if (k != 3 && DescribeMarket(MarketGenerator.Generate(s, k, 12345, 0)) != first) floorDiffers = true;
            if (k != 12345 && DescribeMarket(MarketGenerator.Generate(s, 3, 1000 + k, 0)) != first) seedDiffers = true;
            if (DescribeMarket(MarketGenerator.Generate(s, 3, 12345, k)) != first) rerollDiffers = true;
        }
        AssertTrue(floorDiffers, "floorを変えると品揃えが変わる");
        AssertTrue(seedDiffers, "seedを変えると品揃えが変わる");
        AssertTrue(rerollDiffers, "rerollCountを変えると品揃えが変わる");

        // 重みが0の種類は出ない
        var noKnightRook = new MarketSettings { weightKnight = 0, weightRook = 0 };
        for (int seed = 1; seed <= 50; seed++)
        {
            var m = MarketGenerator.Generate(noKnightRook, 1, seed, 0);
            int pieces = 0;
            foreach (var offer in m.offers)
            {
                if (offer.kind != MarketOfferKind.Piece) continue;
                pieces++;
                AssertTrue(offer.pieceType != PieceType.Knight && offer.pieceType != PieceType.Rook, "重み0の種類は出ない");
            }
            AssertEqual(3, pieces, "残りの3種から3体");
        }

        // 選べる種類が足りないときは、選べる分だけ
        var few = new MarketSettings
        {
            pieceOfferCount = 5, weightKnight = 0, weightRook = 0, weightBishop = 0, weightPawn = 1, weightQueen = 1
        };
        var fewMarket = MarketGenerator.Generate(few, 1, 5, 0);
        int fewPieces = 0;
        foreach (var offer in fewMarket.offers) if (offer.kind == MarketOfferKind.Piece) fewPieces++;
        AssertEqual(2, fewPieces, "選べる2種だけ");
        AssertEqual(6, fewMarket.offers.Count, "駒2体＋装備4個");

        // 数の設定
        var counts = new MarketSettings { pieceOfferCount = 0, equipmentOfferCount = 2 };
        AssertEqual(2, MarketGenerator.Generate(counts, 1, 1, 0).offers.Count, "駒0・装備2");

        // UnityEngine.Randomの状態が生成の前後で変わらない
        UnityEngine.Random.InitState(777);
        var saved = UnityEngine.Random.state;
        float expected = UnityEngine.Random.value;
        UnityEngine.Random.state = saved;
        MarketGenerator.Generate(s, 4, 321, 2);
        float actual = UnityEngine.Random.value;
        AssertApprox(expected, actual, "生成の前後でUnityEngine.Randomの状態が変わらない");
    }

    private static void Q_MarketServiceBuy()
    {
        var s = new MarketSettings();
        const int runSeed = 777;

        RunState.InitializeRoster(new[] { PieceType.Queen });
        RunState.InitializeDeployment(2);
        RunState.AddCoins(1000);

        var stock = MarketService.EnsureStock(s, 1, runSeed);
        AssertTrue(stock != null && ReferenceEquals(stock, RunState.Market), "EnsureStockで品揃えが保存される");
        AssertTrue(ReferenceEquals(stock, MarketService.EnsureStock(s, 1, runSeed)), "同じ階では同じものを返す");
        var other = MarketService.EnsureStock(s, 2, runSeed);
        AssertTrue(!ReferenceEquals(stock, other), "別の階では作り直される");
        AssertEqual(2, other.floor, "別の階のfloor");
        AssertTrue(ReferenceEquals(other, RunState.Market), "作り直した品揃えが保存される");

        stock = MarketService.EnsureStock(s, 1, runSeed);
        AssertEqual(1, stock.floor, "1階に戻す");

        // 駒の購入（出撃枠に空きがあれば出撃）
        var offer0 = stock.offers[0];
        int coins = RunState.Coins;
        AssertEqual(MarketBuyResult.Success, MarketService.TryBuy(0), "駒を購入できる");
        AssertEqual(coins - offer0.price, RunState.Coins, "コインが減る");
        AssertEqual(2, RunState.Roster.Count, "名簿に加わる");
        var added = RunState.Roster[1];
        AssertEqual(offer0.pieceType, added.type, "購入した種類");
        AssertTrue(added.isDeployed, "出撃枠に空きがあれば出撃");
        AssertTrue(offer0.sold, "売り切れになる");

        // 枠がいっぱいなら控え
        var offer1 = stock.offers[1];
        AssertEqual(MarketBuyResult.Success, MarketService.TryBuy(1), "2体目を購入できる");
        AssertTrue(!RunState.Roster[2].isDeployed, "枠がいっぱいなら控え");
        AssertEqual(offer1.pieceType, RunState.Roster[2].type, "2体目の種類");

        // sold後の再購入
        coins = RunState.Coins;
        AssertEqual(MarketBuyResult.AlreadySold, MarketService.TryBuy(0), "売り切れはAlreadySold");
        AssertEqual(coins, RunState.Coins, "コインは変わらない");
        AssertEqual(3, RunState.Roster.Count, "名簿は変わらない");

        // 装備の購入
        var equipOffer = stock.offers[3];
        AssertEqual(MarketOfferKind.Equipment, equipOffer.kind, "前提：3番目は装備");
        int inventoryBefore = RunState.Inventory.Items.Count;
        coins = RunState.Coins;
        AssertEqual(MarketBuyResult.Success, MarketService.TryBuy(3), "装備を購入できる");
        AssertEqual(coins - equipOffer.price, RunState.Coins, "装備の分コインが減る");
        AssertEqual(inventoryBefore + 1, RunState.Inventory.Items.Count, "所持品に入る");
        AssertTrue(RunState.Inventory.Contains(equipOffer.item), "買った装備が所持品にある");

        // コイン不足
        RunState.AddCoins(-RunState.Coins);
        var poor = stock.offers[4];
        inventoryBefore = RunState.Inventory.Items.Count;
        AssertEqual(MarketBuyResult.NotEnoughCoins, MarketService.TryBuy(4), "コイン不足");
        AssertEqual(0, RunState.Coins, "コインは変わらない");
        AssertTrue(!poor.sold, "売り切れにならない");
        AssertEqual(inventoryBefore, RunState.Inventory.Items.Count, "所持品は変わらない");

        // 範囲外・Marketがnull
        AssertEqual(MarketBuyResult.InvalidOffer, MarketService.TryBuy(-1), "負の番号はInvalidOffer");
        AssertEqual(MarketBuyResult.InvalidOffer, MarketService.TryBuy(100), "範囲外はInvalidOffer");
        RunState.Reset();
        AssertTrue(RunState.Market == null, "Resetでnull");
        AssertEqual(MarketBuyResult.InvalidOffer, MarketService.TryBuy(0), "Marketがnullの場合はInvalidOffer");

        // 名簿が上限：駒はRosterFull（コインは減らない）、装備は買える
        var types = new List<PieceType>();
        for (int i = 0; i < RunState.MaxRosterSize; i++) types.Add(PieceType.Pawn);
        RunState.InitializeRoster(types);
        RunState.InitializeDeployment(3);
        RunState.AddCoins(1000);
        var fullStock = MarketService.EnsureStock(s, 1, runSeed);
        coins = RunState.Coins;
        AssertEqual(MarketBuyResult.RosterFull, MarketService.TryBuy(0), "名簿が上限ならRosterFull");
        AssertEqual(coins, RunState.Coins, "RosterFullではコインは減らない");
        AssertEqual(RunState.MaxRosterSize, RunState.Roster.Count, "名簿は増えない");
        AssertTrue(!fullStock.offers[0].sold, "売り切れにならない");
        AssertEqual(MarketBuyResult.Success, MarketService.TryBuy(3), "名簿が上限でも装備は買える");
    }

    private static void Q_MarketServiceReroll()
    {
        var s = new MarketSettings();
        const int runSeed = 777;

        // Marketがnull
        AssertTrue(!MarketService.TryReroll(s, runSeed), "Marketがnullなら失敗");
        AssertEqual(10, MarketService.GetRerollCost(s), "Marketがnullのコスト");

        RunState.InitializeRoster(new[] { PieceType.Queen });
        RunState.InitializeDeployment(3);
        RunState.AddCoins(1000);
        var stock = MarketService.EnsureStock(s, 1, runSeed);
        AssertEqual(10, MarketService.GetRerollCost(s), "最初のコストは10");

        AssertEqual(MarketBuyResult.Success, MarketService.TryBuy(0), "前提：購入して売り切れにする");
        AssertTrue(stock.offers[0].sold, "前提：売り切れ");

        int coins = RunState.Coins;
        AssertTrue(MarketService.TryReroll(s, runSeed), "1回目の入れ替え");
        AssertEqual(coins - 10, RunState.Coins, "1回目は10コイン");
        AssertEqual(1, RunState.Market.rerollCount, "rerollCountが増える");
        AssertEqual(1, RunState.Market.floor, "floorは変わらない");
        AssertTrue(!ReferenceEquals(stock, RunState.Market), "品揃えが作り直される");
        foreach (var offer in RunState.Market.offers) AssertTrue(!offer.sold, "売り切れはリセットされる");
        AssertEqual(20, MarketService.GetRerollCost(s), "次のコストは20");

        coins = RunState.Coins;
        AssertTrue(MarketService.TryReroll(s, runSeed), "2回目の入れ替え");
        AssertEqual(coins - 20, RunState.Coins, "2回目は20コイン");
        AssertEqual(30, MarketService.GetRerollCost(s), "次のコストは30");

        coins = RunState.Coins;
        AssertTrue(MarketService.TryReroll(s, runSeed), "3回目の入れ替え");
        AssertEqual(coins - 30, RunState.Coins, "3回目は30コイン");
        AssertEqual(3, RunState.Market.rerollCount, "rerollCountは3");
        AssertEqual(
            DescribeMarket(MarketGenerator.Generate(s, 1, runSeed, 3)),
            DescribeMarket(RunState.Market),
            "入れ替え後の品揃えはGenerateと同じ");

        // コイン不足は失敗して変化なし
        RunState.AddCoins(-RunState.Coins);
        RunState.AddCoins(5);
        var before = RunState.Market;
        AssertEqual(40, MarketService.GetRerollCost(s), "次のコストは40");
        AssertTrue(!MarketService.TryReroll(s, runSeed), "コイン不足は失敗");
        AssertEqual(5, RunState.Coins, "コインは変わらない");
        AssertTrue(ReferenceEquals(before, RunState.Market), "品揃えは変わらない");
        AssertEqual(3, RunState.Market.rerollCount, "rerollCountは変わらない");

        // 階が変わるとリセット
        var nextFloor = MarketService.EnsureStock(s, 2, runSeed);
        AssertEqual(2, nextFloor.floor, "階が変わる");
        AssertEqual(0, nextFloor.rerollCount, "リロール回数が0に戻る");
        AssertEqual(10, MarketService.GetRerollCost(s), "コストも10に戻る");

        // コスト0のときは、コインを使わずに成功
        var free = new MarketSettings { rerollBaseCost = 0, rerollCostStep = 0 };
        RunState.AddCoins(-RunState.Coins);
        MarketService.EnsureStock(free, 3, runSeed);
        AssertTrue(MarketService.TryReroll(free, runSeed), "コスト0なら成功");
        AssertEqual(0, RunState.Coins, "コインは使わない");
        AssertEqual(1, RunState.Market.rerollCount, "rerollCountは増える");
    }

    private static void Q_RunStateMarket()
    {
        AssertTrue(RunState.Market == null, "初期はnull");
        RunState.SetMarket(new MarketState { floor = 1 });
        AssertTrue(RunState.Market != null, "SetMarketで保存される");
        RunState.Reset();
        AssertTrue(RunState.Market == null, "Resetでnullになる");

        // AddToRosterは上限で止まる
        for (int i = 0; i < RunState.MaxRosterSize; i++)
            AssertTrue(RunState.AddToRoster(PieceType.Pawn) != null, $"{i + 1}体目は追加できる");
        AssertEqual(RunState.MaxRosterSize, RunState.Roster.Count, "名簿は上限");
        AssertTrue(RunState.AddToRoster(PieceType.Knight) == null, "上限を超える追加はnull");
        AssertEqual(RunState.MaxRosterSize, RunState.Roster.Count, "名簿は増えない");

        // InitializeRosterは上限を超える分を無視する
        var types = new List<PieceType>();
        for (int i = 0; i < RunState.MaxRosterSize + 2; i++) types.Add(PieceType.Knight);
        RunState.InitializeRoster(types);
        AssertEqual(RunState.MaxRosterSize, RunState.Roster.Count, "上限を超える分は無視される");
        AssertTrue(RunState.RosterInitialized, "初期化済みになる");
    }

    // ---------------------------------------------------------------
    // R. 経過時間
    // ---------------------------------------------------------------

    private static void R_TimeDisplay()
    {
        AssertEqual("0:00", TimeDisplay.Format(0f), "0秒");
        AssertEqual("0:05", TimeDisplay.Format(5f), "5秒");
        AssertEqual("1:05", TimeDisplay.Format(65f), "65秒");
        AssertEqual("9:59", TimeDisplay.Format(599.9f), "599.9秒は切り捨て");
        AssertEqual("10:00", TimeDisplay.Format(600f), "600秒");
        AssertEqual("59:59", TimeDisplay.Format(3599f), "3599秒");
        AssertEqual("1:00:00", TimeDisplay.Format(3600f), "3600秒");
        AssertEqual("1:02:05", TimeDisplay.Format(3725f), "3725秒");
        AssertEqual("10:00:00", TimeDisplay.Format(36000f), "36000秒");
        AssertEqual("0:00", TimeDisplay.Format(-1f), "負の値は0");
        AssertEqual("0:00", TimeDisplay.Format(-100.5f), "負の小数は0");
        AssertEqual("0:00", TimeDisplay.Format(0.9f), "0.9秒は切り捨て");
        AssertEqual("0:59", TimeDisplay.Format(59.99f), "59.99秒は切り捨て");
        AssertEqual("1:00", TimeDisplay.Format(60.5f), "60.5秒は切り捨て");
    }

    private static void R_RunStateElapsed()
    {
        AssertApprox(0f, RunState.ElapsedSeconds, "初期は0");

        RunState.AddElapsedSeconds(0.5f);
        AssertApprox(0.5f, RunState.ElapsedSeconds, "加算される");

        RunState.AddElapsedSeconds(0f);
        AssertApprox(0.5f, RunState.ElapsedSeconds, "0は無視");
        RunState.AddElapsedSeconds(-3f);
        AssertApprox(0.5f, RunState.ElapsedSeconds, "負の値は無視");

        RunState.AddElapsedSeconds(5f);
        AssertApprox(1.5f, RunState.ElapsedSeconds, "1より大きい値は1として加算される");
        RunState.AddElapsedSeconds(1f);
        AssertApprox(2.5f, RunState.ElapsedSeconds, "1ちょうどは1");

        RunState.Reset();
        AssertApprox(0f, RunState.ElapsedSeconds, "Resetで0に戻る");
    }
}
}