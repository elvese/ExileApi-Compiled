using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using ExileCore;
using ExileCore.PoEMemory.Components;
using ExileCore.PoEMemory.Elements;
using ExileCore.Shared.Enums;
using ExileCore.Shared.Helpers;
using SharpDX;
using Vector2 = System.Numerics.Vector2;

namespace Hive_fortress;

public class Hive_fortress : BaseSettingsPlugin<Hive_fortressSettings>
{
    private readonly List<Blocker> _blockers = new();
    private Cell? _exit;
    private List<Cell> _path;
    private Task<List<Cell>> _search;
    private CancellationTokenSource _cancel;
    private int _generation, _searchGeneration;
    private Cell _pathStart, _searchStart;
    private long _nextSearch;
    private string _status = "F8: mark exit at your position";

    public override bool Initialise() { Name = "Hive_fortress"; return true; }

    public override void OnLoad()
    {
        RegisterKeys();
        Settings.MarkExit.OnValueChanged += RegisterKeys;
        Settings.MarkBlocker.OnValueChanged += RegisterKeys;
        Settings.ClearRoute.OnValueChanged += RegisterKeys;
    }

    private void RegisterKeys()
    {
        Input.RegisterKey(Settings.MarkExit.Value);
        Input.RegisterKey(Settings.MarkBlocker.Value);
        Input.RegisterKey(Settings.ClearRoute.Value);
    }

    public override void AreaChange(AreaInstance area) => Reset();
    public override void OnUnload()
    {
        Settings.MarkExit.OnValueChanged -= RegisterKeys;
        Settings.MarkBlocker.OnValueChanged -= RegisterKeys;
        Settings.ClearRoute.OnValueChanged -= RegisterKeys;
        Reset();
    }
    public override void OnClose()
    {
        Reset();
        base.OnClose();
    }

    private void Invalidate()
    {
        _generation++;
        _cancel?.Cancel();
        _path = null;
        _nextSearch = 0;
    }

    private void Reset()
    {
        Invalidate();
        _exit = null;
        _blockers.Clear();
        _status = "F8: mark exit at your position";
    }

    private static Cell AsCell(Vector2 p) => new((int)MathF.Round(p.X), (int)MathF.Round(p.Y));
    private static Vector2 AsVector(Cell p) => new(p.X, p.Y);

    public override void Render()
    {
        if (!GameController.Game.IsInGameState || GameController.Game.IngameState?.Data?.LocalPlayer is not { } player) return;
        var positioned = player.GetComponent<Positioned>();
        var render = player.GetComponent<Render>();
        if (positioned == null || render == null) return;
        var pos = player.PosNum;
        var playerGrid = new Vector2(pos.X * PoeMapExtension.WorldToGridConversion, pos.Y * PoeMapExtension.WorldToGridConversion);
        var ui = GameController.Game.IngameState.IngameUi;
        var visible = ui.Map.VisibleSubMap;
        var projection = visible == VisibleSubMap.None ? null : MakeProjection(playerGrid, positioned, render, visible);

        if (Settings.ClearRoute.PressedOnce()) Reset();
        if (Settings.MarkExit.PressedOnce())
        {
            _exit = AsCell(playerGrid);
            _blockers.Clear();
            Invalidate();
            _status = "Exit marked; calculating approximate route";
        }
        if (Settings.MarkBlocker.PressedOnce() && _exit != null)
        {
            if (projection == null) _status = "Open the map and point at the blocked passage";
            else
            {
                var cell = AsCell(projection.FromScreen(Input.MousePositionNum));
                var dims = GameController.IngameState.Data.AreaDimensions;
                if ((uint)cell.X >= (uint)dims.X || (uint)cell.Y >= (uint)dims.Y)
                    _status = "Point inside the area on the map";
                else
                {
                    _blockers.Add(new Blocker(cell, Settings.BlockerRadius.Value));
                    Invalidate();
                    _status = "Blocker marked; recalculating";
                }
            }
        }
        if (_exit != null) UpdateSearch(AsCell(playerGrid));

        if (projection != null && _exit != null)
        {
            using (Graphics.MapSurfaceClip(VisibleSubMap.Any))
            {
                if (_path is { Count: > 1 } && Vector2.DistanceSquared(playerGrid, AsVector(_pathStart)) <= 100)
                {
                    // Every grid step is drawn: skipping or smoothing corners can cross walls.
                    var previous = projection.ToScreen(AsVector(_path[0]));
                    for (var i = 1; i < _path.Count; i++)
                    {
                        var next = projection.ToScreen(AsVector(_path[i]));
                        Graphics.DrawLine(previous, next, Settings.LineWidth.Value, Settings.RouteColor.Value);
                        previous = next;
                    }
                }
                Graphics.DrawCircle(projection.ToScreen(AsVector(_exit.Value)), 7, Settings.RouteColor.Value, 2, 16);
                foreach (var blocker in _blockers)
                    Graphics.DrawCircle(projection.ToScreen(AsVector(blocker.Center)), 5, Color.Red, 2, 12);
            }
        }
        if (Settings.ShowStatus && _exit != null)
            Graphics.DrawText($"Hive_fortress: {_status} (verify hands on map)", new Vector2(30, 180), Color.Yellow);
    }

    private void UpdateSearch(Cell start)
    {
        if (_search != null && _search.IsCompleted)
        {
            if (_searchGeneration == _generation && _search.Status == TaskStatus.RanToCompletion)
            {
                _path = _search.Result;
                _pathStart = _searchStart;
                _status = _path == null ? "No path in terrain data" : "Approximate route to marked exit";
            }
            else if (_searchGeneration == _generation && _search.IsFaulted)
            {
                _status = "Pathfinding failed; retrying";
                DebugWindow.LogError($"Hive_fortress: {_search.Exception}");
            }
            _cancel?.Dispose();
            _cancel = null;
            _search = null;
        }
        if (_search != null || Environment.TickCount64 < _nextSearch) return;
        _nextSearch = Environment.TickCount64 + 750;
        var data = GameController.IngameState.Data;
        var grid = data.RawPathfindingData;
        var dims = data.AreaDimensions;
        if (grid is not { Length: > 0 } || dims.X <= 0 || dims.Y <= 0 || (long)dims.X * dims.Y > 8_000_000)
        {
            _path = null;
            _status = "Terrain data unavailable";
            return;
        }
        // Snapshot memory-backed data on the main thread, then search without touching game objects.
        var snapshot = new int[Math.Min(grid.Length, dims.Y)][];
        for (var i = 0; i < snapshot.Length; i++) snapshot[i] = grid[i] == null ? null : (int[])grid[i].Clone();
        var blockers = _blockers.ToArray();
        var target = _exit.Value;
        _cancel = new CancellationTokenSource();
        var token = _cancel.Token;
        _searchGeneration = _generation;
        _searchStart = start;
        _search = Task.Run(() => GridPath.Find(snapshot, dims.X, dims.Y, start, target, blockers, token), token);
    }

    private sealed class Projection
    {
        public Vector2 Player, Origin, X, Y, Z;
        public float PlayerZ;
        public float[][] Heights;
        private float Height(Vector2 p)
        {
            var x = (int)p.X; var y = (int)p.Y;
            return Heights != null && (uint)y < (uint)Heights.Length && Heights[y] is { } row && (uint)x < (uint)row.Length ? row[x] : 0;
        }
        public Vector2 ToScreen(Vector2 p) => Origin + X * (p.X - Player.X) + Y * (p.Y - Player.Y) + Z * (Height(p) - PlayerZ);
        public Vector2 FromScreen(Vector2 p)
        {
            var det = X.X * Y.Y - Y.X * X.Y;
            if (MathF.Abs(det) < 1e-6f) return Player;
            var result = Player;
            for (var i = 0; i < 4; i++)
            {
                var v = p - Origin - Z * (Height(result) - PlayerZ);
                result = Player + new Vector2((v.X * Y.Y - Y.X * v.Y) / det, (X.X * v.Y - v.X * X.Y) / det);
            }
            return result;
        }
    }

    private Projection MakeProjection(Vector2 playerGrid, Positioned positioned, Render render, VisibleSubMap visible)
    {
        var data = GameController.IngameState.Data;
        var map = GameController.Game.IngameState.IngameUi.Map;
        var subMap = visible == VisibleSubMap.Large ? map.LargeMap.AsObject<SubMap>() : map.SmallMiniMap;
        var zero = data.TranslateGridDeltaToMapDelta(subMap, Vector2.Zero, 0);
        return new Projection
        {
            Player = playerGrid,
            Origin = Graphics.GridToMap(playerGrid, new Vector2(positioned.GridX, positioned.GridY), visible) + zero,
            X = data.TranslateGridDeltaToMapDelta(subMap, Vector2.UnitX, 0) - zero,
            Y = data.TranslateGridDeltaToMapDelta(subMap, Vector2.UnitY, 0) - zero,
            Z = (data.TranslateGridDeltaToMapDelta(subMap, Vector2.Zero, 100) - zero) / 100f,
            PlayerZ = render.UnclampedHeight,
            Heights = data.RawTerrainHeightData
        };
    }
}
