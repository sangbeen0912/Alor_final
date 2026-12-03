using System;
using System.Collections.Generic;

namespace TftPrototype.Core
{
    public sealed class HexBoard
    {
        public readonly int Columns, Rows, PlayerFirstRow;
        private readonly int[][] adjacent;
        public int Count { get { return Columns * Rows; } }
        public HexBoard(int columns, int rows, int playerFirstRow)
        {
            Columns = columns; Rows = rows; PlayerFirstRow = playerFirstRow;
            adjacent = new int[Count][];
            int[] dq = {1, 0, -1, -1, 0, 1}, dr = {0, 1, 1, 0, -1, -1};
            for (int tile = 0; tile < Count; tile++)
            {
                int q, r; Axial(tile, out q, out r);
                var result = new List<int>();
                for (int i = 0; i < 6; i++)
                {
                    int nr = r + dr[i], col = q + dq[i] + nr / 2;
                    if (nr >= 0 && nr < Rows && col >= 0 && col < Columns)
                        result.Add(nr * Columns + col);
                }
                adjacent[tile] = result.ToArray();
            }
        }
        public bool IsValid(int tile) { return tile >= 0 && tile < Count; }
        public bool IsPlayerTile(int tile) { return IsValid(tile) && tile / Columns >= PlayerFirstRow; }
        public int[] Neighbors(int tile) { return (int[])adjacent[tile].Clone(); }
        private void Axial(int tile, out int q, out int r)
        { r = tile / Columns; q = tile % Columns - r / 2; }
        public int Distance(int a, int b)
        {
            int aq, ar, bq, br; Axial(a, out aq, out ar); Axial(b, out bq, out br);
            int dq = aq - bq, dr = ar - br;
            return (Math.Abs(dq) + Math.Abs(dr) + Math.Abs(dq + dr)) / 2;
        }
        // Attack positions are goals; occupied enemy tiles are never walkable goals.
        public List<int> FindAttackPath(int start, int target, int range, HashSet<int> occupied)
        {
            if (!IsValid(start) || !IsValid(target) || range < 1) return null;
            var queue = new Queue<int>();
            var previous = new Dictionary<int, int>();
            queue.Enqueue(start); previous[start] = -1;
            while (queue.Count > 0)
            {
                int current = queue.Dequeue();
                if (current != target && Distance(current, target) <= range)
                {
                    var path = new List<int>();
                    for (int p = current; p != start; p = previous[p]) path.Add(p);
                    path.Reverse(); return path;
                }
                foreach (int next in adjacent[current])
                    if (!previous.ContainsKey(next) && !occupied.Contains(next))
                    { previous[next] = current; queue.Enqueue(next); }
            }
            return null;
        }
    }
}
