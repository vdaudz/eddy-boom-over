using EddyBoomOver.Core.Player;

namespace EddyBoomOver.Core.Input;

/// <summary>
/// Scripted inputs for demos and in-engine self tests (IP-07).
/// "Pressed" flags are only true on the first sampled frame of a step.
/// </summary>
public sealed class InputTimeline
{
    private readonly List<(float Duration, PlayerInput Input)> _steps = new();
    private int _index;
    private float _elapsed;
    private bool _firstFrame = true;

    public bool IsFinished => _index >= _steps.Count;
    public int StepIndex => _index;

    public InputTimeline Add(float seconds, PlayerInput input)
    {
        _steps.Add((seconds, input));
        return this;
    }

    public InputTimeline Wait(float seconds) => Add(seconds, PlayerInput.None);

    public PlayerInput Sample(float dt)
    {
        while (_index < _steps.Count && _elapsed >= _steps[_index].Duration)
        {
            _elapsed -= _steps[_index].Duration;
            _index++;
            _firstFrame = true;
        }

        if (IsFinished) return PlayerInput.None;

        var input = _steps[_index].Input;
        if (!_firstFrame)
        {
            input = input with { JumpPressed = false, AttackPressed = false, DefusePressed = false };
        }

        _firstFrame = false;
        _elapsed += dt;
        return input;
    }
}
