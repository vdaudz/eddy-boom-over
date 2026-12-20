using EddyBoomOver.Core.Geometry;

namespace EddyBoomOver.Core.Tests.Geometry;

/// <summary>Spec 011 — PF-13 : décor fixe précuit dans les seules cases de grille qu'il touche.</summary>
public class BakeGridTests
{
    private const float Cell = 1024f;

    [Fact]
    public void PF13_Only_cells_touched_by_the_art_are_baked()
    {
        var cells = BakeGrid.Cells([new Aabb(10f, 10f, 100f, 100f), new Aabb(1500f, 1500f, 10f, 10f)], Cell);
        Assert.Equal([new BakeCell(0, 0), new BakeCell(1, 1)], cells);
    }

    [Fact]
    public void PF13_A_rect_straddling_a_cell_border_covers_every_cell_it_touches()
    {
        var cells = BakeGrid.Cells([new Aabb(1000f, 1000f, 50f, 50f)], Cell);
        Assert.Equal([new BakeCell(0, 0), new BakeCell(1, 0), new BakeCell(0, 1), new BakeCell(1, 1)], cells);
    }

    [Fact]
    public void PF13_Right_and_bottom_edges_are_exclusive()
    {
        var cells = BakeGrid.Cells([new Aabb(0f, 0f, 1024f, 1024f)], Cell);
        Assert.Equal([new BakeCell(0, 0)], cells);
    }

    [Fact]
    public void PF13_Negative_coordinates_and_overlaps_give_distinct_sorted_cells()
    {
        var cells = BakeGrid.Cells([new Aabb(-10f, -10f, 5f, 5f), new Aabb(-8f, -8f, 2f, 2f), new Aabb(5f, -20f, 5f, 5f)], Cell);
        Assert.Equal([new BakeCell(-1, -1), new BakeCell(0, -1)], cells);
    }

    [Fact]
    public void PF13_Empty_art_bakes_nothing()
    {
        Assert.Empty(BakeGrid.Cells([], Cell));
        Assert.Empty(BakeGrid.Cells([new Aabb(5f, 5f, 0f, 0f)], Cell));
    }

    [Fact]
    public void PF13_Cell_rect_and_texture_size_include_the_seam_padding()
    {
        Assert.Equal(new Aabb(-1024f, 2048f, 1024f, 1024f), BakeGrid.CellRect(new BakeCell(-1, 2), Cell));
        // 1024 x 0.8 = 819.2 → 820 px, plus 2 px of padding on each side.
        Assert.Equal(820 + 2 * BakeGrid.PaddingPx, BakeGrid.TexturePixels(Cell, 0.8f));
        Assert.Equal(1024 + 2 * BakeGrid.PaddingPx, BakeGrid.TexturePixels(Cell, 1f));
    }
}
