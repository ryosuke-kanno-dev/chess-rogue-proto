using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Chebyss.Battle;

// 勝利後の全画面の装備画面（1駒3スロット）。UIはすべて実行時にコードで生成する（シーン編集不要）。
// 状態（所持品・装備・コイン）はRunStateが唯一の真実で、このクラスは表示と操作の橋渡しのみを行う。
public class LoadoutPanelUI : MonoBehaviour
{
    // 駒の行の高さ（固定）と間隔。名簿が4体のときに、従来の4行（1行216の枠から上下6を引いた高さ）と同じ見た目になる値
    private const float PieceRowHeight = 204f;
    private const float PieceRowSpacing = 12f;

    private static readonly Color PanelColor = new Color(0.10f, 0.10f, 0.14f, 1f);
    private static readonly Color ButtonColor = new Color(0.20f, 0.20f, 0.28f, 1f);
    private static readonly Color EmptySlotColor = new Color(0.14f, 0.14f, 0.19f, 1f);
    private static readonly Color SelectedColor = new Color(0.55f, 0.45f, 0.12f, 1f);
    private static readonly Color PrimaryButtonColor = new Color(0.15f, 0.40f, 0.25f, 1f);
    private static readonly Color ReviveButtonColor = new Color(0.40f, 0.22f, 0.22f, 1f);
    private static readonly Color SellButtonColor = new Color(0.45f, 0.35f, 0.10f, 1f);
    private static readonly Color CoinTextColor = new Color(1f, 0.9f, 0.4f);
    private static readonly Color DeadTextColor = new Color(0.5f, 0.52f, 0.58f);
    private static readonly Color DeployedButtonColor = new Color(0.15f, 0.40f, 0.25f, 1f);
    private static readonly Color ReserveButtonColor = new Color(0.14f, 0.14f, 0.19f, 1f);

    private const string NeedDeployMessage = "出撃する駒を1体以上選んでください";

    private class SlotView
    {
        public Image image;
        public TextMeshProUGUI label;
    }

    private BattleBootstrapper bootstrapper;
    private TMP_FontAsset font;

    private GameObject canvasObject;
    private RectTransform inventoryContent;
    private TextMeshProUGUI nextFloorInfoText;

    // コインの表示（画面左上）
    private TextMeshProUGUI coinText;

    // 所持品の売却ボタン
    private Button sellButton;
    private TextMeshProUGUI sellLabel;

    // 次の階の盤面の簡易図
    private Image[,] mapCells;
    private TextMeshProUGUI[,] mapLabels;
    private GameObject mapLockedOverlay;

    // 名簿の駒1体ぶんの行（名簿の順。死亡中の駒も含む）
    private class PieceRow
    {
        public int rosterId;
        public GameObject root;
        public TextMeshProUGUI label;
        public TextMeshProUGUI stat;
        public SlotView[] slots;
        public GameObject reviveButton;
        public Button deployButton;
        public Image deployImage;
        public TextMeshProUGUI deployLabel;
    }

    private readonly List<PieceRow> pieceRows = new();
    private RectTransform pieceContent;
    private ScrollRect pieceScroll;
    private TextMeshProUGUI messageText;

    // キーボード操作用
    private Button nextBattleButton;
    private TextMeshProUGUI keyHintText;

    // スキルボタン（キングのスキルツリーを開く）
    private TextMeshProUGUI skillButtonLabel;
    private int lastSkillPoints = -1;
    private int lastElapsedSecond = -1;
    private bool lastCanAcquire;
    private bool wasSkillTreeOpen;
    private ScrollRect inventoryScroll;
    private int openedFrame = -1;
    private GameObject lastSelectedForScroll;
    private readonly List<GameObject> inventoryItemObjects = new();

    private EquipmentInstance selectedItem;
    private readonly HashSet<string> newItemIds = new();

    public void Initialize(BattleBootstrapper bootstrapper, TMP_FontAsset font)
    {
        this.bootstrapper = bootstrapper;
        this.font = font;
        BuildUI();
    }

    // 今回の戦利品を「NEW」として先頭に並べ、画面を開く
    public void Open(IReadOnlyList<EquipmentInstance> newItems, IReadOnlyList<int> casualtyRosterIds)
    {
        newItemIds.Clear();
        if (newItems != null)
        {
            foreach (var item in newItems)
                if (item != null) newItemIds.Add(item.itemId);
        }

        selectedItem = null;
        openedFrame = Time.frameCount; // 開いたフレームのキー入力（直前の決定キーなど）は無視する

        // このバトルで倒れた駒があれば知らせる（装備は既に所持品へ戻っている）
        string message = "";
        if (casualtyRosterIds != null && casualtyRosterIds.Count > 0)
        {
            var names = new List<string>();
            foreach (var rosterId in casualtyRosterIds)
                names.Add(RunState.TryGetRosterPiece(rosterId, out var casualty) ? RosterNames.GetDisplayName(casualty) : "？");
            message = $"倒れた駒: {string.Join("、", names)}（装備は所持品に戻りました）";
        }

        // ポーンの進化は、倒れた駒のメッセージがあれば全角スペースで連結する
        if (bootstrapper.PawnEvolvedLastBattle)
        {
            string evolved = "ポーンが★2に進化しました！";
            message = message.Length > 0 ? message + "　" + evolved : evolved;
        }

        // 盤面で拾ったことでレアリティが上がった装備の数
        var lootLedger = bootstrapper.TurnController != null ? bootstrapper.TurnController.LootLedger : null;
        if (lootLedger != null && lootLedger.BoostedCount >= 1)
        {
            string boosted = $"拾得ボーナス: {lootLedger.BoostedCount}個がレアリティ上昇";
            message = message.Length > 0 ? message + "　" + boosted : boosted;
        }

        // 勝利で得たスキルポイント
        if (bootstrapper.LastSkillPointsGained >= 1)
        {
            string skillPoints = $"スキルポイント +{bootstrapper.LastSkillPointsGained}（残り {RunState.SkillPoints}）";
            message = message.Length > 0 ? message + "　" + skillPoints : skillPoints;
        }

        // 勝利で得たコイン
        if (bootstrapper.LastCoinsGained >= 1)
        {
            string coins = $"コイン +{bootstrapper.LastCoinsGained}（所持 {RunState.Coins}）";
            message = message.Length > 0 ? message + "　" + coins : coins;
        }

        // ボス階のクリアで増えた出撃枠
        if (bootstrapper.LastDeploymentSlotsGained >= 1)
        {
            string deploymentSlots = $"出撃枠 +{bootstrapper.LastDeploymentSlotsGained}（現在 {RunState.DeploymentSlots}）";
            message = message.Length > 0 ? message + "　" + deploymentSlots : deploymentSlots;
        }

        SetMessage(message);

        if (EventSystem.current == null)
            Debug.LogWarning("[LoadoutPanelUI] シーンに EventSystem がありません。装備画面のボタンが反応しません。");

        Refresh();
        canvasObject.SetActive(true);
    }

    // ---------------------------------------------------------------
    // UI生成
    // ---------------------------------------------------------------

    private void BuildUI()
    {
        canvasObject = new GameObject("LoadoutCanvas", typeof(RectTransform));

        var canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 90;

        var scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        canvasObject.AddComponent<GraphicRaycaster>();

        var root = canvasObject.GetComponent<RectTransform>();

        var background = CreateRect("LoadoutBackground", root);
        Stretch(background, Vector2.zero, Vector2.one);
        var backgroundImage = background.gameObject.AddComponent<Image>();
        backgroundImage.color = new Color(0.05f, 0.05f, 0.08f, 1f); // 背後の「Turn」表示が透けないよう不透明
        backgroundImage.raycastTarget = true;

        var title = CreateText("TitleText", root, "勝利！ 装備を整える", 56f, TextAlignmentOptions.Center, Color.white, false);
        Stretch(title.rectTransform, new Vector2(0f, 0.91f), new Vector2(1f, 1f));

        // 画面左上のコイン表示（右上は「設定」ボタンがあるため使わない）
        coinText = CreateText("CoinText", root, "", 34f, TextAlignmentOptions.MidlineLeft, CoinTextColor, true);
        Stretch(coinText.rectTransform, new Vector2(0.02f, 0.92f), new Vector2(0.34f, 0.99f));

        BuildPieceColumn(root);
        BuildInventoryPanel(root);
        BuildNextFloorPanel(root);
        BuildNextBattleButton(root);
        BuildMessageText(root);
        BuildKeyHintText(root);
        BuildSkillButton(root);
        BuildMarketButton(root);

        canvasObject.SetActive(false);
    }

    // 駒の一覧：名簿の数だけの行を、縦スクロールできる領域に入れる（所持品の一覧と同じ作り方）。
    // 行そのものはRefreshで作り足す／破棄する（SyncPieceRows）。
    private void BuildPieceColumn(RectTransform root)
    {
        var column = CreateRect("PieceColumn", root);
        Stretch(column, new Vector2(0.02f, 0.10f), new Vector2(0.50f, 0.90f));
        var scroll = column.gameObject.AddComponent<ScrollRect>();

        var viewport = CreateRect("Viewport", column);
        Stretch(viewport, Vector2.zero, Vector2.one);
        viewport.gameObject.AddComponent<RectMask2D>();
        var viewportImage = viewport.gameObject.AddComponent<Image>();
        viewportImage.color = new Color(0f, 0f, 0f, 0.01f); // ドラッグスクロールを受けるための透明な当たり判定

        var content = CreateRect("Content", viewport);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.sizeDelta = Vector2.zero;
        content.anchoredPosition = Vector2.zero;

        var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(0, 0, 6, 6);
        layout.spacing = PieceRowSpacing;
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;

        scroll.viewport = viewport;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 40f;

        pieceContent = content;
        pieceScroll = scroll;
    }

    // 名簿の数に合わせて、行を作り足す／余分な行を破棄する（名簿の順が変わっていた場合は、その行以降を作り直す）
    private void SyncPieceRows()
    {
        var roster = RunState.Roster;

        for (int i = 0; i < pieceRows.Count && i < roster.Count; i++)
        {
            if (pieceRows[i].rosterId == roster[i].id) continue;

            DestroyPieceRowsFrom(i);
            break;
        }

        if (pieceRows.Count > roster.Count) DestroyPieceRowsFrom(roster.Count);

        while (pieceRows.Count < roster.Count)
            pieceRows.Add(CreatePieceRow(roster[pieceRows.Count]));
    }

    private void DestroyPieceRowsFrom(int index)
    {
        for (int i = pieceRows.Count - 1; i >= index; i--)
        {
            var go = pieceRows[i].root;
            if (go != null)
            {
                go.SetActive(false); // Destroyは遅延されるため、レイアウトに二重に数えられないよう先に無効化する
                Destroy(go);
            }
            pieceRows.RemoveAt(i);
        }
    }

    private PieceRow CreatePieceRow(RosterPiece piece)
    {
        var type = piece.type;
        int rosterId = piece.id;

        var row = CreateRect($"PieceRow_{rosterId}", pieceContent);
        row.gameObject.AddComponent<Image>().color = PanelColor;
        AddLayoutHeight(row.gameObject, PieceRowHeight);

        // 「ビショップ」が1行に収まるよう、自動サイズ（最小18）＋<nobr>で折り返しを禁止する
        var label = CreateText($"PieceLabel_{rosterId}", row, $"<nobr>{RosterNames.GetDisplayName(piece)}</nobr>", 30f, TextAlignmentOptions.Center, Color.white, true);
        label.fontSizeMin = 18f;
        Stretch(label.rectTransform, new Vector2(0f, 0.36f), new Vector2(0.15f, 1f));

        var stat = CreateText($"StatText_{rosterId}", row, "", 21f, TextAlignmentOptions.MidlineLeft, Color.white, true);
        Stretch(stat.rectTransform, new Vector2(0.15f, 0.68f), new Vector2(0.99f, 1f));

        var views = new SlotView[RunState.SlotsPerPiece];
        for (int s = 0; s < RunState.SlotsPerPiece; s++)
        {
            float x0 = 0.15f + s * 0.29f;
            var button = CreateButton($"Slot_{rosterId}_{s}", row, out var slotLabel, out var slotImage, EmptySlotColor, 20f);
            Stretch(button.GetComponent<RectTransform>(), new Vector2(x0, 0.04f), new Vector2(x0 + 0.27f, 0.66f));

            int capturedIndex = s;
            button.onClick.AddListener(() => OnSlotClicked(rosterId, capturedIndex));

            views[s] = new SlotView { image = slotImage, label = slotLabel };
        }

        // 墓地の駒の行では、スロットの代わりにこのボタンを表示する
        var reviveButton = CreateButton($"ReviveButton_{rosterId}", row, out var reviveLabel, out _, ReviveButtonColor, 24f);
        Stretch(reviveButton.GetComponent<RectTransform>(), new Vector2(0.15f, 0.06f), new Vector2(0.99f, 0.64f));
        reviveLabel.text = "蘇生（装備を1つ消費）";
        reviveLabel.alignment = TextAlignmentOptions.Center;

        reviveButton.onClick.AddListener(() => OnReviveClicked(rosterId));
        reviveButton.gameObject.SetActive(false);

        // 駒名の下の「出撃」「控え」切り替えボタン（生存中の駒の行だけに表示する）
        var deployButton = CreateButton($"DeployButton_{rosterId}", row, out var deployLabel, out var deployImage, ReserveButtonColor, 22f);
        Stretch(deployButton.GetComponent<RectTransform>(), new Vector2(0.01f, 0.06f), new Vector2(0.14f, 0.34f));
        deployLabel.alignment = TextAlignmentOptions.Center;
        deployLabel.text = "控え";
        deployButton.onClick.AddListener(() => OnDeployClicked(rosterId));

        return new PieceRow
        {
            rosterId = rosterId,
            root = row.gameObject,
            label = label,
            stat = stat,
            slots = views,
            reviveButton = reviveButton.gameObject,
            deployButton = deployButton,
            deployImage = deployImage,
            deployLabel = deployLabel
        };
    }

    private void BuildInventoryPanel(RectTransform root)
    {
        var panel = CreateRect("InventoryPanel", root);
        Stretch(panel, new Vector2(0.52f, 0.44f), new Vector2(0.98f, 0.90f));
        panel.gameObject.AddComponent<Image>().color = PanelColor;

        // 見出しは「売却」ボタンと重ならないよう、右側を空けて自動サイズにする
        var header = CreateText("InventoryHeader", panel, "所持品（クリックで選択 → スロットをクリックで装備）", 22f, TextAlignmentOptions.MidlineLeft, new Color(0.8f, 0.8f, 0.9f), true);
        Stretch(header.rectTransform, new Vector2(0.02f, 0.92f), new Vector2(0.70f, 1f));

        // 見出しの右側の「売却」ボタン（所持品を選択中のときだけ押せる）
        sellButton = CreateButton("SellButton", panel, out sellLabel, out _, SellButtonColor, 20f);
        Stretch(sellButton.GetComponent<RectTransform>(), new Vector2(0.72f, 0.925f), new Vector2(0.98f, 0.995f));
        sellLabel.alignment = TextAlignmentOptions.Center;
        sellLabel.text = "売却";
        sellButton.interactable = false;
        sellButton.onClick.AddListener(OnSellClicked);

        var scrollRect = CreateRect("InventoryScroll", panel);
        Stretch(scrollRect, new Vector2(0f, 0f), new Vector2(1f, 0.92f));
        scrollRect.offsetMin = new Vector2(10f, 10f);
        scrollRect.offsetMax = new Vector2(-10f, 0f);
        var scroll = scrollRect.gameObject.AddComponent<ScrollRect>();

        var viewport = CreateRect("Viewport", scrollRect);
        Stretch(viewport, Vector2.zero, Vector2.one);
        viewport.gameObject.AddComponent<RectMask2D>();
        var viewportImage = viewport.gameObject.AddComponent<Image>();
        viewportImage.color = new Color(0f, 0f, 0f, 0.01f); // ドラッグスクロールを受けるための透明な当たり判定

        var content = CreateRect("Content", viewport);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.sizeDelta = Vector2.zero;
        content.anchoredPosition = Vector2.zero;

        var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(8, 8, 8, 8);
        layout.spacing = 8f;
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;

        scroll.viewport = viewport;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 40f;

        inventoryContent = content;
        inventoryScroll = scroll;
    }

    private void BuildNextFloorPanel(RectTransform root)
    {
        var panel = CreateRect("NextFloorInfoPanel", root);
        Stretch(panel, new Vector2(0.52f, 0.10f), new Vector2(0.98f, 0.42f));
        panel.gameObject.AddComponent<Image>().color = PanelColor;

        // 左側：テキスト情報
        nextFloorInfoText = CreateText("NextFloorInfoText", panel, "", 22f, TextAlignmentOptions.TopLeft, Color.white, true);
        Stretch(nextFloorInfoText.rectTransform, new Vector2(0f, 0f), new Vector2(0.68f, 1f));
        nextFloorInfoText.rectTransform.offsetMin = new Vector2(16f, 10f);
        nextFloorInfoText.rectTransform.offsetMax = new Vector2(-8f, -10f);

        BuildNextFloorMap(panel);
    }

    // 右側：次の階の盤面の簡易図。y が大きいほど上（実際の盤面も、カメラのyaw=0では
    // z（=y）が大きい側が画面奥＝上に見えるため、入れ替えは不要）。
    private void BuildNextFloorMap(RectTransform panel)
    {
        int width = bootstrapper.BoardWidth;
        int height = bootstrapper.BoardHeight;

        var area = CreateRect("NextFloorMapArea", panel);
        Stretch(area, new Vector2(0.70f, 0.16f), new Vector2(0.99f, 0.97f));

        var map = CreateRect("NextFloorMap", area);
        Stretch(map, Vector2.zero, Vector2.one);
        var fitter = map.gameObject.AddComponent<AspectRatioFitter>();
        fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        fitter.aspectRatio = 1f;

        mapCells = new Image[width, height];
        mapLabels = new TextMeshProUGUI[width, height];

        for (int x = 0; x < width; x++)
        {
            for (int y = 0; y < height; y++)
            {
                var cell = CreateRect($"MapCell_{x}_{y}", map);
                Stretch(cell, new Vector2((float)x / width, (float)y / height),
                              new Vector2((x + 1f) / width, (y + 1f) / height));
                cell.offsetMin = new Vector2(1f, 1f);
                cell.offsetMax = new Vector2(-1f, -1f);

                var image = cell.gameObject.AddComponent<Image>();
                image.raycastTarget = false;
                mapCells[x, y] = image;

                var label = CreateText("Label", cell, "", 22f, TextAlignmentOptions.Center, Color.white, true);
                label.fontSizeMin = 8f;
                Stretch(label.rectTransform, Vector2.zero, Vector2.one);
                mapLabels[x, y] = label;
            }
        }

        // 感知レベル1以下：図全体を暗く覆い、配置が未判明であることを示す
        var overlay = CreateRect("MapLockedOverlay", map);
        Stretch(overlay, Vector2.zero, Vector2.one);
        var overlayImage = overlay.gameObject.AddComponent<Image>();
        overlayImage.color = new Color(0f, 0f, 0f, 0.7f);
        overlayImage.raycastTarget = false;

        var overlayText = CreateText("MapLockedText", overlay, "？\n<size=60%>配置は未判明</size>", 40f, TextAlignmentOptions.Center, Color.white, false);
        Stretch(overlayText.rectTransform, Vector2.zero, Vector2.one);
        mapLockedOverlay = overlay.gameObject;

        var legend = CreateText("NextFloorMapLegend", panel, "ボ=ボス ス=スカウト 逃=逃げる敵 突=突撃兵 弓=弓兵 王=キング", 14f,
            TextAlignmentOptions.Center, new Color(0.7f, 0.7f, 0.8f), true);
        Stretch(legend.rectTransform, new Vector2(0.70f, 0.01f), new Vector2(0.99f, 0.15f));
    }

    private void RefreshMap(int level)
    {
        if (mapCells == null) return;

        int width = bootstrapper.BoardWidth;
        int height = bootstrapper.BoardHeight;
        var king = bootstrapper.KingStartPosition;
        int zoneHeight = bootstrapper.DeploymentZoneHeight;

        // 敵のマーカーは感知レベル2以上のときだけ描く
        var enemyAt = new Dictionary<Vector2Int, EnemyArchetype>();
        var plan = RunState.NextEncounter;
        if (level >= 2 && plan != null && plan.enemies != null)
        {
            foreach (var enemy in plan.enemies)
                enemyAt[enemy.position] = enemy.archetype;
        }

        for (int x = 0; x < width; x++)
        {
            for (int y = 0; y < height; y++)
            {
                var pos = new Vector2Int(x, y);
                Color color;
                string text = "";
                Color textColor = Color.white;

                if (y < zoneHeight)
                    color = new Color(0.18f, 0.28f, 0.45f);
                else
                    color = (x + y) % 2 == 0 ? new Color(0.22f, 0.22f, 0.28f) : new Color(0.16f, 0.16f, 0.21f);

                if (pos == king)
                {
                    color = new Color(1f, 0.85f, 0.3f);
                    text = "王";
                    textColor = new Color(0.1f, 0.1f, 0.1f);
                }
                else if (enemyAt.TryGetValue(pos, out var archetype))
                {
                    switch (archetype)
                    {
                        case EnemyArchetype.Boss:      color = new Color(0.85f, 0.2f, 0.2f);  text = "ボ"; break;
                        case EnemyArchetype.Scout:     color = new Color(0.9f, 0.55f, 0.15f); text = "ス"; break;
                        case EnemyArchetype.Retreater: color = new Color(0.9f, 0.85f, 0.2f);  text = "逃"; break;
                        case EnemyArchetype.Assault:   color = new Color(0.9f, 0.4f, 0.15f);  text = "突"; break;
                        case EnemyArchetype.Archer:    color = new Color(0.6f, 0.3f, 0.75f);  text = "弓"; break;
                    }
                    textColor = archetype == EnemyArchetype.Retreater ? new Color(0.1f, 0.1f, 0.1f) : Color.white;
                }

                mapCells[x, y].color = color;
                mapLabels[x, y].text = text;
                mapLabels[x, y].color = textColor;
            }
        }

        mapLockedOverlay.SetActive(level < 2);
    }

    private void BuildNextBattleButton(RectTransform root)
    {
        var button = CreateButton("NextBattleButton", root, out var label, out _, PrimaryButtonColor, 32f);
        Stretch(button.GetComponent<RectTransform>(), new Vector2(0.70f, 0.015f), new Vector2(0.98f, 0.085f));
        nextBattleButton = button;
        label.text = "次の階へ";
        label.alignment = TextAlignmentOptions.Center;

        // RunStateは静的に維持されるため、シーンを再読み込みするだけで次の階に進める。
        // 出撃する駒が1体もいないときは進めない。
        button.onClick.AddListener(() =>
        {
            if (!RunState.CanStartBattle) return;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        });
    }

    // ---------------------------------------------------------------
    // 操作
    // ---------------------------------------------------------------

    // ---- キーボード操作 ----

    void Update()
    {
        if (canvasObject == null || !canvasObject.activeInHierarchy) return;

        // 経過時間の表示は、秒が変わったときだけ更新する
        if ((int)RunState.ElapsedSeconds != lastElapsedSecond) RefreshCoinText();

        // スキルツリーを閉じたら、スキル取得で変わる表示（攻撃力・HP・次の階の情報）を更新する
        bool skillTreeOpen = SkillTreePanelUI.IsOpen || MarketPanelUI.IsOpen;
        if (wasSkillTreeOpen && !skillTreeOpen) Refresh();
        wasSkillTreeOpen = skillTreeOpen;

        RefreshSkillButton();

        // スキルツリー・設定画面を開いている間は、ショートカットキーも選択の維持も行わない
        if (skillTreeOpen || BattleSettingsPanelUI.IsOpen) return;

        EnsureKeyboardSelection();
        EnsureSelectedVisible();

        if (Time.frameCount <= openedFrame) return;

        if (KeyBindings.WasPressed(GameAction.EndTurn) && nextBattleButton != null)
        {
            // 「ターン終了・配置完了・次へ」のキー：次の階へ（出撃する駒がいないときは無視する）
            if (RunState.CanStartBattle) nextBattleButton.onClick.Invoke();
        }
        else if (KeyBindings.WasPressed(GameAction.Cancel) && selectedItem != null)
        {
            // 「キャンセル」のキー：所持品の選択を解除する
            selectedItem = null;
            Refresh();
        }
    }

    void OnDestroy()
    {
        KeyBindings.Changed -= RefreshKeyHint;
    }

    // 選択中のUIが無い（または破棄・非表示・操作不能になった）ときに、最初に見つかったボタンを選択する。
    // 矢印キー／WASDでの移動とEnterは、Unity UIの自動ナビゲーションとSubmitに任せる。
    private void EnsureKeyboardSelection()
    {
        if (canvasObject == null || !canvasObject.activeInHierarchy) return;
        if (Time.frameCount <= openedFrame) return; // 開いたフレームは、同じ決定キーでSubmitされないよう待つ

        var eventSystem = EventSystem.current;
        if (eventSystem == null) return;

        var current = eventSystem.currentSelectedGameObject;
        if (current != null && current.activeInHierarchy)
        {
            // 「売却」ボタンが操作不能になった（選択が解除された）あとは、キーボードの選択を取り直す
            var selectable = current.GetComponent<Selectable>();
            if (selectable == null || selectable.IsInteractable()) return;
        }

        var target = FindFirstSelectable();
        if (target != null) eventSystem.SetSelectedGameObject(target);
    }

    // 所持品 → 生存している駒のスロット → 墓地の駒の蘇生ボタン → 次の階へ、の順
    private GameObject FindFirstSelectable()
    {
        foreach (var go in inventoryItemObjects)
        {
            if (go != null && go.activeInHierarchy && go.GetComponent<Button>() != null) return go;
        }

        foreach (var row in pieceRows)
        {
            if (RunState.IsPieceDead(row.rosterId)) continue;

            var slotObject = row.slots[0].image.gameObject;
            if (slotObject.activeInHierarchy) return slotObject;
        }

        foreach (var row in pieceRows)
        {
            if (!RunState.IsPieceDead(row.rosterId)) continue;

            if (row.reviveButton.activeInHierarchy) return row.reviveButton;
        }

        return nextBattleButton != null ? nextBattleButton.gameObject : null;
    }

    // キーボードで選択が移ったとき（所持品の一覧・駒の一覧のどちらでも）、スクロール領域の外に出ないよう表示位置を合わせる
    private void EnsureSelectedVisible()
    {
        var current = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        if (current == lastSelectedForScroll) return;
        lastSelectedForScroll = current;

        if (current == null) return;

        if (inventoryContent != null && current.transform.IsChildOf(inventoryContent))
            ScrollIntoView(inventoryScroll, inventoryContent, current);
        else if (pieceContent != null && current.transform.IsChildOf(pieceContent))
            ScrollIntoView(pieceScroll, pieceContent, current);
    }

    private static void ScrollIntoView(ScrollRect scroll, RectTransform content, GameObject selected)
    {
        if (scroll == null || content == null) return;

        var item = selected.GetComponent<RectTransform>();
        var viewport = scroll.viewport;
        if (item == null || viewport == null) return;

        var itemCorners = new Vector3[4];
        var viewportCorners = new Vector3[4];
        item.GetWorldCorners(itemCorners);
        viewport.GetWorldCorners(viewportCorners);

        float delta = 0f;
        if (itemCorners[1].y > viewportCorners[1].y) delta = viewportCorners[1].y - itemCorners[1].y;
        else if (itemCorners[0].y < viewportCorners[0].y) delta = viewportCorners[0].y - itemCorners[0].y;

        if (delta != 0f) content.position += new Vector3(0f, delta, 0f);
    }

    // NextBattleButtonの左隣（メッセージ・操作ヒントと重ならない位置）のスキルボタン
    private void BuildSkillButton(RectTransform root)
    {
        var button = CreateButton("SkillButton", root, out skillButtonLabel, out _, new Color(0.30f, 0.26f, 0.12f, 1f), 26f);
        Stretch(button.GetComponent<RectTransform>(), new Vector2(0.42f, 0.015f), new Vector2(0.55f, 0.085f));
        skillButtonLabel.alignment = TextAlignmentOptions.Center;

        button.onClick.AddListener(() =>
        {
            if (bootstrapper.SkillTree != null) bootstrapper.SkillTree.Open();
        });
    }

    // スキルボタンの右隣の「市場」ボタン
    private void BuildMarketButton(RectTransform root)
    {
        var button = CreateButton("MarketButton", root, out var label, out _, new Color(0.12f, 0.28f, 0.36f, 1f), 26f);
        Stretch(button.GetComponent<RectTransform>(), new Vector2(0.56f, 0.015f), new Vector2(0.68f, 0.085f));
        label.alignment = TextAlignmentOptions.Center;
        label.text = "市場";

        button.onClick.AddListener(() =>
        {
            if (bootstrapper.Market != null) bootstrapper.Market.Open();
        });
    }

    // 「スキル（SP n）」。取得できるスキルがあるとき（SP>0かつ取得可能なスキルが1つ以上）は黄色にする。
    private void RefreshSkillButton()
    {
        if (skillButtonLabel == null) return;

        int skillPoints = RunState.SkillPoints;
        bool canAcquire = skillPoints > 0 && AnySkillAcquirable();

        if (skillPoints == lastSkillPoints && canAcquire == lastCanAcquire) return;
        lastSkillPoints = skillPoints;
        lastCanAcquire = canAcquire;

        skillButtonLabel.text = $"スキル（SP {skillPoints}）";
        skillButtonLabel.color = canAcquire ? new Color(1f, 0.9f, 0.2f) : Color.white;
    }

    private static bool AnySkillAcquirable()
    {
        foreach (var skill in KingSkillCatalog.All)
        {
            if (RunState.CanAcquireSkill(skill.id)) return true;
        }
        return false;
    }

    private void BuildKeyHintText(RectTransform root)
    {
        // 矢印／WASDでの移動とEnterでの決定はUnity UI標準のまま（再割り当ての対象外）。
        // 選択解除・次の階へは、キー設定に合わせて表示する。
        keyHintText = CreateText("LoadoutKeyHintText", root, BuildKeyHintString(),
            20f, TextAlignmentOptions.MidlineLeft, new Color(0.75f, 0.78f, 0.88f), true);
        Stretch(keyHintText.rectTransform, new Vector2(0.02f, 0f), new Vector2(0.41f, 0.035f));

        KeyBindings.Changed += RefreshKeyHint;
    }

    private static string BuildKeyHintString()
    {
        return $"[矢印] 移動　[Enter] 決定　[{KeyBindings.GetLabel(GameAction.Cancel)}] 選択解除　[{KeyBindings.GetLabel(GameAction.EndTurn)}] 次の階へ";
    }

    private void RefreshKeyHint()
    {
        if (keyHintText != null) keyHintText.text = BuildKeyHintString();
    }

    // NextBattleButtonの左側の空き領域に1行のメッセージを出す
    private void BuildMessageText(RectTransform root)
    {
        messageText = CreateText("LoadoutMessageText", root, "", 24f, TextAlignmentOptions.MidlineLeft, new Color(1f, 0.9f, 0.6f), true);
        Stretch(messageText.rectTransform, new Vector2(0.02f, 0.015f), new Vector2(0.41f, 0.085f));
    }

    private void SetMessage(string text)
    {
        if (messageText != null) messageText.text = text;
    }

    private void OnReviveClicked(int rosterId)
    {
        if (selectedItem == null)
        {
            SetMessage(RunState.Inventory.Items.Count == 0
                ? "蘇生に使える装備がありません"
                : "蘇生に使う装備を、所持品から選んでください");
            return;
        }

        var sacrifice = selectedItem;
        if (!RunState.TryRevive(rosterId, sacrifice)) return;

        selectedItem = null;
        string reviveName = RunState.TryGetRosterPiece(rosterId, out var revived) ? RosterNames.GetDisplayName(revived) : "駒";
        string reviveMessage = $"{reviveName}を蘇生しました（{sacrifice.itemName}を消費）";
        if (!RunState.IsDeployed(rosterId)) reviveMessage += "（出撃枠がいっぱいのため控え）";
        SetMessage(reviveMessage);
        Refresh();
    }

    // 「出撃」「控え」の切り替え
    private void OnDeployClicked(int rosterId)
    {
        bool current = RunState.IsDeployed(rosterId);

        if (RunState.TrySetDeployed(rosterId, !current))
        {
            Refresh();
            return;
        }

        SetMessage(current
            ? "出撃する駒が1体以上必要です"
            : $"出撃枠がいっぱいです（{RunState.DeployedCount}/{RunState.DeploymentSlots}）");
    }

    // 選択中の所持品を売却する（価格はレアリティで決まる）
    private void OnSellClicked()
    {
        if (selectedItem == null) return;

        var item = selectedItem;
        int price = bootstrapper.GetSellPrice(item);
        if (!RunState.TrySellItem(item, price)) return;

        selectedItem = null;
        SetMessage($"{item.itemName}を売却しました（+{price}コイン）");
        Refresh();
    }

    private void OnInventoryItemClicked(EquipmentInstance item)
    {
        selectedItem = selectedItem == item ? null : item;
        Refresh();
    }

    private void OnSlotClicked(int rosterId, int slotIndex)
    {
        if (selectedItem != null)
        {
            if (RunState.TryEquip(rosterId, slotIndex, selectedItem))
                selectedItem = null;
        }
        else
        {
            RunState.Unequip(rosterId, slotIndex);
        }

        Refresh();
    }

    // ---------------------------------------------------------------
    // 表示更新
    // ---------------------------------------------------------------

    private void Refresh()
    {
        SyncPieceRows();

        var roster = RunState.Roster;
        for (int i = 0; i < roster.Count; i++)
        {
            var piece = roster[i];
            var row = pieceRows[i];
            bool dead = piece.isDead;

            // 駒名ラベル：墓地の駒はグレー＋「（戦闘不能）」
            string pieceName = RosterNames.GetDisplayName(piece);
            row.label.text = dead
                ? $"<nobr>{pieceName}</nobr>\n<size=60%><nobr>（戦闘不能）</nobr></size>"
                : $"<nobr>{pieceName}</nobr>";
            row.label.color = dead ? DeadTextColor : Color.white;

            row.stat.text = dead
                ? "<color=#808898>戦闘不能（墓地）</color>"
                : BuildStatText(piece);

            // 墓地の駒はスロットを隠し、蘇生ボタンを出す
            row.reviveButton.SetActive(dead);

            // 出撃・控えの切り替えボタンは、生存中の駒の行だけに出す
            row.deployButton.gameObject.SetActive(!dead);
            if (!dead)
            {
                bool deployed = piece.isDeployed;
                row.deployLabel.text = deployed ? "出撃" : "控え";
                row.deployImage.color = deployed ? DeployedButtonColor : ReserveButtonColor;
            }

            var equipped = RunState.GetEquipped(piece.id);
            for (int s = 0; s < RunState.SlotsPerPiece; s++)
            {
                row.slots[s].image.gameObject.SetActive(!dead);
                if (dead) continue;

                var item = s < equipped.Count ? equipped[s] : null;
                row.slots[s].label.text = FormatSlot(piece.type, item);
                row.slots[s].image.color = item == null ? EmptySlotColor : ButtonColor;
            }
        }

        RefreshInventory();
        RefreshCoinText();
        RefreshSellButton();
        RefreshNextBattleButton();
        nextFloorInfoText.text = BuildNextFloorInfo();
        RefreshMap(Mathf.Clamp(bootstrapper.GetSenseLevel(), 0, RunState.MaxSenseLevel));
        EnsureKeyboardSelection();
        RefreshSkillButton();
    }

    // 画面左上のコイン・出撃枠の表示
    private void RefreshCoinText()
    {
        lastElapsedSecond = (int)RunState.ElapsedSeconds;
        if (coinText != null)
            coinText.text = $"コイン: {RunState.Coins}　出撃枠 {RunState.DeployedCount}/{RunState.DeploymentSlots}\n" +
                            $"<size=70%>経過 {TimeDisplay.Format(RunState.ElapsedSeconds)}</size>";
    }

    // 「次の階へ」：出撃する駒が1体もいないときは押せない（メッセージで知らせる）
    private void RefreshNextBattleButton()
    {
        bool canStart = RunState.CanStartBattle;
        if (nextBattleButton != null) nextBattleButton.interactable = canStart;

        if (messageText == null) return;

        string current = messageText.text ?? "";
        if (!canStart)
        {
            if (!current.Contains(NeedDeployMessage))
                SetMessage(current.Length > 0 ? current + "　" + NeedDeployMessage : NeedDeployMessage);
        }
        else if (current.Contains(NeedDeployMessage))
        {
            SetMessage(current.Replace("　" + NeedDeployMessage, "").Replace(NeedDeployMessage, ""));
        }
    }

    // 「売却」ボタン：所持品を選択中のときだけ押せる。ラベルに売却価格を出す。
    private void RefreshSellButton()
    {
        if (sellButton == null || sellLabel == null) return;

        bool hasSelection = selectedItem != null;
        sellButton.interactable = hasSelection;
        sellLabel.text = hasSelection
            ? $"売却（+{bootstrapper.GetSellPrice(selectedItem)}コイン）"
            : "売却";
    }

    private void RefreshInventory()
    {
        foreach (var go in inventoryItemObjects)
        {
            if (go == null) continue;
            go.SetActive(false); // Destroyは遅延されるため、レイアウトに二重に数えられないよう先に無効化する
            Destroy(go);
        }
        inventoryItemObjects.Clear();

        // 今回の戦利品（NEW）を先頭に、それ以外は元の順序のまま
        var ordered = new List<EquipmentInstance>();
        foreach (var item in RunState.Inventory.Items)
            if (IsNew(item)) ordered.Add(item);
        foreach (var item in RunState.Inventory.Items)
            if (!IsNew(item)) ordered.Add(item);

        if (ordered.Count == 0)
        {
            var empty = CreateText("InventoryEmptyText", inventoryContent, "（所持品なし）", 24f, TextAlignmentOptions.Center, new Color(0.6f, 0.6f, 0.7f), false);
            AddLayoutHeight(empty.gameObject, 60f);
            inventoryItemObjects.Add(empty.gameObject);
            return;
        }

        for (int i = 0; i < ordered.Count; i++)
        {
            var item = ordered[i];
            var color = item == selectedItem ? SelectedColor : ButtonColor;

            var button = CreateButton($"InventoryItem_{i}", inventoryContent, out var label, out _, color, 22f);
            AddLayoutHeight(button.gameObject, 76f);

            string prefix = IsNew(item) ? "<color=#FFE060><b>NEW</b></color> " : "";
            label.text = prefix + FormatItem(item);

            var captured = item;
            button.onClick.AddListener(() => OnInventoryItemClicked(captured));

            inventoryItemObjects.Add(button.gameObject);
        }
    }

    private bool IsNew(EquipmentInstance item) => item != null && newItemIds.Contains(item.itemId);

    // 「攻撃力 {基礎}→{装備込み} / 行動回数 1→{1+BonusActions合計}」（ナイトのみ距離ボーナスも）
    private string BuildStatText(RosterPiece piece)
    {
        var type = piece.type;
        int baseAttack = bootstrapper.GetPlayerBaseAttack(type);
        int baseHp = bootstrapper.GetPlayerBaseHp(type);

        float attackFlat = 0f;
        float hpFlat = 0f;
        float bonusActions = 0f;
        float distanceRate = 0f;
        float dashRange = 0f;

        foreach (var item in RunState.GetEquipped(piece.id))
        {
            if (item == null || item.bonuses == null) continue;

            foreach (var bonus in item.bonuses)
            {
                switch (bonus.statType)
                {
                    case EquipmentStatType.AttackFlat:        attackFlat += bonus.value; break;
                    case EquipmentStatType.HpFlat:            hpFlat += bonus.value; break;
                    case EquipmentStatType.BonusActions:      bonusActions += bonus.value; break;
                    case EquipmentStatType.DistanceBonusRate: distanceRate += bonus.value; break;
                    case EquipmentStatType.DashRangeBonus:    dashRange += bonus.value; break;
                }
            }
        }

        int finalAttack = baseAttack + Mathf.RoundToInt(attackFlat);
        int finalActions = 1 + (int)bonusActions; // PieceSnapshotFactory.ComputeMaxActionsと同じ計算

        int finalHp = baseHp + Mathf.RoundToInt(hpFlat);

        // ★2のポーンは、バトル中のスナップショットと一致するよう、装備込みの値に倍率を掛ける
        bool isStar2Pawn = type == PieceType.Pawn &&
            (piece.rank >= 2 || piece.xp >= bootstrapper.GetPawnXpToEvolve());
        if (isStar2Pawn)
        {
            finalAttack = Mathf.RoundToInt(finalAttack * bootstrapper.GetPawnStar2AttackMultiplier());
            finalHp = Mathf.RoundToInt(finalHp * bootstrapper.GetPawnStar2HpMultiplier());
        }

        string text = $"攻撃力 {baseAttack}→{finalAttack} / HP {baseHp}→{finalHp} / 行動回数 1→{finalActions}";

        if (type == PieceType.Knight)
        {
            float baseRate = bootstrapper.GetKnightBaseDistanceBonusRate();
            int baseDash = bootstrapper.GetKnightBaseDashLevel();
            int finalDash = baseDash + (int)dashRange; // KnightDashRuleと同じ（整数に切り捨て）
            text += $"\n距離ボーナス {Mathf.RoundToInt(baseRate * 100f)}%→{Mathf.RoundToInt((baseRate + distanceRate) * 100f)}% / 突進 {baseDash}→{finalDash}段";
        }
        else if (type == PieceType.Rook)
        {
            text += $"\n吹き飛ばし {Mathf.RoundToInt(bootstrapper.GetRookKnockbackChance() * 100f)}%";
        }
        else if (type == PieceType.Queen)
        {
            int queenRange = bootstrapper.GetQueenRange();
            text += queenRange > 0 ? $"\n縦横斜め {queenRange}マス" : "\n縦横斜め 無制限";
        }
        else if (type == PieceType.Pawn)
        {
            int moveRange = bootstrapper.GetPawnStar2MoveRange();
            int attackRange = bootstrapper.GetPawnStar2AttackRange();
            string rangeText = $"前・左右{moveRange}マス移動 ／ 前方3方向{attackRange}マス攻撃";

            if (isStar2Pawn)
            {
                text += $"\n★2 進化済み\n<size=75%>{rangeText}</size>";
            }
            else
            {
                int need = bootstrapper.GetPawnXpToEvolve();
                int remaining = Mathf.Max(0, need - piece.xp);
                text += $"\n経験値 {piece.xp}/{need}（進化まであと{remaining}）";
                text += $"\n<size=75%><color=#808898>進化すると：{rangeText}</color></size>";
            }
        }

        return text;
    }

    // 「[Rare] 鋼の指輪  ATK+2 …」。レアリティの色はBoardDropMarkerと共通。
    private static string FormatItem(EquipmentInstance item)
    {
        string hex = ColorUtility.ToHtmlStringRGB(BoardDropMarker.GetRarityColor(item.rarity));

        var effects = new StringBuilder();
        if (item.bonuses != null)
        {
            foreach (var bonus in item.bonuses)
            {
                if (effects.Length > 0) effects.Append(' ');
                effects.Append("<nobr>").Append(BattleEquipmentGenerator.FormatBonus(bonus)).Append("</nobr>");
            }
        }

        return $"<color=#{hex}>[{item.rarity}] {item.itemName}</color>  {effects}";
    }

    private static string FormatSlot(PieceType type, EquipmentInstance item)
    {
        if (item == null) return "<color=#808898>（空き）</color>";

        string text = FormatItem(item);
        if (type != PieceType.Knight && IsOnlyKnightEffects(item))
            text += "\n<color=#FF8080>※この駒では効果なし</color>";

        return text;
    }

    // 装備の効果が全て、ナイト専用の効果（距離ボーナス・突進距離）だけか
    private static bool IsOnlyKnightEffects(EquipmentInstance item)
    {
        if (item.bonuses == null || item.bonuses.Count == 0) return false;
        foreach (var bonus in item.bonuses)
            if (bonus.statType != EquipmentStatType.DistanceBonusRate && bonus.statType != EquipmentStatType.DashRangeBonus) return false;
        return true;
    }

    // 感知レベルに応じて、次の階の敵の情報を開示する（未開示は「？」）
    private string BuildNextFloorInfo()
    {
        const string Unknown = "？ <color=#8890A0>（感知装備で判明）</color>";
        const string UnknownReinforcement = "？ <color=#8890A0>（感知Lv3で判明）</color>";

        int level = Mathf.Clamp(bootstrapper.GetSenseLevel(), 0, RunState.MaxSenseLevel);
        string senseNote = bootstrapper.IsSenseLevelOverridden
            ? "<color=#FF8080>（確認用に固定中）</color>"
            : "<color=#8890A0>（スキル「感知」のレベル。上げるほど次の階の情報が増える）</color>";

        var sb = new StringBuilder();
        string bossRank = EnemyNames.GetBossRankName(RunState.CurrentFloor, bootstrapper.BossFloorInterval, bootstrapper.FinalFloor);
        string bossSuffix = string.IsNullOrEmpty(bossRank) ? "" : $" <color=#FF6060>（{bossRank}階）</color>";
        sb.Append($"<color=#FFE060><size=120%>次の階: {RunState.CurrentFloor}F</size></color>{bossSuffix}\n");
        sb.Append($"感知レベル: Lv{level}  {senseNote}\n");

        var plan = RunState.NextEncounter;
        if (plan == null || plan.enemies == null)
        {
            sb.Append("敵の情報なし");
            return sb.ToString();
        }

        sb.Append($"敵の数: {plan.enemies.Count}体（初期配置）\n");
        sb.Append("種類: ").Append(level >= 1 ? BuildComposition(plan) : Unknown).Append('\n');
        sb.Append("配置: ").Append(level >= 2 ? "右の図" : Unknown).Append('\n');
        if (level >= 3)
            sb.Append(BuildReinforcementSummary(plan)).Append('\n');
        else
            sb.Append("増援: ").Append(UnknownReinforcement).Append('\n');
        if (level >= 3)
            sb.Append("詳細:\n").Append(BuildDetails(plan));
        else
            sb.Append("詳細: ").Append(Unknown);

        return sb.ToString();
    }

    // 感知Lv3：増援の総数と出現のタイミング（例：「増援: 計4体（Turn 4 から 3ターンごとに 1体）」）
    private static string BuildReinforcementSummary(EncounterPlan plan)
    {
        var waves = plan.reinforcementWaves;
        if (waves == null || waves.Count == 0) return "増援: なし";

        int total = 0;
        foreach (var wave in waves) total += wave.entries != null ? wave.entries.Count : 0;
        if (total == 0) return "増援: なし";

        int first = waves[0].spawnTurn;
        int perWave = waves[0].entries.Count;

        // 後のウェーブが強化される場合（ドロップ品質の加算がある、または最初のウェーブよりHPが大きい）だけ注記する
        int firstHp = perWave > 0 ? waves[0].entries[0].hp : 0;
        bool stronger = false;
        foreach (var wave in waves)
        {
            if (wave.entries == null) continue;
            foreach (var entry in wave.entries)
            {
                if (entry.dropTierBonus > 0 || entry.hp > firstHp) stronger = true;
            }
        }
        string suffix = stronger ? "（後の増援ほど強く、ドロップも良くなる）" : "";

        if (waves.Count == 1) return $"増援: 計{total}体（Turn {first} に {perWave}体）{suffix}";

        int interval = waves[1].spawnTurn - waves[0].spawnTurn;
        return $"増援: 計{total}体（Turn {first} から {interval}ターンごとに {perWave}体）{suffix}";
    }

    private string BuildComposition(EncounterPlan plan)
    {
        var order = new List<EnemyArchetype>();
        var counts = new Dictionary<EnemyArchetype, int>();

        foreach (var enemy in plan.enemies)
        {
            if (!counts.ContainsKey(enemy.archetype))
            {
                counts[enemy.archetype] = 0;
                order.Add(enemy.archetype);
            }
            counts[enemy.archetype]++;
        }

        var parts = new List<string>();
        foreach (var archetype in order)
            parts.Add($"<nobr>{EnemyName(plan, archetype)}×{counts[archetype]}</nobr>");

        return string.Join(" / ", parts);
    }

    // 同じ種類・同じHP・同じ攻撃力の敵を1行にまとめる。
    // 例：「スカウト×2: HP6 / キング3・駒3ダメージ / 追跡 / ドロップ品質 低」
    private string BuildDetails(EncounterPlan plan)
    {
        var order = new List<(EnemyArchetype archetype, int hp, int attack)>();
        var counts = new Dictionary<(EnemyArchetype archetype, int hp, int attack), int>();

        foreach (var enemy in plan.enemies)
        {
            var key = (enemy.archetype, enemy.hp, enemy.attack);
            if (!counts.ContainsKey(key))
            {
                counts[key] = 0;
                order.Add(key);
            }
            counts[key]++;
        }

        var lines = new List<string>();
        foreach (var key in order)
        {
            int kingDamage = bootstrapper.GetEnemyKingDamage(key.archetype);
            string kingText = kingDamage < 0 ? "キング？" : $"キング{kingDamage}";
            int qualityTier = bootstrapper.GetEnemyDropQualityTier(key.archetype); // スキルの加算を含む
            string quality = qualityTier >= 3 ? "高" : qualityTier == 2 ? "中" : "低";

            lines.Add($"<nobr>{EnemyName(plan, key.archetype)}×{counts[key]}: HP{key.hp} / {kingText}・駒{key.attack}ダメージ / {GetEnemyBehaviorName(key.archetype)} / ドロップ品質 {quality}</nobr>");
        }

        return string.Join("\n", lines);
    }

    private static string GetEnemyBehaviorName(EnemyArchetype archetype)
    {
        switch (archetype)
        {
            case EnemyArchetype.Boss:      return "直進";
            case EnemyArchetype.Scout:     return "追跡";
            case EnemyArchetype.Retreater: return "後退";
            case EnemyArchetype.Assault:   return "突進";
            case EnemyArchetype.Archer:    return "射撃";
            default:                       return "？";
        }
    }

    // ボスの呼び名は階によって変わる（小ボス／中ボス／ラスボス）ため、計画の階数から決める
    private string EnemyName(EncounterPlan plan, EnemyArchetype archetype)
    {
        return EnemyNames.GetDisplayName(archetype, plan.floorNumber, bootstrapper.BossFloorInterval, bootstrapper.FinalFloor);
    }

    // ---------------------------------------------------------------
    // UI生成ヘルパー
    // ---------------------------------------------------------------

    private static RectTransform CreateRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go.GetComponent<RectTransform>();
    }

    private static void Stretch(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax)
    {
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    private static void AddLayoutHeight(GameObject go, float height)
    {
        var layout = go.AddComponent<LayoutElement>();
        layout.minHeight = height;
        layout.preferredHeight = height;
    }

    private TextMeshProUGUI CreateText(string name, Transform parent, string text, float size,
        TextAlignmentOptions alignment, Color color, bool autoSize)
    {
        var rt = CreateRect(name, parent);
        var tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null) tmp.font = font;
        tmp.richText = true;
        tmp.fontSize = size;
        tmp.alignment = alignment;
        tmp.color = color;
        tmp.raycastTarget = false;
        if (autoSize)
        {
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = Mathf.Max(12f, size * 0.6f);
            tmp.fontSizeMax = size;
        }
        tmp.text = text;
        return tmp;
    }

    private Button CreateButton(string name, Transform parent, out TextMeshProUGUI label, out Image image,
        Color color, float fontSize)
    {
        var rt = CreateRect(name, parent);
        image = rt.gameObject.AddComponent<Image>();
        image.color = color;

        var button = rt.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        rt.gameObject.AddComponent<UIFocusOutline>(); // キーボードで選択中の縁取り

        label = CreateText("Label", rt, "", fontSize, TextAlignmentOptions.MidlineLeft, Color.white, true);
        Stretch(label.rectTransform, Vector2.zero, Vector2.one);
        label.rectTransform.offsetMin = new Vector2(10f, 6f);
        label.rectTransform.offsetMax = new Vector2(-10f, -6f);

        return button;
    }
}