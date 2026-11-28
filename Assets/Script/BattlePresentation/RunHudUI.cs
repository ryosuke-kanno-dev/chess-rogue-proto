using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Chebyss.Battle;

// 戦闘中の階数表示（画面左上）とコイン表示（画面右上）。UIは実行時にコードで生成する。ボス階では階の種類も表示する。
public class RunHudUI : MonoBehaviour
{
    private BattleBootstrapper bootstrapper;
    private TMP_FontAsset font;
    private TextMeshProUGUI floorText;
    private TextMeshProUGUI placementHintText;
    private TextMeshProUGUI reinforcementText;
    private TextMeshProUGUI coinText;
    private TextMeshProUGUI elapsedText;
    private int lastShownSecond = -1;
    private string lastReinforcementMessage;
    private bool lastPlacementPhase = true;
    private int? lastSelectedInstanceId;
    private bool hintInitialized;
    private int lastShownFloor = -1;
    private int lastShownCoins = -1;

    public void Initialize(BattleBootstrapper bootstrapper, TMP_FontAsset font)
    {
        this.bootstrapper = bootstrapper;
        this.font = font;
        BuildUI();
        Refresh();
        RefreshCoins();

        // キー設定が変わったら、配置フェーズの案内を作り直す
        KeyBindings.Changed += OnKeyBindingsChanged;
    }

    void Update()
    {
        // ランの経過時間（結果画面が開いている間は進めない）
        if (bootstrapper.RunEnd == null || !bootstrapper.RunEnd.IsOpen)
            RunState.AddElapsedSeconds(Time.unscaledDeltaTime);
        RefreshElapsed();

        // 階が進んだとき（PrepareNextFloor後など）だけ更新する
        if (floorText != null && RunState.CurrentFloor != lastShownFloor) Refresh();

        // コインが変わったときだけ更新する
        RefreshCoins();

        // 配置フェーズ中だけ案内を出す（バトル開始で非表示にする）。選択状況に応じて文言を切り替える。
        if (placementHintText != null)
        {
            bool phase = bootstrapper.IsPlacementPhase;
            if (phase != lastPlacementPhase)
            {
                lastPlacementPhase = phase;
                placementHintText.gameObject.SetActive(phase);
            }

            if (phase)
            {
                var selected = GetSelectedInstanceId();
                if (!hintInitialized || selected != lastSelectedInstanceId)
                {
                    hintInitialized = true;
                    lastSelectedInstanceId = selected;
                    placementHintText.text = BuildHintText(selected);
                }
            }
        }

        UpdateReinforcementText();
    }

    // 増援の表示（バトル中で、未出現の増援があるときだけ）。残りターン、または出現予告の体数と、未出現の残り体数を出す。
    private void UpdateReinforcementText()
    {
        if (reinforcementText == null) return;

        string message = null;

        if (!bootstrapper.IsPlacementPhase)
        {
            var turnController = bootstrapper.TurnController;
            var scheduler = turnController != null ? turnController.Reinforcements : null;
            var board = bootstrapper.Board;

            if (scheduler != null && scheduler.HasPending && board != null)
            {
                int turnsLeft = scheduler.NextSpawnTurn - board.CurrentTurn;
                int remaining = scheduler.RemainingUnits;
                if (turnsLeft >= 2)
                {
                    message = $"増援まで {turnsLeft}ターン　残り{remaining}体";
                }
                else if (turnsLeft == 1)
                {
                    var warning = scheduler.PeekWarning(board);
                    message = warning.HasValue
                        ? $"<color=#FF8040>次のターンに増援 {warning.Value.cells.Count}体が出現！</color>　残り{remaining}体"
                        : $"<color=#FF8040>次のターンに増援が出現！</color>　残り{remaining}体";
                }
            }
        }

        if (message == lastReinforcementMessage) return;
        lastReinforcementMessage = message;

        reinforcementText.gameObject.SetActive(message != null);
        if (message != null) reinforcementText.text = message;
    }

    private void OnKeyBindingsChanged()
    {
        hintInitialized = false;
    }

    void OnDestroy()
    {
        KeyBindings.Changed -= OnKeyBindingsChanged;
    }

    private int? GetSelectedInstanceId()
    {
        var input = bootstrapper.PlacementInput;
        return input != null ? input.SelectedInstanceId : null;
    }

    private string BuildHintText(int? selected)
    {
        if (!selected.HasValue)
            return $"配置フェーズ：駒をドラッグ、または駒をクリックしてからマスをクリックして配置　／　準備ができたら「配置完了」を押す　／ キーボード：{KeyBindings.GetLabel(GameAction.NextPiece)} で駒を選ぶ";

        return $"{bootstrapper.GetRosterDisplayName(selected.Value)}を選択中：置きたいマスをクリック、または {KeyBindings.GetMoveLabel()} でカーソルを動かして {KeyBindings.GetLabel(GameAction.Confirm)}（右クリック／{KeyBindings.GetLabel(GameAction.Cancel)} で選択解除）";
    }

    private void BuildUI()
    {
        var canvasObject = new GameObject("RunHudCanvas", typeof(RectTransform));

        var canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 40;

        var scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        var textObject = new GameObject("FloorText", typeof(RectTransform));
        textObject.transform.SetParent(canvasObject.transform, false);

        var rt = textObject.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(24f, -20f);
        rt.sizeDelta = new Vector2(420f, 110f);

        floorText = textObject.AddComponent<TextMeshProUGUI>();
        if (font != null) floorText.font = font;
        floorText.richText = true;
        floorText.fontSize = 44f;
        floorText.fontStyle = FontStyles.Bold;
        floorText.alignment = TextAlignmentOptions.TopLeft;
        floorText.color = Color.white;
        floorText.raycastTarget = false;

        // 画面右上（「設定」ボタンの下）のコイン表示
        var coinObject = new GameObject("CoinText", typeof(RectTransform));
        coinObject.transform.SetParent(canvasObject.transform, false);

        var coinRect = coinObject.GetComponent<RectTransform>();
        coinRect.anchorMin = new Vector2(1f, 1f);
        coinRect.anchorMax = new Vector2(1f, 1f);
        coinRect.pivot = new Vector2(1f, 1f);
        coinRect.anchoredPosition = new Vector2(-24f, -92f);
        coinRect.sizeDelta = new Vector2(320f, 40f);

        coinText = coinObject.AddComponent<TextMeshProUGUI>();
        if (font != null) coinText.font = font;
        coinText.richText = true;
        coinText.fontSize = 28f;
        coinText.alignment = TextAlignmentOptions.MidlineRight;
        coinText.color = new Color(1f, 0.9f, 0.4f);
        coinText.raycastTarget = false;

        // 画面右上（コインの表示の下）の経過時間
        var elapsedObject = new GameObject("ElapsedText", typeof(RectTransform));
        elapsedObject.transform.SetParent(canvasObject.transform, false);

        var elapsedRect = elapsedObject.GetComponent<RectTransform>();
        elapsedRect.anchorMin = new Vector2(1f, 1f);
        elapsedRect.anchorMax = new Vector2(1f, 1f);
        elapsedRect.pivot = new Vector2(1f, 1f);
        elapsedRect.anchoredPosition = new Vector2(-24f, -132f);
        elapsedRect.sizeDelta = new Vector2(320f, 36f);

        elapsedText = elapsedObject.AddComponent<TextMeshProUGUI>();
        if (font != null) elapsedText.font = font;
        elapsedText.richText = true;
        elapsedText.fontSize = 26f;
        elapsedText.alignment = TextAlignmentOptions.MidlineRight;
        elapsedText.color = new Color(0.85f, 0.9f, 1f);
        elapsedText.raycastTarget = false;

        // FloorTextの下に置く配置フェーズの案内（小さめの文字）
        var hintObject = new GameObject("PlacementHintText", typeof(RectTransform));
        hintObject.transform.SetParent(canvasObject.transform, false);

        var hintRect = hintObject.GetComponent<RectTransform>();
        hintRect.anchorMin = new Vector2(0f, 1f);
        hintRect.anchorMax = new Vector2(0f, 1f);
        hintRect.pivot = new Vector2(0f, 1f);
        hintRect.anchoredPosition = new Vector2(24f, -135f);
        hintRect.sizeDelta = new Vector2(1500f, 40f);

        placementHintText = hintObject.AddComponent<TextMeshProUGUI>();
        if (font != null) placementHintText.font = font;
        placementHintText.richText = true;
        placementHintText.fontSize = 24f;
        placementHintText.alignment = TextAlignmentOptions.TopLeft;
        placementHintText.color = new Color(0.85f, 0.9f, 1f);
        placementHintText.raycastTarget = false;
        placementHintText.text = BuildHintText(GetSelectedInstanceId());
        hintInitialized = true;
        lastSelectedInstanceId = GetSelectedInstanceId();

        lastPlacementPhase = bootstrapper.IsPlacementPhase;
        hintObject.SetActive(lastPlacementPhase);

        // 増援の表示（FloorTextの下。配置フェーズの案内と同じ位置だが、配置フェーズ中は表示しないため重ならない）
        var reinforcementObject = new GameObject("ReinforcementText", typeof(RectTransform));
        reinforcementObject.transform.SetParent(canvasObject.transform, false);

        var reinforcementRect = reinforcementObject.GetComponent<RectTransform>();
        reinforcementRect.anchorMin = new Vector2(0f, 1f);
        reinforcementRect.anchorMax = new Vector2(0f, 1f);
        reinforcementRect.pivot = new Vector2(0f, 1f);
        reinforcementRect.anchoredPosition = new Vector2(24f, -135f);
        reinforcementRect.sizeDelta = new Vector2(900f, 44f);

        reinforcementText = reinforcementObject.AddComponent<TextMeshProUGUI>();
        if (font != null) reinforcementText.font = font;
        reinforcementText.richText = true;
        reinforcementText.fontSize = 28f;
        reinforcementText.fontStyle = FontStyles.Bold;
        reinforcementText.alignment = TextAlignmentOptions.TopLeft;
        reinforcementText.color = new Color(1f, 0.9f, 0.7f);
        reinforcementText.raycastTarget = false;
        reinforcementObject.SetActive(false);
    }

    private void Refresh()
    {
        int floor = RunState.CurrentFloor;
        lastShownFloor = floor;

        string text = $"{floor}F / {bootstrapper.TotalFloors}F";

        string rank = EnemyNames.GetBossRankName(floor, bootstrapper.BossFloorInterval, bootstrapper.FinalFloor);
        if (!string.IsNullOrEmpty(rank))
            text += $"\n<size=70%><color=#FF6060>{rank}階</color></size>";

        floorText.text = text;
    }

    // 経過時間の表示。表示している秒が変わったときだけ更新する。
    private void RefreshElapsed()
    {
        if (elapsedText == null) return;

        int second = (int)RunState.ElapsedSeconds;
        if (second == lastShownSecond) return;

        lastShownSecond = second;
        elapsedText.text = $"経過 {TimeDisplay.Format(RunState.ElapsedSeconds)}";
    }

    // コインの表示。値が変わったときだけ更新する。
    private void RefreshCoins()
    {
        if (coinText == null || bootstrapper == null) return;

        int coins = bootstrapper.DisplayCoins;
        if (coins == lastShownCoins) return;

        lastShownCoins = coins;
        coinText.text = $"コイン {coins}";
    }
}