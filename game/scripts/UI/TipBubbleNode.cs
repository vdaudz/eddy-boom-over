using EddyBoomOver.Core.Audio;
using EddyBoomOver.Core.Geometry;
using EddyBoomOver.Core.Tips;
using EddyBoomOver.Game.Audio;
using EddyBoomOver.Game.Render;
using EddyBoomOver.Game.World;
using Godot;
using NVec = System.Numerics.Vector2;

namespace EddyBoomOver.Game.UI;

/// <summary>Comic speech bubble attached to an enemy met for the first time (spec 021). Drawn in world space.</summary>
public partial class TipBubbleNode : Node2D
{
    private const int TitleSize = 38;
    private const int LineSize = 32;
    private const float Padding = 28f;
    private const float FadeOut = 0.25f;
    /// <summary>The bubble follows the enemy smoothly: its position only changes on physics ticks.</summary>
    private const float FollowSharpness = 14f;

    private static readonly StyleBoxFlat Card = Box(Palette.White, 5);
    private static readonly StyleBoxFlat Shadow = Box(Palette.Ink with { A = 0.35f }, 0);

    private readonly TipGuide _guide;
    private Tip? _tip;
    private NVec _anchor;
    private Vector2 _size;
    private TipBubblePlacement _place;
    private float _age;
    private float _fade;
    private float _ghost;
    private bool _closing;

    public TipBubbleNode(TipGuide guide)
    {
        _guide = guide;
        Name = "TipBubble";
        ZIndex = 9;
        Visible = false;
        PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off;
    }

    /// <summary>World rectangle of the bubble, tail excluded.</summary>
    public Rect2 Rect => new(_place.Box.X, _place.Box.Y, _place.Box.Width, _place.Box.Height);

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        if (_guide.Current is { } subject)
        {
            var tip = TipCatalog.For(subject);
            var b = _guide.Target.Bounds;
            var goal = new NVec(b.Center.X, b.Bottom - tip.Lift);
            if (_tip != tip || !Visible || _fade < 1f) Open(tip, goal);
            else _anchor += (goal - _anchor) * MathUtil.SmoothingFactor(FollowSharpness, dt);
        }
        else if (Visible)
        {
            if (!_closing)
            {
                _closing = true;
                AudioManager.Sfx(SfxId.TipClose, 0.55f);
            }
            _fade -= dt / FadeOut;
            if (_fade <= 0f) Visible = false;
        }

        if (!Visible) return;
        _age += dt;
        _place = TipBubbleLayout.Place(_anchor, _size.ToNumerics(), OnScreen.View(this));
        // AS-09: never hide the hero.
        bool hides = GetParent<GameWorld>().Player.Hurtbox.Overlaps(_place.Box);
        _ghost = Mathf.MoveToward(_ghost, hides ? 1f : 0f, dt * 6f);
        Modulate = new Color(1f, 1f, 1f, _fade * (1f - 0.65f * _ghost));
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_tip is not { } tip) return;
        var tail = _anchor.ToGodot();
        float pop = Toon.Pop(_age);
        // Pops out of the enemy.
        DrawSetTransform(tail * (1f - pop), 0f, new Vector2(pop, pop));

        var r = Rect;
        DrawStyleBox(Shadow, new Rect2(r.Position + new Vector2(6f, 9f), r.Size));
        DrawStyleBox(Card, r);

        // Tail: inked, then its root covers the border of the card.
        var root = new Vector2(_place.TailX, r.End.Y - 3f);
        var tip0 = new Vector2(tail.X, MathF.Max(tail.Y, r.End.Y + 14f));
        ReadOnlySpan<Vector2> tri = [root + new Vector2(-20f, 0f), tip0, root + new Vector2(20f, 0f)];
        this.SpanColoredPolygon(tri, Palette.White);
        this.SpanPolyline(tri, Palette.Ink, 5f, true);
        DrawRect(new Rect2(root + new Vector2(-17f, -5f), new Vector2(34f, 6f)), Palette.White);

        float cx = r.GetCenter().X;
        Toon.Text(this, new Vector2(cx, r.Position.Y + 50f), tip.Title, TitleSize, Palette.TntRed, 0, HorizontalAlignment.Center, r.Size.X);
        Toon.Text(this, new Vector2(cx, r.Position.Y + 96f), tip.Line1, LineSize, Palette.Ink, 0, HorizontalAlignment.Center, r.Size.X);
        Toon.Text(this, new Vector2(cx, r.Position.Y + 136f), tip.Line2, LineSize, Palette.Ink, 0, HorizontalAlignment.Center, r.Size.X);
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    private void Open(Tip tip, NVec anchor)
    {
        _tip = tip;
        _anchor = anchor;
        _age = 0f;
        _fade = 1f;
        _ghost = 0f;
        _closing = false;
        float w = MathF.Max(Width(tip.Title, TitleSize), MathF.Max(Width(tip.Line1, LineSize), Width(tip.Line2, LineSize)));
        _size = new Vector2(w + Padding * 2f, 162f);
        Visible = true;
        AudioManager.Sfx(SfxId.TipOpen, 0.85f);
    }

    private static float Width(string text, int size) => Toon.Font.GetStringSize(text, HorizontalAlignment.Left, -1f, size).X;

    private static StyleBoxFlat Box(Color fill, int border)
    {
        var box = new StyleBoxFlat { BgColor = fill, BorderColor = Palette.Ink };
        box.SetBorderWidthAll(border);
        box.SetCornerRadiusAll(26);
        return box;
    }
}
