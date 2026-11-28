using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using Chebyss.Battle;

// 危険マスの設定
[Serializable]
public class EnemyThreatSettings
{
    [Tooltip("斜線の色")]
    public Color color = new Color(1f, 0.9f, 0.2f, 1f);
    [Tooltip("狙う敵が1体のマスの透明度（1=不透明）")]
    [Range(0f, 1f)] public float alphaSingle = 0.35f;
    [Tooltip("狙う敵が2体のマスの透明度")]
    [Range(0f, 1f)] public float alphaDouble = 0.55f;
    [Tooltip("狙う敵が3体以上のマスの透明度")]
    [Range(0f, 1f)] public float alphaTriple = 0.75f;
    [Tooltip("縞の間隔（マス幅を1としたときの値）。0.25なら1マスに4本")]
    [Min(0.05f)] public float stripeSpacing = 0.25f;
    [Tooltip("マスの表面からの高さ。敵の予告の枠（0.03）より下にする")]
    public float yOffset = 0.012f;
}

// 危険マス（次の敵ターンに、そこに駒がいると攻撃されるかもしれないマス）の斜線の重ね描き。
// 表示は3種類で、同じ見た目（斜線）。集合だけが異なる。
//   1. 自分の駒を選択中（プレイヤーターン）：その駒の移動可能マスのうち、危険なマス
//   2. 敵にマウスホバー／キーボードカーソル：その敵1体の危険マス
//   3. ToggleThreatAll（初期OFF・保存しない）：全敵の危険マス
// マスの色（BoardTile）は変えず、別オブジェクトのクアッドを使う。再計算は、盤面の変化・
// 選択／ホバー対象の変化のときだけ（毎フレームは、軽い変化検知のみ）。
public class EnemyThreatDisplay : MonoBehaviour
{
    private const int MaxQuads = 64;
    private const float CellFill = 0.94f;
    private const int TextureSize = 64;

    private BattleBootstrapper bootstrapper;
    private BoardGenerator boardGenerator;
    private EnemyThreatSettings settings;
    private EnemyThreatCalculator calculator;

    private readonly List<GameObject> quadPool = new List<GameObject>();
    private readonly List<MeshRenderer> quadRenderers = new List<MeshRenderer>();
    private Material[] levelMaterials; // 狙う敵が1体／2体／3体以上
    private Texture2D stripeTexture;

    private TileHighlightController highlightController;
    private Camera mainCamera;

    private bool showAll;
    private bool wasVisible;
    private bool forceRebuild;
    private int lastSignature;
    private Vector2Int? lastHoverEnemy;
    private Vector2Int? lastSelected;
    private EnemyThreatMap map;
    private int shownCount;

    public void Initialize(BattleBootstrapper bootstrapper, BoardGenerator boardGenerator,
        EnemyThreatSettings settings, IReadOnlyDictionary<EnemyArchetype, EnemyMovementPatternSO> enemyPatterns)
    {
        this.bootstrapper = bootstrapper;
        this.boardGenerator = boardGenerator;
        this.settings = settings ?? new EnemyThreatSettings();
        calculator = new EnemyThreatCalculator(enemyPatterns);
        BuildMaterials();
    }

    void Update()
    {
        if (bootstrapper == null || calculator == null) return;

        var board = bootstrapper.Board;
        var turn = bootstrapper.TurnController;

        if (!IsVisibleNow(board, turn))
        {
            if (wasVisible) HideAll();
            wasVisible = false;
            return;
        }

        if (KeyBindings.WasPressed(GameAction.ToggleThreatAll))
        {
            showAll = !showAll;
            forceRebuild = true;
        }

        bool boardChanged = false;
        int signature = ComputeSignature(board);
        if (map == null || signature != lastSignature || !wasVisible)
        {
            lastSignature = signature;
            boardChanged = true;
        }

        Vector2Int? hoverEnemy = ResolveHoverEnemy(board);
        Vector2Int? selected = ResolveSelectedCell(turn);

        bool changed = boardChanged || forceRebuild || hoverEnemy != lastHoverEnemy || selected != lastSelected;
        wasVisible = true;
        if (!changed) return;

        forceRebuild = false;
        lastHoverEnemy = hoverEnemy;
        lastSelected = selected;

        if (boardChanged) map = calculator.Calculate(board);
        Rebuild(turn, hoverEnemy, selected);
    }

    void OnDestroy()
    {
        foreach (var quad in quadPool)
            if (quad != null) Destroy(quad);
        quadPool.Clear();
        quadRenderers.Clear();

        if (levelMaterials != null)
            foreach (var material in levelMaterials)
                if (material != null) Destroy(material);
        if (stripeTexture != null) Destroy(stripeTexture);
    }

    // ---------------------------------------------------------------
    // 表示条件・変化の検知
    // ---------------------------------------------------------------

    // 配置フェーズとプレイヤーターンのみ。設定・スキル・市場・結果画面が開いている間は非表示
    private bool IsVisibleNow(BoardState board, BattleTurnController turn)
    {
        if (board == null) return false;
        if (BattleSettingsPanelUI.IsOpen || SkillTreePanelUI.IsOpen || MarketPanelUI.IsOpen || RunEndPanelUI.IsOpen)
            return false;

        if (bootstrapper.IsPlacementPhase) return true;
        return turn != null && turn.CurrentPhase == BattlePhase.PlayerTurn;
    }

    // 盤面の変化の検知用（駒の位置・敵の状態異常・ターン数）。割り当てなしで、全マスを走査するだけの軽い処理
    private int ComputeSignature(BoardState board)
    {
        unchecked
        {
            int hash = 17;
            hash = hash * 31 + board.CurrentTurn;

            int width = bootstrapper.BoardWidth;
            int height = bootstrapper.BoardHeight;
            for (int x = 0; x < width; x++)
            {
                for (int y = 0; y < height; y++)
                {
                    var pos = new Vector2Int(x, y);
                    int cellIndex = x * height + y;

                    if (board.TryGetEnemyPiece(pos, out var enemy))
                    {
                        hash = hash * 31 + cellIndex;
                        hash = hash * 31 + enemy.instanceId;
                        var effects = enemy.statusEffects;
                        for (int i = 0; i < effects.Count; i++)
                        {
                            var effect = effects[i];
                            hash = hash * 31 + (int)effect.type;
                            hash = hash * 31 + effect.remainingTurns;
                            hash = hash * 31 + effect.appliedTurn;
                            hash = hash * 31 + Mathf.RoundToInt(effect.magnitude * 10f);
                        }
                    }

                    if (board.TryGetPlayerPiece(pos, out var player))
                    {
                        hash = hash * 31 + cellIndex + 7919;
                        hash = hash * 31 + player.instanceId;
                    }
                }
            }
            return hash;
        }
    }

    // ---------------------------------------------------------------
    // 対象の特定
    // ---------------------------------------------------------------

    // キーボードカーソル（有効なとき）またはマウスの下のマスにいる敵のマス
    private Vector2Int? ResolveHoverEnemy(BoardState board)
    {
        if (!TryResolveHoverCell(out var cell)) return null;
        return board.TryGetEnemyPiece(cell, out _) ? cell : (Vector2Int?)null;
    }

    private bool TryResolveHoverCell(out Vector2Int cell)
    {
        cell = default;

        var keyboardCursor = bootstrapper.KeyboardCursor;
        if (keyboardCursor != null && keyboardCursor.IsActive)
        {
            cell = keyboardCursor.Cell;
            return true;
        }

        if (Mouse.current == null) return false;
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return false;

        if (mainCamera == null) mainCamera = Camera.main;
        if (mainCamera == null) return false;

        // DropHoverController.TryResolveCellUnderCursorと同じ方式
        Ray ray = mainCamera.ScreenPointToRay(Mouse.current.position.ReadValue());
        if (!Physics.Raycast(ray, out RaycastHit hit)) return false;

        var tile = hit.collider.GetComponent<BoardTile>();
        if (tile != null)
        {
            cell = tile.GridPosition;
            return true;
        }

        var link = hit.collider.GetComponentInParent<PieceBoardLink>();
        if (link != null)
        {
            cell = link.GridPosition;
            return true;
        }

        return false;
    }

    // プレイヤーターンに選択中の自駒のマス（配置フェーズ・追撃移動中はnull）
    private Vector2Int? ResolveSelectedCell(BattleTurnController turn)
    {
        if (bootstrapper.IsPlacementPhase || turn == null) return null;

        if (highlightController == null) highlightController = FindFirstObjectByType<TileHighlightController>();
        return highlightController != null ? highlightController.SelectedCell : null;
    }

    // ---------------------------------------------------------------
    // 表示の組み立て
    // ---------------------------------------------------------------

    private void Rebuild(BattleTurnController turn, Vector2Int? hoverEnemy, Vector2Int? selected)
    {
        var cells = new Dictionary<Vector2Int, int>();

        // 3. 全体表示
        if (showAll)
        {
            foreach (var kvp in map.threatCount) cells[kvp.Key] = kvp.Value;
        }

        // 2. ホバー／カーソルの敵1体
        if (hoverEnemy.HasValue && map.TryGetEnemyCells(hoverEnemy.Value, out var enemyCells))
        {
            foreach (var cell in enemyCells)
                if (map.threatCount.TryGetValue(cell, out int count)) cells[cell] = count;
        }

        // 1. 選択中の駒の移動可能マスのうち、危険なマス
        if (selected.HasValue && turn != null)
        {
            foreach (var cell in turn.GetMovableTiles(selected.Value))
                if (map.threatCount.TryGetValue(cell, out int count)) cells[cell] = count;
        }

        ShowCells(cells);
    }

    private void ShowCells(Dictionary<Vector2Int, int> cells)
    {
        int used = 0;

        foreach (var kvp in cells)
        {
            if (used >= MaxQuads) break;

            var tile = boardGenerator.GetTile(kvp.Key);
            if (tile == null) continue;

            EnsureQuad(used);
            var quad = quadPool[used];
            quad.transform.position = tile.transform.position + Vector3.up * settings.yOffset;
            quad.SetActive(true);

            int level = Mathf.Clamp(kvp.Value, 1, 3) - 1;
            quadRenderers[used].sharedMaterial = levelMaterials[level];
            used++;
        }

        for (int i = used; i < quadPool.Count; i++) quadPool[i].SetActive(false);
        shownCount = used;
    }

    private void HideAll()
    {
        for (int i = 0; i < quadPool.Count; i++) quadPool[i].SetActive(false);
        shownCount = 0;

        // 再表示のときに、必ず作り直す
        forceRebuild = true;
    }

    // ---------------------------------------------------------------
    // クアッド・マテリアル（実行時生成）
    // ---------------------------------------------------------------

    private void EnsureQuad(int index)
    {
        while (quadPool.Count <= index)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "ThreatQuad";

            // Raycastを妨げないよう、Colliderは付けない
            var collider = quad.GetComponent<Collider>();
            if (collider != null) Destroy(collider);

            // 上向きに寝かせる（Quadの表は-Z向き）
            quad.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            quad.transform.localScale = new Vector3(CellFill, CellFill, 1f);

            var renderer = quad.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            quad.SetActive(false);
            quadPool.Add(quad);
            quadRenderers.Add(renderer);
        }
    }

    private void BuildMaterials()
    {
        // 斜線のテクスチャ：x+yの周期でアルファを切り替える。マスの境目でも縞がつながる
        int stripeCount = Mathf.Max(1, Mathf.RoundToInt(1f / Mathf.Max(0.05f, settings.stripeSpacing)));

        stripeTexture = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Repeat,
            filterMode = FilterMode.Bilinear,
            name = "ThreatStripe"
        };

        var pixels = new Color32[TextureSize * TextureSize];
        for (int y = 0; y < TextureSize; y++)
        {
            for (int x = 0; x < TextureSize; x++)
            {
                float t = ((x + y) / (float)TextureSize * stripeCount) % 1f;
                byte alpha = t < 0.5f ? (byte)255 : (byte)0;
                pixels[y * TextureSize + x] = new Color32(255, 255, 255, alpha);
            }
        }
        stripeTexture.SetPixels32(pixels);
        stripeTexture.Apply(false, true);

        // ライティングなしの半透明（どのレンダーパイプラインでも使える標準のシェーダー）
        var shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("Unlit/Transparent");

        float[] alphas = { settings.alphaSingle, settings.alphaDouble, settings.alphaTriple };
        levelMaterials = new Material[alphas.Length];
        for (int i = 0; i < alphas.Length; i++)
        {
            var material = new Material(shader) { name = $"ThreatStripe_Level{i + 1}" };
            material.mainTexture = stripeTexture;
            material.color = new Color(settings.color.r, settings.color.g, settings.color.b, alphas[i]);
            levelMaterials[i] = material;
        }
    }
}