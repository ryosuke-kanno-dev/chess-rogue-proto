using System;
using System.Collections.Generic;
using UnityEngine;

namespace Chebyss.Battle
{
    /// <summary>増援の出現予告。spawnTurnに、cellsのマスへ敵が出現する。</summary>
    public readonly struct ReinforcementWarning
    {
        public readonly int spawnTurn;
        public readonly IReadOnlyList<Vector2Int> cells;

        public ReinforcementWarning(int spawnTurn, IReadOnlyList<Vector2Int> cells)
        {
            this.spawnTurn = spawnTurn;
            this.cells = cells;
        }
    }

    /// <summary>
    /// 戦闘開始後に、敵陣の最上段・2段目の空きマスへ敵を増援として出現させる。
    /// MonoBehaviourに依存しない。出現マスの選択はSystem.Random(seed)だけを使う
    /// （同じ入力・同じ呼び出し順なら同じ結果になる）。
    /// 予告（PeekWarning）で選んだマスはターンごとにキャッシュし、実際の出現（SpawnDue）と一致させる。
    /// </summary>
    public class ReinforcementScheduler
    {
        private class PendingUnit
        {
            public ReinforcementEntry entry;
            public int spawnTurn;
        }

        private readonly List<PendingUnit> pending = new List<PendingUnit>();

        // 出現ターンごとの、選んだ出現マス（予告と実際の出現を一致させるためのキャッシュ）
        private readonly Dictionary<int, List<Vector2Int>> cellCache = new Dictionary<int, List<Vector2Int>>();

        // 出現させた体のinstanceId → ドロップ品質への加算（CancelAllでは消さない。取り消し後も、出現済みの体を倒せるため）
        private readonly Dictionary<int, int> dropTierBonusById = new Dictionary<int, int>();

        private readonly int boardWidth;
        private readonly int boardHeight;
        private readonly int spawnRows;
        private readonly System.Random rng;

        public ReinforcementScheduler(IReadOnlyList<ReinforcementWave> waves, int boardWidth, int boardHeight,
            int seed, int spawnRows = 2)
        {
            this.boardWidth = boardWidth;
            this.boardHeight = boardHeight;
            this.spawnRows = Math.Max(1, Math.Min(spawnRows, boardHeight));
            rng = new System.Random(seed);

            if (waves == null) return;

            foreach (var wave in waves)
            {
                if (wave == null || wave.entries == null) continue;

                foreach (var entry in wave.entries)
                    pending.Add(new PendingUnit { entry = entry, spawnTurn = wave.spawnTurn });
            }
        }

        // 未出現の増援があるか
        public bool HasPending => pending.Count > 0;

        // 未出現の体数
        public int RemainingUnits => pending.Count;

        // 次に出現予定のターン（なければ-1）
        public int NextSpawnTurn
        {
            get
            {
                if (pending.Count == 0) return -1;

                int min = int.MaxValue;
                foreach (var unit in pending)
                    if (unit.spawnTurn < min) min = unit.spawnTurn;
                return min;
            }
        }

        /// <summary>
        /// board.CurrentTurn + 1 の時点で出現予定の体（遅延した体を含む）があれば、出現予定のマスを返す。無ければnull。
        /// 出現できる空きマスが1つも無いときもnull（表示するものが無い）。
        /// 選んだマスはキャッシュするため、同じターンへの再呼び出しでは同じマスを返す。
        /// </summary>
        public ReinforcementWarning? PeekWarning(BoardState board)
        {
            int target = board.CurrentTurn + 1;

            int count = 0;
            foreach (var unit in pending)
                if (unit.spawnTurn == target) count++;
            if (count == 0) return null;

            var cells = GetCells(board, target, count);
            int n = Math.Min(count, cells.Count);
            if (n == 0) return null;

            return new ReinforcementWarning(target, cells.GetRange(0, n));
        }

        /// <summary>
        /// board.CurrentTurn 以前に出現予定の体を、実際に出現させる。
        /// 予告のマス（キャッシュ）が埋まっていたら、最上段・2段目の別の空きマスを選び直す。
        /// 空きが無い体は、出現を次のターン（CurrentTurn+1）に延ばして持ち越す（捨てない）。
        /// 出現した駒のリストを返す。
        /// </summary>
        public IReadOnlyList<PieceSnapshot> SpawnDue(BoardState board)
        {
            var spawned = new List<PieceSnapshot>();
            if (pending.Count == 0) return spawned;

            int turn = board.CurrentTurn;

            var dueTurns = new SortedSet<int>();
            foreach (var unit in pending)
                if (unit.spawnTurn <= turn) dueTurns.Add(unit.spawnTurn);

            foreach (int dueTurn in dueTurns)
            {
                var group = pending.FindAll(u => u.spawnTurn == dueTurn);
                var cached = GetCells(board, dueTurn, group.Count);

                for (int i = 0; i < group.Count; i++)
                {
                    var unit = group[i];

                    Vector2Int? cell = null;
                    if (i < cached.Count && IsFree(board, cached[i])) cell = cached[i];
                    else cell = PickReplacementCell(board, cached);

                    if (!cell.HasValue)
                    {
                        unit.spawnTurn = turn + 1; // 空きが無い：次のターンへ持ち越す
                        continue;
                    }

                    var snapshot = PieceSnapshotFactory.Create(
                        PieceType.King, isPlayerSide: false, position: cell.Value,
                        currentHp: unit.entry.hp, maxHp: unit.entry.hp, attack: unit.entry.attack,
                        statModifiers: null, statusEffects: null, enemyArchetype: unit.entry.archetype);
                    board.PlacePiece(snapshot);
                    dropTierBonusById[snapshot.instanceId] = unit.entry.dropTierBonus;

                    spawned.Add(snapshot);
                    pending.Remove(unit);
                }

                cellCache.Remove(dueTurn);
            }

            return spawned;
        }

        /// <summary>出現した駒を倒したときの、ドロップ品質への加算。記録がなければ0。</summary>
        public int GetDropTierBonus(int instanceId)
        {
            return dropTierBonusById.TryGetValue(instanceId, out int bonus) ? bonus : 0;
        }

        /// <summary>未出現の増援をすべて取り消す。</summary>
        public void CancelAll()
        {
            pending.Clear();
            cellCache.Clear();
        }

        // ---------------------------------------------------------------
        // 出現マスの選択
        // ---------------------------------------------------------------

        // 指定ターンの出現マスを、count個以上になるまでキャッシュへ足して返す。
        // キャッシュ済みのマスのうち、現在空きでないマス（プレイヤーが駒を置いたなど）は先に除き、
        // 不足分を空きマスから補う（予告が実際の出現マスに追従する）。残ったマスの順序は保つ。
        private List<Vector2Int> GetCells(BoardState board, int turn, int count)
        {
            if (!cellCache.TryGetValue(turn, out var cells))
            {
                cells = new List<Vector2Int>();
                cellCache[turn] = cells;
            }

            cells.RemoveAll(cell => !IsFree(board, cell));

            if (cells.Count < count)
            {
                var free = FreeCells(board, cells);
                Shuffle(free);
                for (int i = 0; i < free.Count && cells.Count < count; i++)
                    cells.Add(free[i]);
            }

            return cells;
        }

        // キャッシュしたマスを避けて、空きマスから選ぶ。避けると空きが無くなる場合は、キャッシュ済みも含めて選ぶ。
        private Vector2Int? PickReplacementCell(BoardState board, List<Vector2Int> cached)
        {
            var free = FreeCells(board, cached);
            if (free.Count == 0) free = FreeCells(board, null);
            if (free.Count == 0) return null;

            return free[rng.Next(free.Count)];
        }

        // 最上段・2段目（spawnRows段）のうち、駒がいないマス（excludeに含まれるマスは除く）
        private List<Vector2Int> FreeCells(BoardState board, ICollection<Vector2Int> exclude)
        {
            var result = new List<Vector2Int>();

            for (int y = boardHeight - 1; y >= boardHeight - spawnRows; y--)
            {
                for (int x = 0; x < boardWidth; x++)
                {
                    var pos = new Vector2Int(x, y);
                    if (!IsFree(board, pos)) continue;
                    if (exclude != null && exclude.Contains(pos)) continue;
                    result.Add(pos);
                }
            }

            return result;
        }

        private static bool IsFree(BoardState board, Vector2Int pos)
        {
            return board.IsInBounds(pos) && !board.IsOccupied(pos);
        }

        // Fisher-Yates（このクラスのrngだけを使う）
        private void Shuffle(List<Vector2Int> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }
}
