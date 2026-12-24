namespace EddyBoomOver.Game.UI;

/// <summary>Read-only audio observation hooks for WorldMapNode (spec 022).</summary>
public partial class WorldMapNode
{
    internal int AudioSelectedIndex => _nav.SelectedIndex;
    internal float AudioShakeTimer => _shakeTimer;
}
