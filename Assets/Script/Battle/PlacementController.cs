using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Chebyss.Battle
{
    /// <summary>
    /// 配置フェーズ（自陣3列への駒配置）を管理する。MonoBehaviourに依存しない。
    /// 駒は、スナップショットのinstanceIdで識別する（同じ種類の駒を複数配置できる）。
    /// キングはここでは扱わない。呼び出し元がバトル開始時にboard.PlacePieceで
    /// 固定位置へあらかじめ配置しておく。
    /// </summary>
    public class PlacementController
    {
        private readonly BoardState board;
        private readonly int deploymentZoneHeight;
        private readonly Dictionary<int, PieceSnapshot> pendingPieces;

        public IReadOnlyCollection<int> PendingInstanceIds => pendingPieces.Keys;
        public bool IsComplete => pendingPieces.Count == 0;

        public PlacementController(BoardState board, IEnumerable<PieceSnapshot> rosterToPlace, int deploymentZoneHeight)
        {
            this.board = board;
            this.deploymentZoneHeight = deploymentZoneHeight;

            // instanceIdは重複しない前提。重複していれば例外にせず、先のものを優先する
            pendingPieces = new Dictionary<int, PieceSnapshot>();
            foreach (var piece in rosterToPlace)
            {
                if (!pendingPieces.ContainsKey(piece.instanceId))
                    pendingPieces[piece.instanceId] = piece;
            }
        }

        // y < deploymentZoneHeight が自陣（配置可能範囲）
        public bool IsInDeploymentZone(Vector2Int pos) =>
            board.IsInBounds(pos) && pos.y < deploymentZoneHeight;

        public PlacementResult PlacePendingPiece(int instanceId, Vector2Int pos)
        {
            if (!pendingPieces.TryGetValue(instanceId, out var piece)) return PlacementResult.PieceNotPending;
            if (!board.IsInBounds(pos)) return PlacementResult.OutOfBounds;
            if (!IsInDeploymentZone(pos)) return PlacementResult.OutsideDeploymentZone;
            if (board.IsOccupied(pos)) return PlacementResult.TileOccupied;

            piece.position = pos;
            board.PlacePiece(piece);
            pendingPieces.Remove(instanceId);
            return PlacementResult.Success;
        }

        // ドラッグ中の再配置・配置取り消し用。既に置いた駒を配置待ちへ戻す。
        public PlacementResult RemovePlacedPiece(int instanceId)
        {
            Vector2Int? foundPos = null;
            foreach (var pos in board.GetAllPlayerPiecePositionsOrdered())
            {
                if (board.TryGetPlayerPiece(pos, out var p) && p.instanceId == instanceId)
                {
                    foundPos = pos;
                    break;
                }
            }

            if (foundPos is null) return PlacementResult.PieceNotPending;

            board.TryGetPlayerPiece(foundPos.Value, out var piece);

            // キングはこのクラスの管理対象外（クラス冒頭のコメント通り）。
            // 取り消してpending化すると、「最後列中央に固定配置」という前提が崩れる。
            if (piece.pieceType == PieceType.King) return PlacementResult.PieceNotPending;

            board.RemovePiece(true, foundPos.Value);
            pendingPieces[instanceId] = piece;
            return PlacementResult.Success;
        }
    }
}
