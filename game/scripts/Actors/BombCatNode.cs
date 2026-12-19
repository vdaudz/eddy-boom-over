using EddyBoomOver.Core.Enemies;
using EddyBoomOver.Core.Level;
using EddyBoomOver.Game.Render;
using EddyBoomOver.Game.World;
using Godot;
using NVec = System.Numerics.Vector2;

namespace EddyBoomOver.Game.Actors;

/// <summary>Chat-Bombe: purple cat with a fuse on its head (spec 002).</summary>
public partial class BombCatNode : CharacterBody2D
{
    private const float Gravity = 2200f;
    private float _time;
    private float _spin;
    private float _happy;

    public BombCat Model { get; private set; } = null!;
    public int Id { get; private set; }
    /// <summary>Set by GameWorld once its explosion has been applied.</summary>
    public bool Blasted { get; set; }
    public NVec LookTarget { get; set; }

    public static BombCatNode Create(int id, BombCatDef def)
    {
        var node = new BombCatNode
        {
            Id = id,
            Model = new BombCat(def.Feet, def.PatrolMinX, def.PatrolMaxX),
            Name = $"BombCat{id}",
            ZIndex = 4,
            Position = new Vector2(def.Feet.X, def.Feet.Y),
        };
        node._time = id * 1.7f;
        return node;
    }

    public override void _Ready()
    {
        CollisionLayer = PhysicsLayers.Bit(PhysicsLayers.Enemies);
        CollisionMask = PhysicsLayers.Bit(PhysicsLayers.World) | PhysicsLayers.Bit(PhysicsLayers.OneWay);
        FloorSnapLength = 10f;
        AddChild(new CollisionShape2D
        {
            Shape = new RectangleShape2D { Size = new Vector2(BombCat.BodySize.X - 8f, BombCat.BodySize.Y - 6f) },
            Position = new Vector2(0f, -(BombCat.BodySize.Y - 6f) / 2f),
        });
    }

    public BombCatEvent Tick(float dt, NVec playerFeet, bool playerAlive)
    {
        _time += dt;
        LookTarget = playerFeet;
        var ev = Model.Update(dt, playerFeet, playerAlive);
        switch (Model.State)
        {
            case BombCatState.Patrolling:
            case BombCatState.FuseLit:
            case BombCatState.Defused:
            {
                var v = Velocity;
                v.X = Model.DesiredVelocityX;
                v.Y = IsOnFloor() ? 0f : MathF.Min(v.Y + Gravity * dt, 1400f);
                Velocity = v;
                MoveAndSlide();
                break;
            }
            case BombCatState.Batted:
            {
                if (Model.BattedTime <= dt + 0.0001f) Velocity = Model.LaunchVelocity.ToGodot();
                Velocity += new Vector2(0f, Gravity * 0.8f * dt);
                _spin += dt * 14f * Model.Direction;
                MoveAndSlide();
                if (GetSlideCollisionCount() > 0) Model.NotifyImpact();
                break;
            }
            case BombCatState.Exploded:
                if (Visible)
                {
                    Visible = false;
                    CollisionLayer = 0;
                    CollisionMask = 0;
                }
                break;
        }

        if (Model.State == BombCatState.Defused) _happy = MathF.Min(1f, _happy + dt * 3f);
        Model.SyncPosition(GlobalPosition.ToNumerics());
        QueueRedraw();
        return ev;
    }

    public void Bat(int direction)
    {
        if (Model.TryBat(direction)) Velocity = Model.LaunchVelocity.ToGodot();
    }

    public void ResetToSpawn()
    {
        if (!Model.ResetIfArmed()) return;
        GlobalPosition = Model.Spawn.ToGodot();
        Velocity = Vector2.Zero;
        _spin = 0f;
    }

    public override void _Draw()
    {
        var m = Model;
        int dir = m.Direction == 0 ? (LookTarget.X < GlobalPosition.X ? -1 : 1) : m.Direction;
        bool lit = m.State is BombCatState.FuseLit or BombCatState.Batted;
        bool defused = m.State == BombCatState.Defused;
        float hop = m.State == BombCatState.FuseLit ? MathF.Abs(MathF.Sin(_time * 14f)) * 8f : MathF.Abs(MathF.Sin(_time * 6f)) * 3f;
        if (defused) hop = 0f;

        float urgency = lit ? 1f - m.FuseRatio : 0f;
        float flash = lit && MathF.Sin(_time * (10f + 30f * urgency)) > 0.2f ? 0.25f + 0.5f * urgency : 0f;
        var body = Palette.CatPurple.Lerp(Palette.TntRed, flash);
        float swell = 1f + 0.12f * urgency;

        DrawSetTransform(new Vector2(0f, -30f - hop), m.State == BombCatState.Batted ? _spin : 0f, new Vector2(dir * swell, swell));
        var c = new Vector2(0f, 0f);

        // Tail.
        float wag = MathF.Sin(_time * 5f) * 8f;
        Toon.Polyline(this, [c + new Vector2(-26f, 12f), c + new Vector2(-42f, 0f), c + new Vector2(-44f + wag, -20f)], 8f, body, 3.5f);
        // Feet.
        for (int i = -1; i <= 1; i += 2)
        {
            float step = defused ? 0f : MathF.Sin(_time * 12f + i) * 4f;
            Toon.Ellipse(this, c + new Vector2(i * 13f + step, 27f), new Vector2(9f, 6f), body.Darkened(0.15f), 3.5f);
        }

        // Ears.
        Toon.Poly(this, [c + new Vector2(-26f, -12f), c + new Vector2(-22f, -42f), c + new Vector2(-6f, -24f)], body, 4f);
        Toon.Poly(this, [c + new Vector2(26f, -12f), c + new Vector2(22f, -42f), c + new Vector2(6f, -24f)], body, 4f);
        Toon.Poly(this, [c + new Vector2(-21f, -18f), c + new Vector2(-20f, -34f), c + new Vector2(-12f, -24f)], Palette.CatPurpleDark, 0f);
        // Body/head blob.
        Toon.Ellipse(this, c, new Vector2(32f, 29f), body, 5f);
        // Belly spots.
        DrawCircle(c + new Vector2(-14f, 14f), 4f, Palette.CatPurpleDark);
        DrawCircle(c + new Vector2(-4f, 19f), 3f, Palette.CatPurpleDark);

        // Fuse from the top of the head.
        float fuseLen = lit ? 6f + 26f * m.FuseRatio : (defused ? 6f : 32f);
        var fuseBase = c + new Vector2(4f, -28f);
        var fuseTip = fuseBase + new Vector2(fuseLen * 0.45f, -fuseLen);
        Toon.Rect(this, new Rect2(fuseBase + new Vector2(-7f, -4f), new Vector2(14f, 8f)), Palette.Ink.Lightened(0.25f), 3f);
        Toon.Polyline(this, [fuseBase, fuseBase + new Vector2(fuseLen * 0.1f, -fuseLen * 0.6f), fuseTip], 4f, Palette.Fuse, 2.5f);
        if (lit)
        {
            float r = 9f + 4f * MathF.Sin(_time * 40f);
            Toon.Poly(this, Toon.Star(fuseTip, r + 6f, r * 0.45f, 7, _time * 10f), Palette.SparkHot, 2.5f);
            Toon.Poly(this, Toon.Star(fuseTip, r, r * 0.4f, 5, -_time * 14f), Palette.Spark, 0f);
        }

        // Face.
        var look = (new Vector2(LookTarget.X, LookTarget.Y - 50f) - GlobalPosition).Normalized() * new Vector2(dir, 1f);
        if (defused)
        {
            DrawArc(c + new Vector2(-10f, -4f), 7f, Mathf.Pi + 0.3f, Mathf.Tau - 0.3f, 8, Palette.Ink, 4f, true);
            DrawArc(c + new Vector2(12f, -4f), 7f, Mathf.Pi + 0.3f, Mathf.Tau - 0.3f, 8, Palette.Ink, 4f, true);
            DrawArc(c + new Vector2(1f, 8f), 8f, 0.3f, Mathf.Pi - 0.3f, 10, Palette.Ink, 3.5f, true);
            float hy = -70f - 10f * _happy - 4f * MathF.Sin(_time * 3f);
            DrawCircle(c + new Vector2(-5f, hy), 7f * _happy, Palette.Heart);
            DrawCircle(c + new Vector2(5f, hy), 7f * _happy, Palette.Heart);
            DrawColoredPolygon([c + new Vector2(-12f, hy + 2f), c + new Vector2(12f, hy + 2f), c + new Vector2(0f, hy + 14f * _happy)], Palette.Heart);
        }
        else
        {
            float eye = lit ? 11f + 2f * urgency : 10f;
            Toon.Eye(this, c + new Vector2(-10f, -6f), eye, look, Palette.CatEye, lit ? 0.3f : 0.45f);
            Toon.Eye(this, c + new Vector2(12f, -6f), eye, look, Palette.CatEye, lit ? 0.3f : 0.45f);
            // Mouth with fangs.
            var mo = c + new Vector2(1f, 10f);
            if (lit) Toon.Ellipse(this, mo + new Vector2(0f, 2f), new Vector2(8f, 6f + 3f * urgency), Palette.Mouth, 3f);
            else DrawPolyline([mo + new Vector2(-8f, 0f), mo + new Vector2(-3f, 3f), mo + new Vector2(0f, 0f), mo + new Vector2(3f, 3f), mo + new Vector2(8f, 0f)], Palette.Ink, 3f, true);
            Toon.Poly(this, [mo + new Vector2(-6f, 1f), mo + new Vector2(-3f, 1f), mo + new Vector2(-4.5f, 8f)], Palette.White, 2f);
            Toon.Poly(this, [mo + new Vector2(3f, 1f), mo + new Vector2(6f, 1f), mo + new Vector2(4.5f, 8f)], Palette.White, 2f);
            // Whiskers.
            for (int i = -1; i <= 1; i += 2)
            {
                DrawLine(c + new Vector2(i * 18f, 6f), c + new Vector2(i * 38f, 2f), Palette.Ink, 2f, true);
                DrawLine(c + new Vector2(i * 18f, 10f), c + new Vector2(i * 38f, 12f), Palette.Ink, 2f, true);
            }
        }

        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        if (m.State == BombCatState.Batted)
        {
            for (int i = 0; i < 3; i++)
                DrawLine(new Vector2(-Model.Direction * (40f + i * 10f), -40f + i * 14f), new Vector2(-Model.Direction * (80f + i * 16f), -40f + i * 14f), Palette.White, 4f, true);
        }
    }
}
