namespace EddyBoomOver.Core.Title;

public enum TitlePhase { Fuse, Boom, Title, Leaving, Done }

/// <summary>
/// Timing of the opening (spec 020): burning fuse, BOOM, title screen, then a fade to the map.
/// The fade also keeps the press that leaves the title from being read by the map (TI-07).
/// </summary>
public sealed class TitleSequence
{
    public const float FuseDuration = 0.5f;
    public const float BoomDuration = 1.5f;
    public const float FadeDuration = 0.35f;

    /// <summary>Longest step: a loading hitch must not swallow the intro or the fade (TI-05).</summary>
    public const float MaxStep = 1f / 15f;

    private float _phaseTime;
    private float _sinceImage;
    private float _flash;

    public TitlePhase Phase { get; private set; } = TitlePhase.Fuse;

    /// <summary>0 to 1 along the fuse.</summary>
    public float FuseProgress => Phase == TitlePhase.Fuse ? Math.Clamp(_phaseTime / FuseDuration, 0f, 1f) : 1f;

    /// <summary>Seconds since the picture appeared.</summary>
    public float SinceImage => _sinceImage;

    /// <summary>White flash opacity, 1 at the BOOM.</summary>
    public float Flash => _flash;

    /// <summary>Black fade opacity while leaving.</summary>
    public float FadeOut => Phase switch
    {
        TitlePhase.Leaving => Math.Clamp(_phaseTime / FadeDuration, 0f, 1f),
        TitlePhase.Done => 1f,
        _ => 0f,
    };

    /// <summary>Punch at the BOOM, then a slow breathing zoom. Never below 1: the picture always covers the screen.</summary>
    public float Zoom => 1f + 0.22f * MathF.Exp(-_sinceImage * 5f) + 0.015f * (1f - MathF.Cos(_sinceImage * 0.3f));

    /// <summary>Advances the sequence. True on the single frame of the BOOM.</summary>
    public bool Update(float dt)
    {
        dt = Math.Clamp(dt, 0f, MaxStep);
        _phaseTime += dt;
        if (Phase != TitlePhase.Fuse) _sinceImage += dt;
        _flash = MathF.Max(0f, _flash - dt * 2.5f);

        switch (Phase)
        {
            case TitlePhase.Fuse when _phaseTime >= FuseDuration:
                Enter(TitlePhase.Boom);
                _flash = 1f;
                return true;
            case TitlePhase.Boom when _phaseTime >= BoomDuration:
                Enter(TitlePhase.Title);
                break;
            case TitlePhase.Leaving when _phaseTime >= FadeDuration:
                Enter(TitlePhase.Done);
                break;
        }

        return false;
    }

    /// <summary>Any key: skips the intro, or leaves the title screen.</summary>
    public void Press()
    {
        switch (Phase)
        {
            case TitlePhase.Fuse or TitlePhase.Boom:
                _sinceImage = MathF.Max(_sinceImage, BoomDuration);
                _flash = 0f;
                Enter(TitlePhase.Title);
                break;
            case TitlePhase.Title:
                Enter(TitlePhase.Leaving);
                break;
        }
    }

    private void Enter(TitlePhase phase)
    {
        Phase = phase;
        _phaseTime = 0f;
    }
}
