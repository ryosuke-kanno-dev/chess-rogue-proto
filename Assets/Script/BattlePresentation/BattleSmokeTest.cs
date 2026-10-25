using System.Collections.Generic;
using UnityEngine;
using Chebyss.Battle;

// 動作確認専用の一時スクリプト。PieceData.CreateSnapshot()・入力層の実装後は削除してよい。
public class BattleSmokeTest : MonoBehaviour
{
    [SerializeField] private BattleBootstrapper bootstrapper;

    void Start()
    {
        Debug.Log("[SmokeTest] 配置待ちの駒（instanceId）: " + string.Join(", ", bootstrapper.Placement.PendingInstanceIds));

        // 配置フェーズ：名簿の先頭3体を、自陣（y<3）の3マスに仮配置する
        var ids = new List<int>(bootstrapper.RosterInstanceIds);
        for (int i = 0; i < ids.Count && i < 3; i++)
            Log($"駒{ids[i]}配置", bootstrapper.Placement.PlacePendingPiece(ids[i], new Vector2Int(3 + i, 1)));

        Debug.Log("[SmokeTest] 配置完了: " + bootstrapper.Placement.IsComplete);

        bootstrapper.StartBattlePhase();
        Debug.Log("[SmokeTest] バトル開始。現在のフェーズ: " + bootstrapper.TurnController.CurrentPhase);

        var movable = bootstrapper.TurnController.GetMovableTiles(new Vector2Int(3, 1));
        Debug.Log("[SmokeTest] Knightの移動可能マス数: " + movable.Count + " → " + string.Join(" / ", movable));

        bootstrapper.TurnController.EndPlayerTurn();
        Debug.Log("[SmokeTest] ターン終了後のフェーズ: " + bootstrapper.TurnController.CurrentPhase
            + " / 現在のターン数: " + bootstrapper.Board.CurrentTurn);

        var testPieceGO = GameObject.Find("TestKnightPiece");
        if (testPieceGO == null)
        {
            Debug.LogError("[SmokeTest] シーン上にGameObject「TestKnightPiece」が見つかりません。PieceDataをアタッチしたGameObjectをこの名前で作成してください。");
        }
        else
        {
            var pieceData = testPieceGO.GetComponent<PieceData>();
            if (pieceData == null)
            {
                Debug.LogError("[SmokeTest] TestKnightPieceにPieceDataコンポーネントがアタッチされていません。");
            }
            else
            {
                var snapshot = pieceData.CreateSnapshot(new Vector2Int(0, 0));
                Debug.Log($"[SmokeTest] CreateSnapshot確認: pieceType={snapshot.pieceType}, isPlayerSide={snapshot.isPlayerSide}, currentHp={snapshot.currentHp}, attack={snapshot.attack}");
            }
        }
    }

    private void Log(string label, PlacementResult result)
    {
        Debug.Log($"[SmokeTest] {label}: {result}");
    }
}
