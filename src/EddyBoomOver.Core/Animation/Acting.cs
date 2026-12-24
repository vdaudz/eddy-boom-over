using EddyBoomOver.Core.Enemies;

namespace EddyBoomOver.Core.Animation;

/// <summary>
/// Stage directions of the enemies (spec 019, CP-21): what the whole body wants to do in each state of the game rules.
/// Every attack is announced by the opposite movement. <see cref="BodyMotion"/> turns the cue into flesh.
/// </summary>
public static class Acting
{
    /// <summary>Time the body stays thrown forward after an attack.</summary>
    private const float ThrowThrough = 0.26f;

    public static Cue Chomper(ChomperState state, float stateTime, float clock)
    {
        switch (state)
        {
            case ChomperState.Snapping:
                return stateTime < 0.2f ? new Cue(1.15f, 1.16f) : new Cue(0.1f, 0.96f);
            case ChomperState.Stunned:
                return new Cue(0.55f * MathF.Sin(clock * 3.2f), 0.88f + 0.04f * MathF.Sin(clock * 6.4f));
            default:
                const float telegraph = Enemies.Chomper.WaitDuration - Enemies.Chomper.TelegraphDuration;
                float coil = Damp.Step(telegraph, Enemies.Chomper.WaitDuration - 0.12f, stateTime);
                float sway = 0.22f * MathF.Sin(clock * 2.3f), breath = 1f + 0.04f * MathF.Sin(clock * 2.6f);
                return new Cue(float.Lerp(sway, -1.1f, coil), float.Lerp(breath, 0.84f, coil));
        }
    }

    /// <param name="sinceThrow">Seconds since the last grenade left the paw.</param>
    public static Cue Grenadier(GrenadierState state, float aim, float sinceThrow, float clock)
    {
        if (state == GrenadierState.Stunned) return new Cue(0.6f * MathF.Sin(clock * 4f), 0.92f + 0.05f * MathF.Sin(clock * 8f));
        if (state == GrenadierState.Aiming)
        {
            float k = Damp.Step(0f, 0.75f, aim);
            return new Cue(-1.1f * k, 1f - 0.13f * k);
        }

        if (sinceThrow < ThrowThrough) return new Cue(1.25f, 1.12f);
        return new Cue(0.16f * MathF.Sin(clock * 1.75f), 1f + 0.035f * MathF.Sin(clock * 3.5f));
    }

    public static Cue BuffCat(BuffCatState state, float stateTime, float flexDuration, float clock)
    {
        switch (state)
        {
            case BuffCatState.Flexing:
                // Shows off first: swollen chest, on tiptoe. Then crouches, ready to leap.
                float crouch = Damp.Step(0.62f, 0.9f, stateTime / flexDuration);
                return new Cue(float.Lerp(-0.3f, -1f, crouch), float.Lerp(1.09f, 0.82f, crouch));
            case BuffCatState.Charging:
                return new Cue(1.05f, 1.06f + 0.03f * MathF.Sin(clock * 22f));
            case BuffCatState.Recovering:
                // Skids to a stop, then pants, bent over.
                return stateTime < 0.26f ? new Cue(-0.8f, 0.9f) : new Cue(0.6f, 0.93f + 0.045f * MathF.Sin(clock * 11f));
            case BuffCatState.Dazed:
                return new Cue(0.75f * MathF.Sin(clock * 4.2f), 0.92f + 0.05f * MathF.Sin(clock * 8.4f));
            default:
                return new Cue(-0.12f, 1f + 0.025f * MathF.Sin(clock * 3.2f));
        }
    }

    public static Cue Boss(BossState state, BossLaserPhase laser, float laserTime, float clock)
    {
        switch (state)
        {
            case BossState.Vulnerable:
                return new Cue(0.8f * MathF.Sin(clock * 2.7f), 0.94f + 0.05f * MathF.Sin(clock * 5.4f));
            case BossState.Hurt:
                return new Cue(-1.1f, 0.86f);
            case BossState.Defeated:
                return new Cue(-0.25f, 0.6f);
        }

        if (state == BossState.Active && laser == BossLaserPhase.Telegraph)
        {
            float k = Damp.Step(0f, 0.8f, laserTime / SupremeBossCat.LaserTelegraphDuration);
            return new Cue(-0.95f * k, 1f - 0.13f * k + 0.012f * k * MathF.Sin(clock * 40f));
        }

        if (state == BossState.Active && laser == BossLaserPhase.Firing)
            return new Cue(0.85f, 1.08f + 0.012f * MathF.Sin(clock * 46f));

        // Rocks from one foot to the other.
        return new Cue(0.3f * MathF.Sin(clock * 1.8f), 1f + 0.03f * MathF.Sin(clock * 3.6f));
    }
}
