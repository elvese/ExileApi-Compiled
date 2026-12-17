using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Hive_fortress;

static class Tests
{
    static void Assert(bool condition, string name)
    {
        if (!condition) throw new Exception(name);
        Console.WriteLine("PASS " + name);
    }
    static int[][] Grid(int w, int h) => Enumerable.Range(0, h).Select(_ => Enumerable.Repeat(1, w).ToArray()).ToArray();
    static List<Cell> Find(int[][] g, Cell a, Cell b, params Blocker[] blockers) =>
        GridPath.Find(g, g[0].Length, g.Length, a, b, blockers, CancellationToken.None);

    static void Main()
    {
        var g = Grid(20, 20);
        var path = Find(g, new(1, 1), new(18, 18));
        Assert(path != null && path[0] == new Cell(1, 1) && path[^1] == new Cell(18, 18), "open grid and endpoints");
        for (var y = 0; y < 20; y++) g[y][10] = 0;
        Assert(Find(g, new(2, 2), new(17, 17)) == null, "no route across a wall");
        g[15][10] = 1;
        path = Find(g, new(2, 2), new(17, 17));
        Assert(path != null && path.Contains(new Cell(10, 15)), "route through the opening");
        Assert(Find(g, new(2, 2), new(17, 17), new Blocker(new Cell(10, 15), 2)) == null, "manual blocker closes opening");
        var corner = new[] { new[] { 1, 0 }, new[] { 0, 1 } };
        Assert(Find(corner, new(0, 0), new(1, 1)) == null, "no diagonal corner cutting");
        var cts = new CancellationTokenSource(); cts.Cancel();
        try { GridPath.Find(g, 20, 20, new(1, 1), new(18, 18), Array.Empty<Blocker>(), cts.Token); throw new Exception("cancellation ignored"); }
        catch (OperationCanceledException) { Console.WriteLine("PASS cancellation"); }
    }
}
