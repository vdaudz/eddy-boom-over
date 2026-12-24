using EddyBoomOver.Core.Audio;
using EddyBoomOver.Core.Fx;
using EddyBoomOver.Core.Geometry;
using EddyBoomOver.Core.Input;
using EddyBoomOver.Core.Title;
using EddyBoomOver.Game.Audio;
using EddyBoomOver.Game.Input;
using EddyBoomOver.Game.Render;
using Godot;

namespace EddyBoomOver.Game.UI;

/// <summary>
/// Opening and title screen (spec 020): fuse, BOOM, then the illustration with a slow zoom and rising embers.
/// The only bitmap of the game; it is released with this node when the map opens.
/// </summary>
public partial class TitleNode : Control
{
    private const string ImagePath = "res://assets/title/title.jpg";

    private readonly Action _onDone;
    private readonly ScreenShake _shake = new(maxOffset: 40f);
    private readonly HoldCombo _quitCombo = new(1.0f);
    private Texture2D? _image;
    private int _embers;
    private bool _left;
    private TitlePhase _lastPhase = TitlePhase.Fuse;
    private bool _titleRevealed;

    public TitleNode() : this(() => { }) { }

    public TitleNode(Action onDone)
    {
        _onDone = onDone;
        Name = "Title";
        MouseFilter = MouseFilterEnum.Ignore;
        TextureFilter = TextureFilterEnum.LinearWithMipmaps;
    }

    public TitleSequence Sequence { get; } = new();

    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        _image = ResourceLoader.Load<Texture2D>(ImagePath);
        _embers = FxQuality.Select(OS.GetCmdlineUserArgs(), Engine.GetArchitectureName()).Scale(70);
        AudioManager.Sfx(SfxId.TitleFuse);
    }

    public override void _Input(InputEvent e)
    {
        if (!IsAnyPress(e)) return;
        Sequence.Press();
        SyncAudio(boomed: false);
    }

    /// <summary>TI-09: any key or button, except the ones that quit (Q, Select + Start) or mute (M).</summary>
    private static bool IsAnyPress(InputEvent e) => e switch
    {
        InputEventKey { Pressed: true, Echo: false } => !e.IsAction(ActionNames.Quit) && !e.IsAction(ActionNames.Mute),
        InputEventJoypadButton { Pressed: true } => !Godot.Input.IsActionPressed(ActionNames.Restart) && !e.IsAction(ActionNames.Restart),
        InputEventMouseButton { Pressed: true } => true,
        _ => false,
    };

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        bool select = Godot.Input.IsActionPressed(ActionNames.Restart);
        bool start = Godot.Input.IsActionPressed(ActionNames.Pause);
        if (_quitCombo.Update(select, start, dt) || Godot.Input.IsActionJustPressed(ActionNames.Quit))
        {
            GetTree().Quit();
            return;
        }

        bool boomed = Sequence.Update(dt);
        if (boomed) _shake.Add(1f);
        SyncAudio(boomed);
        _shake.Update(dt);
        QueueRedraw();

        if (_left || Sequence.Phase != TitlePhase.Done) return;
        _left = true;
        _onDone();
    }

    private void SyncAudio(bool boomed)
    {
        if (boomed) AudioManager.Sfx(SfxId.Explosion);
        if (!_titleRevealed && (Sequence.Phase == TitlePhase.Title || (Sequence.Phase == TitlePhase.Boom && Sequence.SinceImage >= 0.9f)))
        {
            _titleRevealed = true;
            AudioManager.Sfx(SfxId.TitleStinger);
        }

        if (Sequence.Phase == TitlePhase.Leaving && _lastPhase != TitlePhase.Leaving)
            AudioManager.Sfx(SfxId.TitleStart);

        _lastPhase = Sequence.Phase;
    }

    public override void _Draw()
    {
        var size = GetViewportRect().Size;
        DrawRect(new Rect2(Vector2.Zero, size), new Color("0b0708"));
        if (Sequence.Phase == TitlePhase.Fuse)
        {
            DrawFuse(size);
            return;
        }

        if (_image is not null)
        {
            var img = _image.GetSize();
            var (pos, fit) = CoverFit.Place(new(size.X, size.Y), new(img.X, img.Y), Sequence.Zoom, _shake.Offset);
            DrawTextureRect(_image, new Rect2(pos.X, pos.Y, fit.X, fit.Y), false);
        }

        DrawEmbers(size);
        DrawTitle(size);
        if (Sequence.Flash > 0f) DrawRect(new Rect2(Vector2.Zero, size), Palette.ExplosionCore with { A = Sequence.Flash });
        DrawBoom(size);
        if (Sequence.FadeOut > 0f) DrawRect(new Rect2(Vector2.Zero, size), Colors.Black with { A = Sequence.FadeOut });
    }

    /// <summary>The spark eats the fuse from the left edge to the center.</summary>
    private void DrawFuse(Vector2 size)
    {
        const int n = 24;
        float p = Sequence.FuseProgress;
        Vector2 At(float t) => new(size.X * (0.12f + 0.38f * t), size.Y * 0.5f + 46f * MathF.Sin(t * 7f) * (1f - t));

        Span<Vector2> rope = stackalloc Vector2[n];
        for (int i = 0; i < n; i++) rope[i] = At(p + (1f - p) * i / (n - 1f));
        if (p < 0.98f) Toon.Polyline(this, rope, 9f, Palette.Fuse, 4f);

        var spark = At(p);
        Toon.Glow(this, spark, 190f, Palette.SparkHot with { A = 0.55f });
        Toon.Glow(this, spark, 70f, Palette.Spark);
        int frame = (int)(p * 30f);
        for (int i = 0; i < 12; i++)
        {
            float a = Mathf.Tau * Toon.Hash(i, frame);
            var dir = new Vector2(MathF.Cos(a), MathF.Sin(a));
            DrawLine(spark + dir * 12f, spark + dir * (30f + 60f * Toon.Hash(frame, i)), Palette.Spark, 4f);
        }
    }

    /// <summary>Embers rising from the flames: pure functions of time, all with the same texture (one batch).</summary>
    private void DrawEmbers(Vector2 size)
    {
        float t = Sequence.SinceImage;
        for (int i = 0; i < _embers; i++)
        {
            float life = 3.5f + 4f * Toon.Hash(i, 1);
            float k = (t / life + Toon.Hash(i, 2)) % 1f;
            float x = size.X * Toon.Hash(i, 3) + 55f * MathF.Sin(t * (0.6f + Toon.Hash(i, 4)) + i);
            float y = size.Y * (1.05f - 1.05f * k);
            float alpha = MathF.Sin(k * Mathf.Pi) * (0.65f + 0.35f * MathF.Sin(t * 9f + i * 2.4f));
            float r = 4f + 8f * Toon.Hash(i, 5);
            Toon.Glow(this, new Vector2(x, y), r * 2.6f, Palette.SparkHot with { A = alpha * 0.45f });
            Toon.Glow(this, new Vector2(x, y), r, Palette.GoldGlow with { A = alpha });
        }
    }

    private void DrawBoom(Vector2 size)
    {
        const float life = 0.85f;
        float t = Sequence.SinceImage;
        if (Sequence.Phase != TitlePhase.Boom || t > life) return;
        float pop = Toon.Pop(t);
        float a = Mathf.Clamp((life - t) / 0.25f, 0f, 1f);
        DrawSetTransform(size * 0.5f, -0.09f, new Vector2(pop, pop));
        Toon.Text(this, new Vector2(12f, 116f), "BOOM !", 300, Palette.Ink with { A = a }, 44, HorizontalAlignment.Center, 1800f);
        Toon.Text(this, new Vector2(0f, 100f), "BOOM !", 300, Palette.FireDeep with { A = a }, 44, HorizontalAlignment.Center, 1800f);
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    private void DrawTitle(Vector2 size)
    {
        float t = Sequence.SinceImage - 0.9f;
        if (t <= 0f) return;
        float pop = Toon.Pop(t) * (1f + 0.012f * MathF.Sin(t * 2.2f));
        DrawSetTransform(new Vector2(size.X * 0.5f, size.Y - 128f), -0.02f, new Vector2(pop, pop));
        Toon.Text(this, new Vector2(7f, 58f), "EDDY BOOM OVER", 122, Palette.Ink, 40, HorizontalAlignment.Center, 1900f);
        Toon.Text(this, new Vector2(0f, 48f), "EDDY BOOM OVER", 122, Palette.Gold, 30, HorizontalAlignment.Center, 1900f);
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);

        if (Sequence.Phase == TitlePhase.Boom) return;
        float blink = 0.88f + 0.12f * MathF.Sin(t * 4f);
        Toon.Text(this, new Vector2(size.X * 0.5f, size.Y - 26f), "APPUIE SUR UNE TOUCHE", 40, Palette.White with { A = blink }, 14, HorizontalAlignment.Center, 1200f);
    }
}
