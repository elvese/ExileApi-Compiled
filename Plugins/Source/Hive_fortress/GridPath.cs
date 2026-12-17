using System;
using System.Collections.Generic;
using System.Threading;

namespace Hive_fortress;

internal readonly record struct Cell(int X, int Y);
internal readonly record struct Blocker(Cell Center, int Radius);

// A* over the same walkable values used by Radar. Null means no route, never a partial route.
internal static class GridPath
{
    private static readonly int[] Dx = [0, 1, 1, 1, 0, -1, -1, -1];
    private static readonly int[] Dy = [1, 1, 0, -1, -1, -1, 0, 1];

    public static List<Cell> Find(int[][] terrain, int width, int height, Cell start, Cell target,
        IReadOnlyList<Blocker> blockers, CancellationToken token)
    {
        if (width <= 0 || height <= 0 || (long)width * height > 8_000_000) return null;
        var walkable = new bool[width * height];
        for (var y = 0; y < Math.Min(height, terrain.Length); y++)
        {
            token.ThrowIfCancellationRequested();
            var row = terrain[y];
            if (row == null) continue;
            for (var x = 0; x < Math.Min(width, row.Length); x++)
                walkable[y * width + x] = row[x] is >= 1 and <= 5;
        }
        foreach (var blocker in blockers)
        {
            var r = blocker.Radius;
            for (var y = Math.Max(0, blocker.Center.Y - r); y <= Math.Min(height - 1, blocker.Center.Y + r); y++)
            for (var x = Math.Max(0, blocker.Center.X - r); x <= Math.Min(width - 1, blocker.Center.X + r); x++)
                if ((x - blocker.Center.X) * (x - blocker.Center.X) + (y - blocker.Center.Y) * (y - blocker.Center.Y) <= r * r)
                    walkable[y * width + x] = false;
        }

        bool Open(Cell c) => (uint)c.X < (uint)width && (uint)c.Y < (uint)height && walkable[c.Y * width + c.X];
        // Only snap within a small radius; never silently choose a distant destination.
        Cell? Snap(Cell cell)
        {
            if (Open(cell)) return cell;
            Cell? best = null;
            var bestD = int.MaxValue;
            for (var y = Math.Max(0, cell.Y - 5); y <= Math.Min(height - 1, cell.Y + 5); y++)
            for (var x = Math.Max(0, cell.X - 5); x <= Math.Min(width - 1, cell.X + 5); x++)
            {
                var d = (x - cell.X) * (x - cell.X) + (y - cell.Y) * (y - cell.Y);
                if (d <= 25 && d < bestD && Open(new Cell(x, y))) { best = new Cell(x, y); bestD = d; }
            }
            return best;
        }
        var s = Snap(start);
        var t = Snap(target);
        if (s == null || t == null) return null;
        var first = s.Value.Y * width + s.Value.X;
        var last = t.Value.Y * width + t.Value.X;
        var distance = new float[walkable.Length];
        Array.Fill(distance, float.PositiveInfinity);
        var previous = new int[walkable.Length];
        Array.Fill(previous, -1);
        var queue = new PriorityQueue<int, float>();
        float Heuristic(int x, int y)
        {
            var dx = Math.Abs(x - t.Value.X); var dy = Math.Abs(y - t.Value.Y);
            return Math.Max(dx, dy) + 0.41421356f * Math.Min(dx, dy);
        }
        distance[first] = 0;
        queue.Enqueue(first, Heuristic(s.Value.X, s.Value.Y));
        var iterations = 0;
        while (queue.TryDequeue(out var current, out var priority))
        {
            if ((iterations++ & 1023) == 0) token.ThrowIfCancellationRequested();
            var x = current % width; var y = current / width;
            if (priority > distance[current] + Heuristic(x, y) + 0.001f) continue;
            if (current == last)
            {
                var path = new List<Cell>();
                for (var i = last; i != -1; i = previous[i]) path.Add(new Cell(i % width, i / width));
                path.Reverse();
                return path;
            }
            for (var k = 0; k < 8; k++)
            {
                var nx = x + Dx[k]; var ny = y + Dy[k];
                if (!Open(new Cell(nx, ny))) continue;
                var diagonal = Dx[k] != 0 && Dy[k] != 0;
                if (diagonal && (!Open(new Cell(nx, y)) || !Open(new Cell(x, ny)))) continue;
                var next = ny * width + nx;
                var cost = distance[current] + (diagonal ? 1.41421356f : 1f);
                if (cost >= distance[next]) continue;
                distance[next] = cost;
                previous[next] = current;
                queue.Enqueue(next, cost + Heuristic(nx, ny));
            }
        }
        return null;
    }
}
