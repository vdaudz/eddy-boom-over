using EddyBoomOver.Core.Enemies;
using EddyBoomOver.Core.Fx;
using EddyBoomOver.Game.Fx;
using EddyBoomOver.Game.Render;
using Godot;
using NVec = System.Numerics.Vector2;

namespace EddyBoomOver.Game.Actors;

public partial class TntNode : Node2D
{
    /// <summary>Local-space area covered by the drawing, for off-screen culling (PF-05). Crate and fuse sparks.</summary>
    public static readonly Rect2 CullBounds = new Rect2(-90f, -150f, 180f, 170f);

    private float _time;
    private readonly RateEmitter _sparks = new();

    public TntCrate Model { get; private set; } = null!;
    public int Id { get; private set; }
    public bool Blasted { get; set; }

    public static TntNode Create(int id, NVec feet) => new()
    {
        Id = id,
        Model = new TntCrate(feet),
        Position = new Vector2(feet.X, feet.Y),
        Name = $"Tnt{id}",
        ZIndex = 3,
    };

    public void Tick(float dt)
    {
        _time += dt;
        Model.Update(dt);
        if (Model.State == TntState.Exploded) Visible = false;
        if (Model.State != TntState.Primed) return;
        if (FxSystem.Current is not { } fx) return;
        float s = TntCrate.Size.X;
        var tip = GlobalPosition + new Vector2(-s / 2f + s * 0.7f, -s - 16f);
        fx.FuseSparks(tip, _sparks.Step(dt, fx.Rate(FxSystem.FuseSparksPerSecond)));
        fx.Glow(tip, 50f + 10f * MathF.Sin(_time * 40f), Palette.SparkHot with { A = 0.75f });
        fx.Glow(GlobalPosition + new Vector2(0f, -s / 2f), s * 1.6f, Palette.TntRed with { A = 0.35f + 0.25f * MathF.Sin(_time * 24f) });
    }

    /// <summary>Redraw at most once per rendered frame (spec 011, PF-18), and only while the fuse burns.</summary>
    public override void _Process(double delta)
    {
        if (Model.State == TntState.Primed) OnScreen.RedrawIfVisible(this, CullBounds);
    }

    public override void _Draw()
    {
        float s = TntCrate.Size.X;
        bool primed = Model.State == TntState.Primed;
        var shake = primed ? new Vector2(MathF.Sin(_time * 70f) * 3f, 0f) : Vector2.Zero;
        float blink = primed && MathF.Sin(_time * 40f) > 0f ? 1f : 0f;
        float beat = primed ? 1f + 0.06f * MathF.Abs(MathF.Sin(_time * 12f)) : 1f;
        Toon.GroundShadow(this, new Vector2(0f, 2f), s * 0.75f, 0.35f);

        // Scale around the base so the crate swells like a heartbeat when primed.
        DrawSetTransform(shake, 0f, new Vector2(beat, beat));
        var o = new Vector2(-s / 2f, -s);
        var wood = Palette.Crate.Lerp(Palette.White, 0.4f * blink);
        DrawRect(new Rect2(o, new Vector2(s, s)), wood);
        // Planks: alternate tones, grain, darker bottom, lit top edge.
        for (int i = 0; i < 4; i++)
        {
            var plank = new Rect2(o + new Vector2(0f, i * s / 4f), new Vector2(s, s / 4f));
            if (i % 2 == 1) DrawRect(plank, wood.Darkened(0.07f));
            DrawLine(plank.Position + new Vector2(0f, s / 4f), plank.Position + new Vector2(s, s / 4f), Palette.CrateDark, 2.5f);
            float g = Toon.Hash(i, Id);
            DrawLine(plank.Position + new Vector2(8f + g * 20f, s / 8f), plank.Position + new Vector2(22f + g * 30f, s / 8f), Palette.CrateDark with { A = 0.6f }, 2f, true);
        }

        DrawRect(new Rect2(o + new Vector2(0f, s * 0.82f), new Vector2(s, s * 0.18f)), Palette.Ink with { A = 0.18f });
        DrawRect(new Rect2(o, new Vector2(s, 5f)), Palette.White with { A = 0.22f });
        // Frame + corner nails.
        DrawRect(new Rect2(o + new Vector2(5f, 5f), new Vector2(s - 10f, s - 10f)), Palette.CrateDark, false, 3.6f);
        foreach (var n in (Vector2[])[new(7f, 7f), new(s - 7f, 7f), new(7f, s - 7f), new(s - 7f, s - 7f)])
        {
            DrawCircle(o + n, 2.8f, Palette.Ink);
            DrawCircle(o + n + new Vector2(-0.6f, -0.6f), 1.2f, Palette.Metal);
        }

        Toon.Closed(this, [o, o + new Vector2(s, 0f), o + new Vector2(s, s), o + new Vector2(0f, s)], Palette.Ink, 2.8f);
        // Label with subtle brass rivets.
        var label = new Rect2(o + new Vector2(8f, s * 0.32f), new Vector2(s - 16f, s * 0.36f));
        Toon.Rect(this, label, Palette.TntRed, 2.2f);
        DrawRect(new Rect2(label.Position, new Vector2(label.Size.X, 4f)), Palette.White with { A = 0.25f });
        DrawCircle(label.Position + new Vector2(5f, 5f), 1.6f, Palette.Ink);
        DrawCircle(new Vector2(label.End.X - 5f, label.Position.Y + 5f), 1.6f, Palette.Ink);
        Toon.Text(this, o + new Vector2(s / 2f, s * 0.62f), "TNT", 24, Palette.White, 5, HorizontalAlignment.Center, s);
        if (primed)
        {
            var cap = o + new Vector2(s * 0.6f, 0f);
            var tip = o + new Vector2(s * 0.7f, -16f);
            Toon.Rect(this, new Rect2(cap + new Vector2(-6f, -4f), new Vector2(12f, 7f)), Palette.FuseCap, 2.0f);
            Toon.Polyline(this, [cap + new Vector2(0f, -2f), tip], 4.2f, Palette.Fuse, 1.8f);
            Toon.Glow(this, tip, 34f, Palette.Spark with { A = 0.4f });
            Toon.Poly(this, Toon.Star(stackalloc Vector2[16],tip, 17f, 5.5f, _time * 12f), Palette.SparkHot, 1.8f);
            Toon.Poly(this, Toon.Star(stackalloc Vector2[12],tip, 10.5f, 3.8f, -_time * 16f), Palette.Spark, 0f);
            DrawCircle(tip, 4f, Palette.ExplosionCore);
            DrawCircle(tip, 2.2f, Palette.White);
        }

        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }
}
