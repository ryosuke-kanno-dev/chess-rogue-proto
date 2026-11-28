using TMPro;
using UnityEngine;

// プレイヤー駒の残り行動回数を、駒の足元に「残り/最大」で表示する。最大の行動回数が2以上の駒だけに表示する。
// 表示データはBoardState側（PieceSnapshot）が唯一の真実で、BattleVisualSync.SyncAllから毎回渡される。
public class PieceActionCountIndicator : MonoBehaviour
{
    private static readonly Color AvailableColor = new Color(0.5f, 1f, 0.6f);
    private static readonly Color UsedColor = new Color(0.6f, 0.6f, 0.6f);

    private const float FontSize = 4f;
    private const float BackOffset = 0.35f;
    private const float AboveTile = 0.12f;

    private GameObject labelObject;
    private TextMeshPro text;
    private PieceBoardLink link;
    private Camera mainCamera;

    public void SetCounts(int left, int max)
    {
        if (max < 2)
        {
            if (labelObject != null) labelObject.SetActive(false);
            return;
        }

        EnsureLabel();
        labelObject.SetActive(true);
        text.text = $"{left}/{max}";
        text.color = left > 0 ? AvailableColor : UsedColor;
    }

    private void EnsureLabel()
    {
        if (labelObject != null) return;

        labelObject = new GameObject($"ActionCountLabel_{gameObject.name}");

        text = labelObject.AddComponent<TextMeshPro>();
        text.alignment = TextAlignmentOptions.Center;
        text.fontStyle = FontStyles.Bold;
        text.fontSize = FontSize;
        text.outlineColor = new Color32(0, 0, 0, 255);
        text.outlineWidth = 0.25f;

        link = GetComponent<PieceBoardLink>();
    }

    void LateUpdate()
    {
        if (labelObject == null || !labelObject.activeSelf) return;
        if (mainCamera == null) mainCamera = Camera.main;
        if (mainCamera == null) return;

        // カメラの水平方向の向きの逆（画面の手前側）へずらす
        Vector3 back = -Vector3.ProjectOnPlane(mainCamera.transform.forward, Vector3.up);
        back = back.sqrMagnitude > 0.0001f ? back.normalized : Vector3.back;

        float groundOffset = link != null ? link.GroundedHeightOffset : 0f;
        Vector3 position = transform.position + back * BackOffset;
        position.y = transform.position.y - groundOffset + AboveTile;

        labelObject.transform.position = position;
        labelObject.transform.rotation = mainCamera.transform.rotation;
    }

    void OnDestroy()
    {
        if (labelObject != null) Destroy(labelObject);
    }
}
