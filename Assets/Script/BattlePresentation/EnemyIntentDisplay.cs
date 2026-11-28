using System.Collections.Generic;
using TMPro;
using UnityEngine;
using Chebyss.Battle;

// 敵の次の行動の予告表示。EnemyTurnProcessor.PreviewNextTurnでBoardStateの複製上で
// 実際に敵ターンを実行し、その結果を、マスの上に重ね描きする枠・矢印・数字で示す。本物の盤面は変更しない。
// マスの色（BoardTile.SetHighlight）は変えないため、プレイヤーの移動先・攻撃先のハイライトと干渉せず、
// 駒を選択している間も表示し続けられる。
//   橙の枠＝敵の移動先（移動元から移動先へ橙の矢印）、紫の枠＝攻撃する敵のマス（移動後）、
//   赤の枠＝攻撃される駒（キングを含む）のマス。同じ対象への合計ダメージをマスの上に数字で表示する（HP以上ならKO）。
public class EnemyIntentDisplay : MonoBehaviour
{
    [SerializeField] private BoardGenerator boardGenerator;

    [Header("ダメージ予告の文字（3D TextMeshPro。数字と英字のみ）")]
    [SerializeField] private float labelFontSize = 6f;
    [SerializeField] private float labelHeight = 1.3f;

    private static readonly Color NormalLabelColor = new Color(1f, 0.25f, 0.25f);
    private static readonly Color KoLabelColor = new Color(0.65f, 0.05f, 0.05f);
    private const float KoFontScale = 1.5f;

    private static readonly Color MoveColor = new Color(1f, 0.6f, 0.1f);
    private static readonly Color AttackerColor = new Color(0.7f, 0.1f, 0.7f);
    private static readonly Color TargetColor = new Color(1f, 0.2f, 0.2f);

    private const float MoveFrameSize = 0.86f;
    private const float MoveFrameThickness = 0.07f;
    private const float AttackerFrameSize = 0.92f;
    private const float AttackerFrameThickness = 0.07f;
    private const float TargetFrameSize = 0.78f;
    private const float TargetFrameThickness = 0.10f;

    private const float FrameLift = 0.03f;
    private const float FrameBarHeight = 0.02f;

    private const float ArrowLift = 0.025f;
    private const float ArrowWidth = 0.06f;
    private const float ArrowHeight = 0.02f;
    private const float ArrowInset = 0.3f;

    private readonly List<GameObject> overlayObjects = new();
    private readonly List<GameObject> labelObjects = new();
    private Camera mainCamera;

    public void UpdateIntents(BoardState board, EnemyTurnProcessor enemyTurnProcessor)
    {
        ClearHighlights();

        var preview = enemyTurnProcessor.PreviewNextTurn(board);

        // 対象マスごとの合計ダメージ（出現順を保つため、順序リストも持つ）
        var damageByTarget = new Dictionary<Vector2Int, int>();
        var targetOrder = new List<Vector2Int>();

        // 1パス目：敵自身（移動先の枠と矢印・攻撃する敵の枠）
        foreach (var action in preview.actions)
        {
            if (action.wasStunned) continue;

            bool attacks = action.targetPosition.HasValue;
            bool moves = action.moveDestination.HasValue;
            if (!attacks && !moves) continue;

            var displayPos = action.moveDestination ?? action.startPosition;

            if (moves)
            {
                CreateFrame(displayPos, MoveColor, MoveFrameSize, MoveFrameThickness);
                CreateArrow(action.startPosition, action.moveDestination.Value);
            }

            if (attacks)
            {
                CreateFrame(displayPos, AttackerColor, AttackerFrameSize, AttackerFrameThickness);

                var target = action.targetPosition.Value;
                if (!damageByTarget.ContainsKey(target))
                {
                    damageByTarget[target] = 0;
                    targetOrder.Add(target);
                }
                damageByTarget[target] += action.damage;
            }
        }

        // 2パス目：攻撃される駒の枠と、合計ダメージの数字
        foreach (var target in targetOrder)
        {
            CreateFrame(target, TargetColor, TargetFrameSize, TargetFrameThickness);

            int total = damageByTarget[target];
            int currentHp = board.TryGetPlayerPiece(target, out var piece) ? piece.currentHp : int.MaxValue;
            CreateDamageLabel(target, total, total >= currentHp);
        }
    }

    public void ClearHighlights()
    {
        foreach (var obj in overlayObjects)
            if (obj != null) Destroy(obj);
        overlayObjects.Clear();

        foreach (var label in labelObjects)
            if (label != null) Destroy(label);
        labelObjects.Clear();
    }

    void OnDestroy()
    {
        ClearHighlights();
    }

    void LateUpdate()
    {
        if (labelObjects.Count == 0) return;
        if (mainCamera == null) mainCamera = Camera.main;
        if (mainCamera == null) return;

        foreach (var label in labelObjects)
        {
            if (label != null) label.transform.rotation = mainCamera.transform.rotation;
        }
    }

    // マスの上面+0.03の高さに、四辺の細長いCubeで枠を作る（KeyboardCursorControllerのカーソルと同じ作り）
    private void CreateFrame(Vector2Int pos, Color color, float size, float thickness)
    {
        var tile = boardGenerator.GetTile(pos);
        if (tile == null) return;

        var root = new GameObject($"IntentFrame_{pos.x}_{pos.y}");
        root.transform.position = tile.transform.position + Vector3.up * FrameLift;

        float offset = size * 0.5f - thickness * 0.5f;
        CreateBar(root.transform, color, new Vector3(0f, 0f, offset), new Vector3(size, FrameBarHeight, thickness));
        CreateBar(root.transform, color, new Vector3(0f, 0f, -offset), new Vector3(size, FrameBarHeight, thickness));
        CreateBar(root.transform, color, new Vector3(-offset, 0f, 0f), new Vector3(thickness, FrameBarHeight, size));
        CreateBar(root.transform, color, new Vector3(offset, 0f, 0f), new Vector3(thickness, FrameBarHeight, size));

        overlayObjects.Add(root);
    }

    // 移動元のマスの中心から移動先のマスの中心へ、細い線を伸ばす（両端から0.3だけ内側で止める）
    private void CreateArrow(Vector2Int from, Vector2Int to)
    {
        var fromTile = boardGenerator.GetTile(from);
        var toTile = boardGenerator.GetTile(to);
        if (fromTile == null || toTile == null) return;

        Vector3 a = fromTile.transform.position;
        Vector3 b = toTile.transform.position;
        Vector3 flat = new Vector3(b.x - a.x, 0f, b.z - a.z);

        float length = flat.magnitude - ArrowInset * 2f;
        if (length <= 0.001f) return;

        Vector3 direction = flat.normalized;
        Vector3 center = new Vector3((a.x + b.x) * 0.5f, a.y + ArrowLift, (a.z + b.z) * 0.5f);

        var bar = CreateBar(null, MoveColor, Vector3.zero, new Vector3(ArrowWidth, ArrowHeight, length));
        bar.name = $"IntentArrow_{from.x}_{from.y}_{to.x}_{to.y}";
        bar.transform.position = center;
        bar.transform.rotation = Quaternion.LookRotation(direction, Vector3.up);

        overlayObjects.Add(bar);
    }

    // Colliderなし・影なしのCube
    private GameObject CreateBar(Transform parent, Color color, Vector3 localPosition, Vector3 localScale)
    {
        var bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
        bar.name = "IntentBar";
        if (parent != null) bar.transform.SetParent(parent, false);
        bar.transform.localPosition = localPosition;
        bar.transform.localScale = localScale;

        // Raycastを妨げないよう、Colliderは付けない
        var collider = bar.GetComponent<Collider>();
        if (collider != null) Destroy(collider);

        var renderer = bar.GetComponent<Renderer>();
        if (renderer != null)
        {
            renderer.material.color = color;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        return bar;
    }

    private void CreateDamageLabel(Vector2Int pos, int totalDamage, bool isKo)
    {
        var tile = boardGenerator.GetTile(pos);
        if (tile == null) return;

        var labelObject = new GameObject($"IntentDamageLabel_{pos.x}_{pos.y}");
        labelObject.transform.position = tile.transform.position + Vector3.up * labelHeight;

        var text = labelObject.AddComponent<TextMeshPro>();
        text.alignment = TextAlignmentOptions.Center;
        text.fontStyle = FontStyles.Bold;
        text.text = isKo ? $"-{totalDamage} KO" : $"-{totalDamage}";
        text.color = isKo ? KoLabelColor : NormalLabelColor;
        text.fontSize = isKo ? labelFontSize * KoFontScale : labelFontSize;

        // 暗い背景でも読めるよう黒い縁取りを付ける
        text.outlineColor = new Color32(0, 0, 0, 255);
        text.outlineWidth = 0.25f;

        if (mainCamera == null) mainCamera = Camera.main;
        if (mainCamera != null) labelObject.transform.rotation = mainCamera.transform.rotation;

        labelObjects.Add(labelObject);
    }
}
