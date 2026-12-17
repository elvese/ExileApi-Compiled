using System.Windows.Forms;
using ExileCore.Shared.Interfaces;
using ExileCore.Shared.Nodes;
using SharpDX;

namespace Hive_fortress;

public class Hive_fortressSettings : ISettings
{
    public ToggleNode Enable { get; set; } = new(false);
    public HotkeyNode MarkExit { get; set; } = new(Keys.F8);
    public HotkeyNode MarkBlocker { get; set; } = new(Keys.F9);
    public HotkeyNode ClearRoute { get; set; } = new(Keys.F10);
    public RangeNode<int> BlockerRadius { get; set; } = new(12, 3, 40);
    public ColorNode RouteColor { get; set; } = new(new Color(255, 185, 35, 255));
    public RangeNode<float> LineWidth { get; set; } = new(3f, 1f, 10f);
    public ToggleNode ShowStatus { get; set; } = new(true);
}
