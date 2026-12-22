using EddyBoomOver.Core.Level;
using EddyBoomOver.Game.Render;
using Godot;
using Aabb = EddyBoomOver.Core.Geometry.Aabb;

namespace EddyBoomOver.Game.World;

/// <summary>Palms, parasol, bucket, sand castle, cacti… placed by the layout and baked (spec 014, PF-13).</summary>
public partial class BeachPropsNode : Node2D, IBakedArt
{
    private IReadOnlyList<DecorDef> _decor = [];

    public static BeachPropsNode Create(LevelLayout layout) => new() { _decor = layout.Decor, Name = "BeachProps", ZIndex = -3 };

    public void CollectArtRects(List<Aabb> into)
    {
        foreach (var d in _decor)
        {
            bool palm = d.Kind is DecorKind.Palm or DecorKind.ClimbPalm;
            float w = palm ? 640f : 340f, h = palm ? 760f : 300f;
            into.Add(new Aabb(d.Feet.X - w / 2f, d.Feet.Y - h, w, h + 40f));
        }
    }

    public override void _Draw()
    {
        foreach (var d in _decor)
        {
            int seed = (int)d.Feet.X;
            var at = d.Feet.ToGodot() + new Vector2(0f, -3f);
            switch (d.Kind)
            {
                case DecorKind.Palm:
                    PropArt.Palm(this, at, 330f + 110f * Toon.Hash(seed, 1), 140f * (Toon.Hash(seed, 2) - 0.5f), seed);
                    break;
                case DecorKind.ClimbPalm: PropArt.Palm(this, at, 500f, -28f, seed); break;
                case DecorKind.Parasol: PropArt.Parasol(this, at); break;
                case DecorKind.Bucket:
                    PropArt.Shovel(this, at + new Vector2(40f, 0f));
                    PropArt.Bucket(this, at);
                    break;
                case DecorKind.SandCastle: PropArt.SandCastle(this, at); break;
                case DecorKind.Cactus: PropArt.Cactus(this, at, seed); break;
                case DecorKind.Skull: PropArt.Skull(this, at); break;
            }
        }
    }
}
