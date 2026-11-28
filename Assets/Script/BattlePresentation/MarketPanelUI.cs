using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Chebyss.Battle;

// 市場の画面（駒と装備をコインで買う）。装備画面の「市場」ボタンから開く。UIはすべて実行時にコードで生成する。
public class MarketPanelUI : MonoBehaviour
{
    // 開いている間はtrue。閉じる操作と同じフレームの入力が漏れないよう、falseに戻るのはフレームの終わり（LateUpdate）。
    public static bool IsOpen { get; private set; }

    private static readonly Color CardColor = new Color(0.14f, 0.15f, 0.21f, 1f);
    private static readonly Color SoldCardColor = new Color(0.09f, 0.09f, 0.12f, 1f);
    private static readonly Color BuyButtonColor = new Color(0.15f, 0.40f, 0.25f, 1f);
    private static readonly Color PanelButtonColor = new Color(0.22f, 0.24f, 0.32f, 1f);
    private static readonly Color RerollButtonColor = new Color(0.30f, 0.26f, 0.12f, 1f);
    private static readonly Color PriceColor = new Color(1f, 0.9f, 0.4f);
    private static readonly Color ShortPriceColor = new Color(1f, 0.4f, 0.4f);
    private static readonly Color SoldTextColor = new Color(0.5f, 0.52f, 0.58f);
    private static readonly Color MessageColor = new Color(1f, 0.9f, 0.6f);

    private class CardView
    {
        public int offerIndex;
        public GameObject root;
        public Image background;
        public TextMeshProUGUI priceText;
        public Button buyButton;
        public TextMeshProUGUI buyLabel;
    }

    private BattleBootstrapper bootstrapper;
    private TMP_FontAsset font;

    private GameObject canvasObject;
    private RectTransform pieceArea;
    private RectTransform equipmentArea;
    private TextMeshProUGUI infoText;
    private TextMeshProUGUI messageText;
    private TextMeshProUGUI hintText;
    private Button closeButton;
    private Button rerollButton;
    private TextMeshProUGUI rerollLabel;

    private readonly List<CardView> cards = new List<CardView>();

    private bool closeRequested;
    private int openedFrame = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        IsOpen = false;
    }

    public void Initialize(BattleBootstrapper bootstrapper, TMP_FontAsset font)
    {
        this.bootstrapper = bootstrapper;
        this.font = font;

        BuildUI();
        RefreshHint();

        KeyBindings.Changed += RefreshHint;
    }

    void OnDestroy()
    {
        KeyBindings.Changed -= RefreshHint;
        IsOpen = false;
    }

    public void Open()
    {
        if (canvasObject == null) return;

        closeRequested = false;
        IsOpen = true;
        openedFrame = Time.frameCount;

        canvasObject.SetActive(true);
        SetMessage("");
        RebuildCards();
        Refresh();
        RefreshHint();

        if (RunState.Roster.Count >= RunState.MaxRosterSize && HasUnsoldPiece())
            SetMessage($"名簿がいっぱいです（{RunState.MaxRosterSize}体まで）");

        // 最初に押せる購入ボタン（なければ「閉じる」）を選択状態にする
        GameObject target = closeButton.gameObject;
        foreach (var card in cards)
        {
            if (card.buyButton.interactable)
            {
                target = card.buyButton.gameObject;
                break;
            }
        }

        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(target);
    }

    public void Close()
    {
        if (!IsOpen) return;

        canvasObject.SetActive(false);
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);

        closeRequested = true; // IsOpenはフレームの終わりにfalseへ戻す
    }

    void Update()
    {
        if (!IsOpen || closeRequested) return;

        // キー設定画面を開いている間は、何もしない
        if (BattleSettingsPanelUI.IsOpen) return;

        // 開いたフレームの入力は無視する
        if (Time.frameCount <= openedFrame) return;

        if (KeyBindings.WasPressed(GameAction.Cancel))
        {
            Close();
            return;
        }

        EnsureSelectionAlive();
    }

    void LateUpdate()
    {
        if (closeRequested)
        {
            closeRequested = false;
            IsOpen = false;
        }
    }

    // ---------------------------------------------------------------
    // 操作
    // ---------------------------------------------------------------

    private void OnBuyClicked(int offerIndex)
    {
        var market = RunState.Market;
        if (market == null || offerIndex < 0 || offerIndex >= market.offers.Count) return;

        var offer = market.offers[offerIndex];
        int price = offer.price;
        bool isPiece = offer.kind == MarketOfferKind.Piece;
        string offerName = isPiece ? RosterNames.GetTypeName(offer.pieceType) : (offer.item != null ? offer.item.itemName : "");

        var result = MarketService.TryBuy(offerIndex);

        switch (result)
        {
            case MarketBuyResult.Success:
            {
                string message = $"{offerName}を購入しました（-{price}コイン）";
                if (isPiece && RunState.Roster.Count > 0)
                {
                    var added = RunState.Roster[RunState.Roster.Count - 1];
                    message += added.isDeployed ? "　出撃になりました" : "　控えになりました（出撃枠がいっぱい）";
                }
                SetMessage(message);
                break;
            }
            case MarketBuyResult.NotEnoughCoins:
                SetMessage("コインが足りません");
                break;
            case MarketBuyResult.RosterFull:
                SetMessage($"名簿がいっぱいです（{RunState.MaxRosterSize}体まで）");
                break;
            case MarketBuyResult.AlreadySold:
                SetMessage("売り切れです");
                break;
            default:
                return;
        }

        Refresh();
        EnsureSelectionAlive();
    }

    private void OnRerollClicked()
    {
        int cost = bootstrapper.GetMarketRerollCost();

        if (bootstrapper.TryRerollMarket())
        {
            RebuildCards();
            SetMessage($"品揃えを入れ替えました（-{cost}コイン）");
        }
        else
        {
            SetMessage("コインが足りません");
        }

        Refresh();
        EnsureSelectionAlive();
    }

    // 選択中のボタンが無い・押せなくなったときは、「閉じる」を選択状態にして、キーボードの選択が途切れないようにする
    private void EnsureSelectionAlive()
    {
        var eventSystem = EventSystem.current;
        if (eventSystem == null || closeButton == null) return;

        var current = eventSystem.currentSelectedGameObject;
        if (current != null && current.activeInHierarchy)
        {
            var selectable = current.GetComponent<Selectable>();
            if (selectable == null || selectable.IsInteractable()) return;
        }

        eventSystem.SetSelectedGameObject(closeButton.gameObject);
    }

    private bool HasUnsoldPiece()
    {
        var market = RunState.Market;
        if (market == null) return false;

        foreach (var offer in market.offers)
        {
            if (offer.kind == MarketOfferKind.Piece && !offer.sold) return true;
        }
        return false;
    }

    private void SetMessage(string text)
    {
        if (messageText != null) messageText.text = text;
    }

    // ---------------------------------------------------------------
    // 表示
    // ---------------------------------------------------------------

    private void RebuildCards()
    {
        foreach (var card in cards)
        {
            if (card.root == null) continue;
            card.root.SetActive(false); // Destroyは遅延されるため、先に無効化する
            Destroy(card.root);
        }
        cards.Clear();

        var market = bootstrapper.EnsureMarket();
        if (market == null) return;

        int pieceCount = 0;
        int equipmentCount = 0;
        foreach (var offer in market.offers)
        {
            if (offer.kind == MarketOfferKind.Piece) pieceCount++;
            else equipmentCount++;
        }

        int pieceColumns = Mathf.Max(3, pieceCount);
        int equipmentColumns = Mathf.Max(4, equipmentCount);
        int pieceIndex = 0;
        int equipmentIndex = 0;

        for (int i = 0; i < market.offers.Count; i++)
        {
            var offer = market.offers[i];
            if (offer.kind == MarketOfferKind.Piece)
                cards.Add(CreateCard(pieceArea, i, offer, pieceIndex++, pieceColumns));
            else
                cards.Add(CreateCard(equipmentArea, i, offer, equipmentIndex++, equipmentColumns));
        }
    }

    private CardView CreateCard(RectTransform area, int offerIndex, MarketOffer offer, int slot, int columns)
    {
        var rect = CreateRect($"MarketCard_{offerIndex}", area);
        Stretch(rect, new Vector2(slot / (float)columns, 0f), new Vector2((slot + 1f) / columns, 1f));
        rect.offsetMin = new Vector2(6f, 4f);
        rect.offsetMax = new Vector2(-6f, -4f);

        var background = rect.gameObject.AddComponent<Image>();
        background.color = CardColor;
        background.raycastTarget = false;

        string title;
        string body;
        if (offer.kind == MarketOfferKind.Piece)
        {
            title = RosterNames.GetTypeName(offer.pieceType);
            body = $"HP {bootstrapper.GetPlayerBaseHp(offer.pieceType)}　攻撃力 {bootstrapper.GetPlayerBaseAttack(offer.pieceType)}\n" +
                   GetPieceDescription(offer.pieceType);
        }
        else
        {
            var item = offer.item;
            string hex = item != null ? ColorUtility.ToHtmlStringRGB(BoardDropMarker.GetRarityColor(item.rarity)) : "FFFFFF";
            title = item != null ? $"<color=#{hex}>[{item.rarity}] {item.itemName}</color>" : "";

            var effects = new StringBuilder();
            if (item != null && item.bonuses != null)
            {
                foreach (var bonus in item.bonuses)
                {
                    if (effects.Length > 0) effects.Append(' ');
                    effects.Append("<nobr>").Append(BattleEquipmentGenerator.FormatBonus(bonus)).Append("</nobr>");
                }
            }
            body = effects.ToString();
        }

        var titleText = CreateText("CardTitle", rect, title, 28f, TextAlignmentOptions.TopLeft, Color.white, true);
        Stretch(titleText.rectTransform, new Vector2(0.04f, 0.76f), new Vector2(0.96f, 0.98f));

        var bodyText = CreateText("CardBody", rect, body, 22f, TextAlignmentOptions.TopLeft, new Color(0.85f, 0.88f, 0.95f), true);
        Stretch(bodyText.rectTransform, new Vector2(0.04f, 0.34f), new Vector2(0.96f, 0.76f));

        var priceText = CreateText("CardPrice", rect, "", 26f, TextAlignmentOptions.Center, PriceColor, true);
        Stretch(priceText.rectTransform, new Vector2(0.04f, 0.20f), new Vector2(0.96f, 0.33f));

        var buyButton = CreateButton("BuyButton", rect, "購入", BuyButtonColor, 26f, out var buyLabel);
        Stretch(buyButton.GetComponent<RectTransform>(), new Vector2(0.10f, 0.03f), new Vector2(0.90f, 0.19f));
        int captured = offerIndex;
        buyButton.onClick.AddListener(() => OnBuyClicked(captured));

        return new CardView
        {
            offerIndex = offerIndex,
            root = rect.gameObject,
            background = background,
            priceText = priceText,
            buyButton = buyButton,
            buyLabel = buyLabel
        };
    }

    private string GetPieceDescription(PieceType type)
    {
        switch (type)
        {
            case PieceType.Knight: return "L字に突進。装備で突進距離が伸びる";
            case PieceType.Rook:   return "縦横の直線。当たると吹き飛ばしの確率";
            case PieceType.Bishop: return "斜めの直線。当たるとスロウ";
            case PieceType.Pawn:   return "前に進む。経験値で★2に進化";
            case PieceType.Queen:
                int range = bootstrapper.GetQueenRange();
                return range > 0 ? $"縦横斜め {range}マス" : "縦横斜め 無制限";
            default:               return "";
        }
    }

    private void Refresh()
    {
        if (infoText != null)
            infoText.text = $"コイン: {RunState.Coins}　出撃枠 {RunState.DeployedCount}/{RunState.DeploymentSlots}";

        int rerollCost = bootstrapper.GetMarketRerollCost();
        rerollLabel.text = $"品揃えを入れ替える（{rerollCost}コイン）";
        rerollButton.interactable = RunState.Market != null && RunState.Coins >= rerollCost;

        var market = RunState.Market;
        if (market == null) return;

        bool rosterFull = RunState.Roster.Count >= RunState.MaxRosterSize;

        foreach (var card in cards)
        {
            if (card.offerIndex < 0 || card.offerIndex >= market.offers.Count) continue;

            var offer = market.offers[card.offerIndex];
            bool affordable = RunState.Coins >= offer.price;

            if (offer.sold)
            {
                card.background.color = SoldCardColor;
                card.priceText.text = "売り切れ";
                card.priceText.color = SoldTextColor;
                card.buyLabel.text = "売り切れ";
                card.buyButton.interactable = false;
                continue;
            }

            card.background.color = CardColor;
            card.priceText.text = $"{offer.price}コイン";
            card.priceText.color = affordable ? PriceColor : ShortPriceColor;
            card.buyLabel.text = "購入";

            bool blockedByRoster = offer.kind == MarketOfferKind.Piece && rosterFull;
            card.buyButton.interactable = affordable && !blockedByRoster;
        }
    }

    private void RefreshHint()
    {
        if (hintText == null) return;
        hintText.text = $"[矢印] 選ぶ　[Enter] 決定　[{KeyBindings.GetLabel(GameAction.Cancel)}] 閉じる";
    }

    // ---------------------------------------------------------------
    // UI生成
    // ---------------------------------------------------------------

    private void BuildUI()
    {
        canvasObject = new GameObject("MarketCanvas", typeof(RectTransform));

        var canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 92;

        var scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        canvasObject.AddComponent<GraphicRaycaster>();

        var root = canvasObject.GetComponent<RectTransform>();

        var background = CreateRect("MarketBackground", root);
        Stretch(background, Vector2.zero, Vector2.one);
        var backgroundImage = background.gameObject.AddComponent<Image>();
        backgroundImage.color = new Color(0.05f, 0.05f, 0.09f, 1f);
        backgroundImage.raycastTarget = true;

        var title = CreateText("MarketTitleText", root, "市場", 54f, TextAlignmentOptions.Center, Color.white, false);
        Stretch(title.rectTransform, new Vector2(0.40f, 0.90f), new Vector2(0.60f, 0.98f));

        infoText = CreateText("MarketInfoText", root, "", 34f, TextAlignmentOptions.MidlineLeft, PriceColor, true);
        Stretch(infoText.rectTransform, new Vector2(0.02f, 0.91f), new Vector2(0.38f, 0.98f));

        rerollButton = CreateButton("RerollButton", root, "", RerollButtonColor, 26f, out rerollLabel);
        Stretch(rerollButton.GetComponent<RectTransform>(), new Vector2(0.56f, 0.90f), new Vector2(0.78f, 0.97f));
        rerollButton.onClick.AddListener(OnRerollClicked);

        closeButton = CreateButton("CloseButton", root, "閉じる", PanelButtonColor, 30f, out _);
        Stretch(closeButton.GetComponent<RectTransform>(), new Vector2(0.80f, 0.90f), new Vector2(0.90f, 0.97f));
        closeButton.onClick.AddListener(Close);

        var pieceHeader = CreateText("PieceHeader", root, "駒", 34f, TextAlignmentOptions.MidlineLeft, new Color(0.9f, 0.9f, 1f), false);
        pieceHeader.fontStyle = FontStyles.Bold;
        Stretch(pieceHeader.rectTransform, new Vector2(0.03f, 0.845f), new Vector2(0.30f, 0.895f));

        pieceArea = CreateRect("PieceArea", root);
        Stretch(pieceArea, new Vector2(0.03f, 0.50f), new Vector2(0.97f, 0.84f));

        var equipmentHeader = CreateText("EquipmentHeader", root, "装備", 34f, TextAlignmentOptions.MidlineLeft, new Color(0.9f, 0.9f, 1f), false);
        equipmentHeader.fontStyle = FontStyles.Bold;
        Stretch(equipmentHeader.rectTransform, new Vector2(0.03f, 0.445f), new Vector2(0.30f, 0.495f));

        equipmentArea = CreateRect("EquipmentArea", root);
        Stretch(equipmentArea, new Vector2(0.03f, 0.135f), new Vector2(0.97f, 0.44f));

        messageText = CreateText("MarketMessageText", root, "", 26f, TextAlignmentOptions.MidlineLeft, MessageColor, true);
        Stretch(messageText.rectTransform, new Vector2(0.03f, 0.07f), new Vector2(0.97f, 0.13f));

        hintText = CreateText("MarketKeyHintText", root, "", 24f, TextAlignmentOptions.Center, new Color(0.75f, 0.78f, 0.88f), true);
        Stretch(hintText.rectTransform, new Vector2(0.03f, 0.015f), new Vector2(0.97f, 0.065f));

        canvasObject.SetActive(false);
    }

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
            tmp.fontSizeMin = Mathf.Max(12f, size * 0.5f);
            tmp.fontSizeMax = size;
        }
        tmp.text = text;
        return tmp;
    }

    private Button CreateButton(string name, Transform parent, string text, Color color, float fontSize,
        out TextMeshProUGUI label)
    {
        var rt = CreateRect(name, parent);
        var image = rt.gameObject.AddComponent<Image>();
        image.color = color;

        var button = rt.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        rt.gameObject.AddComponent<UIFocusOutline>(); // キーボードで選択中の縁取り

        label = CreateText("Label", rt, text, fontSize, TextAlignmentOptions.Center, Color.white, true);
        Stretch(label.rectTransform, Vector2.zero, Vector2.one);
        label.rectTransform.offsetMin = new Vector2(6f, 4f);
        label.rectTransform.offsetMax = new Vector2(-6f, -4f);

        return button;
    }
}
