using EddyBoomOver.Core.Animation;
using EddyBoomOver.Core.Fx;
using Godot;
using NVec = System.Numerics.Vector2;

namespace EddyBoomOver.Game.Render;

/// <summary>Whole-body pose of the monster, facing right with the ground at Y = 0. Hands and feet are where they really are, after the body has bent.</summary>
public readonly record struct MonsterPose(SpineWarp Spine, Vector2 HandL, Vector2 HandR, Vector2 FootL, Vector2 FootR, float Mouth, Vector2 Look, float Lid, float Belly, bool Dazed);

/// <summary>
/// One-tooth monster (grenadiers and the "Monstre" potion), drawn as a single lump of flesh that bends from the hips to the crown (CP-24).
/// To be called between <see cref="Paint.BeginInk"/> and <see cref="Paint.End"/>; the front arm comes separately, over the accessories.
/// </summary>
public static class MonsterArt
{
    private const float InkWidth = 2.8f, Grain = 78f;
    public static readonly NVec Waist = new(0f, -24f);
    public const float SpineLength = 72f;

    /// <summary>Front shoulder, before the body bends.</summary>
    public static readonly Vector2 Shoulder = new(32f, -50f);

    public static void Body(CanvasItem c, Transform2D place, Color body, float time, in MonsterPose p)
    {
        var far = body.Darkened(0.18f);
        Paint.Place(c, place);
        Leg(c, p.Spine, new Vector2(-15f, -26f), p.FootL, far, 0f);
        Leg(c, p.Spine, new Vector2(16f, -26f), p.FootR, body.Darkened(0.06f), 0f);
        Arm(c, p.Spine, new Vector2(-30f, -60f), p.HandL, far, -1f, 0f);
        // Under the body too: the shoulder that melts over it always has flesh behind.
        if (!Paint.Inking) Arm(c, p.Spine, Shoulder, p.HandR, body, 1f, 0f);

        // Pear: heavy belly that jiggles, narrow crown.
        float b = p.Belly;
        Paint.Bend(p.Spine);
        Paint.Smooth(c,
        [
            new(2f, -106f), new(18f, -101f), new(28f, -86f), new(34f, -64f), new(43f + b, -42f), new(38f + b, -22f), new(20f, -12f),
            new(-2f, -11f), new(-24f, -13f), new(-40f + b, -24f), new(-42f + b, -44f), new(-34f, -66f), new(-26f, -88f), new(-14f, -102f),
        ], body, CharacterMaterial.Leather, InkWidth, 0.4f, 0.34f, Grain, new Vector2(0f, -57f));
        Paint.Patch(c, Toon.EllipsePoints(stackalloc Vector2[20], new Vector2(9f + b, -28f), new Vector2(25f, 12f)), body.Lightened(0.22f) with { A = 0.5f });
        Paint.Unbend();
        ReadOnlySpan<Vector2> spots = [new(-27f, -50f), new(-20f, -34f), new(-24f, -72f)];
        for (int i = 0; i < 3 && !Paint.Inking; i++)
        {
            Paint.Place(c, place * Paint.On(p.Spine, spots[i]));
            Paint.Oval(c, Vector2.Zero, Vector2.One * (4.6f - i * 0.9f), body.Darkened(0.24f), 0f);
        }

        Paint.Place(c, place);
        Face(c, place, body, time, p);
        Paint.Place(c, place);
    }

    /// <summary>Front arm: over the belly and over whatever the monster wears.</summary>
    public static void FrontArm(CanvasItem c, Transform2D place, Color body, in MonsterPose p)
    {
        Paint.Place(c, place);
        Arm(c, p.Spine, Shoulder, p.HandR, body, 1f, 0.4f);
    }

    private static void Face(CanvasItem c, Transform2D place, Color body, float time, in MonsterPose p)
    {
        // The jaw drops with the roar and pulls the lips with it.
        float open = 4f + 17f * p.Mouth, w = 21f - 2f * p.Mouth;
        var m = new Vector2(4f, -56f);
        Paint.Bend(p.Spine);
        Paint.Smooth(c, [m + new Vector2(-w, 0f), m + new Vector2(-w * 0.4f, -3.4f), m + new Vector2(w * 0.4f, -3.4f), m + new Vector2(w, 0f), m + new Vector2(w * 0.78f, open * 0.66f), m + new Vector2(0f, open), m + new Vector2(-w * 0.78f, open * 0.66f)],
            Palette.Mouth.Darkened(0.12f), CharacterMaterial.Slick, 4.4f, 0f, 0.25f);
        float tongue = Mathf.Clamp((p.Mouth - 0.25f) * 3f, 0f, 1f);
        if (tongue > 0.1f) Paint.Patch(c, Toon.EllipsePoints(stackalloc Vector2[14], m + new Vector2(2f, open * 0.72f), new Vector2(w * 0.5f, open * 0.22f) * tongue), Palette.Pink);
        var ivory = new Color("f6ecd0");
        if (!Paint.Inking)
        {
            // Underbite: the two lower teeth ride on the jaw.
            Paint.Poly(c, [m + new Vector2(-w * 0.66f, open * 0.72f), m + new Vector2(-w * 0.56f, open * 0.2f - 5f), m + new Vector2(-w * 0.44f, open * 0.2f - 6f), m + new Vector2(-w * 0.26f, open * 0.92f)], ivory, CharacterMaterial.Horn, 2.6f, Mathf.Pi / 2f, 0.14f);
            Paint.Poly(c, [m + new Vector2(w * 0.4f, open * 0.86f), m + new Vector2(w * 0.55f, open * 0.3f - 3f), m + new Vector2(w * 0.72f, open * 0.68f)], ivory, CharacterMaterial.Horn, 2.6f, Mathf.Pi / 2f, 0.14f);
        }

        Paint.Unbend();
        if (Paint.Inking) return;
        // One big eye, one small. The lids carry the mood.
        float cycle = (time * 0.27f) % 1f;
        float blink = cycle < 0.95f || p.Mouth > 0.6f ? 0f : 1f - MathF.Abs(cycle - 0.975f) / 0.025f;
        for (int i = 0; i < 2; i++)
        {
            float r = i == 0 ? 10f : 14.5f;
            Paint.Place(c, place * Paint.On(p.Spine, i == 0 ? new Vector2(-7f, -78f) : new Vector2(16f, -80f)));
            if (p.Dazed)
            {
                Paint.Oval(c, Vector2.Zero, new Vector2(r, r), Palette.CatEye, 2.5f);
                Toon.DeadEye(c, Vector2.Zero, r * 0.46f);
            }
            else
            {
                CartoonEye.Draw(c, Vector2.Zero, new Vector2(r, r), new Gaze(p.Look, MathF.Max(p.Lid, blink), i == 0 ? 0.3f : -0.24f, 0.38f), Palette.CatEye, body.Darkened(0.12f), CharacterMaterial.Leather, 2.5f);
            }
        }
    }

    /// <summary>Stump and big toes in one piece, coming out from under the belly.</summary>
    private static void Leg(CanvasItem c, in SpineWarp spine, Vector2 hip, Vector2 foot, Color fill, float melt)
    {
        var h = spine.Map(new NVec(hip.X, hip.Y));
        var from = new Vector2(h.X, h.Y);
        var ankle = foot + new Vector2(-2f, -8f);
        Paint.Tube(c, [from, from.Lerp(ankle, 0.55f) + new Vector2(3f, 0f), ankle, foot + new Vector2(9f, -6f)], [11f, 8.6f, 7.4f, 6.6f], fill, CharacterMaterial.Leather, InkWidth, 0.3f, Grain, melt: melt);
        var toe = foot + new Vector2(10f, -4f);
        Paint.Hatch(c, [toe, toe + new Vector2(0.4f, 4f), toe + new Vector2(-4.4f, 0.6f), toe + new Vector2(-4.2f, 4.4f)], Paint.Seam(fill), 1.5f);
    }

    /// <summary>Rubbery arm swelling into a mitten. It stretches rather than leaving its shoulder.</summary>
    private static void Arm(CanvasItem c, in SpineWarp spine, Vector2 shoulder, Vector2 hand, Color fill, float bend, float melt)
    {
        var s = spine.Map(new NVec(shoulder.X, shoulder.Y));
        var from = new Vector2(s.X, s.Y);
        var elbow = Paint.Elbow(from, hand, 21f, -bend);
        var d = (hand - elbow).Normalized();
        Paint.Tube(c, [from, elbow, hand - d * 8f, hand, hand + d * 4f], [9.4f, 7f, 6.2f, 9.6f, 7.4f], fill, CharacterMaterial.Leather, InkWidth, 0.28f, Grain, melt: melt);
        var n = d.Orthogonal();
        Paint.Hatch(c, [hand + d * 10f + n * 2.6f, hand + d * 4f + n * 2.2f, hand + d * 10f - n * 2.6f, hand + d * 4f - n * 2.2f], Paint.Seam(fill), 1.5f);
    }

    /// <summary>Pineapple grenade centred on (0,0) in the current transform.</summary>
    public static void Grenade(CanvasItem c, Vector2 at, float scale, float blink)
    {
        var fill = new Color("6d7a35").Lerp(Palette.TntRed, blink);
        Toon.Rect(c, new Rect2(at + new Vector2(-5f, -21f) * scale, new Vector2(10f, 8f) * scale), Palette.Metal, 2f);
        c.DrawArc(at + new Vector2(10f, -17f) * scale, 5f * scale, 0f, Mathf.Tau, 12, Palette.Ink, 3f, true);
        Toon.Ellipse(c, at, new Vector2(13f, 15.5f) * scale, fill, 2.6f);
        for (int i = -1; i <= 1; i++)
        {
            c.DrawLine(at + new Vector2(i * 6f, -11f) * scale, at + new Vector2(i * 6f, 11f) * scale, Palette.Ink with { A = 0.55f }, 1.6f, true);
            c.DrawLine(at + new Vector2(-10f, i * 6.5f) * scale, at + new Vector2(10f, i * 6.5f) * scale, Palette.Ink with { A = 0.55f }, 1.6f, true);
        }

        Toon.Glint(c, at + new Vector2(-6f, -8f) * scale, at + new Vector2(-3f, -11f) * scale, 2.4f, 0.7f);
    }
}
