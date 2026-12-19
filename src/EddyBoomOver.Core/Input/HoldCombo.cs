namespace EddyBoomOver.Core.Input;

/// <summary>Fires once when two buttons are held together long enough (IP-04, Select+Start = quit).</summary>
public sealed class HoldCombo
{
    private float _held;
    private bool _fired;

    public HoldCombo(float requiredSeconds = 1.0f) => RequiredSeconds = requiredSeconds;

    public float RequiredSeconds { get; }
    public float Progress => Math.Clamp(_held / RequiredSeconds, 0f, 1f);

    public bool Update(bool first, bool second, float dt)
    {
        if (!(first && second))
        {
            _held = 0f;
            _fired = false;
            return false;
        }

        _held += dt;
        if (_fired || _held < RequiredSeconds) return false;
        _fired = true;
        return true;
    }
}
