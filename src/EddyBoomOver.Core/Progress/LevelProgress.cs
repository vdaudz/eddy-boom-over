namespace EddyBoomOver.Core.Progress;

/// <summary>Progress bar toward EXIT (CH-05).</summary>
public sealed class LevelProgress
{
    public LevelProgress(float startX, float exitX)
    {
        StartX = startX;
        ExitX = exitX;
    }

    public float StartX { get; }
    public float ExitX { get; }
    public float Current { get; private set; }
    public float Best { get; private set; }

    public static float Ratio(float x, float startX, float exitX)
    {
        if (MathF.Abs(exitX - startX) < 0.0001f) return 1f;
        return Math.Clamp((x - startX) / (exitX - startX), 0f, 1f);
    }

    public void Update(float playerX)
    {
        Current = Ratio(playerX, StartX, ExitX);
        Best = MathF.Max(Best, Current);
    }
}
