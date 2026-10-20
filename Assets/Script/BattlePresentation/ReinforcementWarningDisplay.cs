using System.Collections.Generic;
using TMPro;
using UnityEngine;
using Chebyss.Battle;

// 増援の出現予告（出現の1ターン前）を、出現するマスに表示する。
// プレイヤーターンで、ReinforcementScheduler.PeekWarning が返すマスに、オレンジの円盤と「!」を出す。
// 敵ターン・勝敗確定後・予告なしのときは、マーカーを全て破棄する。
// 見た目はBoardDropMarkerと同じ方針（Colliderなし。Raycastを妨げない）。
public class ReinforcementWarningDisplay : MonoBehaviour
{
    private static readonly Color MarkerColor = new Color(1f, 0.4f, 0.1f);

    private const float DiscDiameter = 0.8f;
    private const float DiscHeight = 0.02f;
    private const float DiscLift = 0.03f;          // マスの上面からの高さ
    private const float PulseAmplitude = 0.08f;    // ±8%
    private const float PulsePeriodSeconds = 1f;
    private const float LabelHeight = 0.6f;
    private const float LabelFontSize = 6f;

    private class Marker
    {
        public GameObject root;
        public Transform disc;
        public Transform label;
    }

    private BattleBootstrapper bootstrapper;
    private BoardGenerator boardGenerator;
    private Camera mainCamera;

    private readonly List<Marker> markers = new List<Marker>();

    // 表示中の予告の内容（変わったときだけ作り直す）
    private bool hasShown;
    private int shownTurn;
    private readonly List<Vector2Int> shownCells = new List<Vector2Int>();

    public void Initialize(BattleBootstrapper bootstrapper, BoardGenerator boardGenerator)
    {
        this.bootstrapper = bootstrapper;
        this.boardGenerator = boardGenerator;
    }

    void Update()
    {
        var warning = ResolveWarning();
        if (!warning.HasValue)
        {
            ClearMarkers();
            return;
        }

        if (!IsShown(warning.Value)) Rebuild(warning.Value);

        AnimateMarkers();
    }

    void LateUpdate()
    {
        if (markers.Count == 0) return;
        if (mainCamera == null) mainCamera = Camera.main;
        if (mainCamera == null) return;

        foreach (var marker in markers)
        {
            if (marker.label != null) marker.label.rotation = mainCamera.transform.rotation;
        }
    }

    void OnDisable()
    {
        ClearMarkers();
    }

    void OnDestroy()
    {
        ClearMarkers();
    }

    // プレイヤーターンで、出現予告があるときだけ予告を返す
    private ReinforcementWarning? ResolveWarning()
    {
        if (bootstrapper == null || boardGenerator == null) return null;

        var turnController = bootstrapper.TurnController;
        if (turnController == null) return null;
        if (turnController.CurrentPhase != BattlePhase.PlayerTurn) return null;

        var scheduler = turnController.Reinforcements;
        if (scheduler == null || bootstrapper.Board == null) return null;

        return scheduler.PeekWarning(bootstrapper.Board);
    }

    private bool IsShown(ReinforcementWarning warning)
    {
        if (!hasShown || shownTurn != warning.spawnTurn) return false;
        if (shownCells.Count != warning.cells.Count) return false;

        for (int i = 0; i < shownCells.Count; i++)
            if (shownCells[i] != warning.cells[i]) return false;

        return true;
    }

    private void Rebuild(ReinforcementWarning warning)
    {
        ClearMarkers();

        hasShown = true;
        shownTurn = warning.spawnTurn;
        shownCells.Clear();
        shownCells.AddRange(warning.cells);

        foreach (var cell in warning.cells)
        {
            var tile = boardGenerator.GetTile(cell);
            if (tile == null) continue;

            markers.Add(CreateMarker(cell, tile.transform.position));
        }
    }

    private Marker CreateMarker(Vector2Int cell, Vector3 tilePosition)
    {
        var root = new GameObject($"ReinforcementMarker_{cell.x}_{cell.y}");
        root.transform.position = tilePosition;

        // 円盤：直径0.8・高さ0.02（Cylinderの標準は直径1・高さ2）。マスの上面+0.03
        var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        disc.name = "ReinforcementDisc";
        disc.transform.SetParent(root.transform, false);
        disc.transform.localPosition = Vector3.up * DiscLift;
        disc.transform.localScale = new Vector3(DiscDiameter, DiscHeight * 0.5f, DiscDiameter);

        // Raycastを妨げないよう、Colliderは付けない
        var collider = disc.GetComponent<Collider>();
        if (collider != null) Destroy(collider);

        var renderer = disc.GetComponent<Renderer>();
        if (renderer != null)
        {
            renderer.material.color = MarkerColor;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        // 「!」：EnemyIntentDisplayと同じ3D TextMeshPro（数字と英字のみ）。カメラの向きに合わせる
        var labelObject = new GameObject("ReinforcementLabel");
        labelObject.transform.SetParent(root.transform, false);
        labelObject.transform.localPosition = Vector3.up * LabelHeight;

        var text = labelObject.AddComponent<TextMeshPro>();
        text.alignment = TextAlignmentOptions.Center;
        text.fontStyle = FontStyles.Bold;
        text.text = "!";
        text.color = MarkerColor;
        text.fontSize = LabelFontSize;
        text.outlineColor = new Color32(0, 0, 0, 255);
        text.outlineWidth = 0.25f;

        if (mainCamera == null) mainCamera = Camera.main;
        if (mainCamera != null) labelObject.transform.rotation = mainCamera.transform.rotation;

        return new Marker { root = root, disc = disc.transform, label = labelObject.transform };
    }

    // 周期1秒で±8%拡縮する（円盤の太さ方向だけ。高さは変えない）
    private void AnimateMarkers()
    {
        if (markers.Count == 0) return;

        float pulse = 1f + PulseAmplitude * Mathf.Sin(Time.time * 2f * Mathf.PI / PulsePeriodSeconds);
        var scale = new Vector3(DiscDiameter * pulse, DiscHeight * 0.5f, DiscDiameter * pulse);

        foreach (var marker in markers)
        {
            if (marker.disc != null) marker.disc.localScale = scale;
        }
    }

    private void ClearMarkers()
    {
        if (markers.Count > 0)
        {
            foreach (var marker in markers)
            {
                if (marker.root != null) Destroy(marker.root);
            }
            markers.Clear();
        }

        hasShown = false;
        shownCells.Clear();
    }
}
