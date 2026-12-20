namespace EddyBoomOver.Core.Geometry;

/// <summary>One square cell of the bake grid (column, row), in units of the cell size.</summary>
public readonly record struct BakeCell(int Col, int Row);

/// <summary>
/// Grid used to bake static level art into texture tiles (spec 011, PF-13): only the cells touched by
/// the art are rendered. Each tile carries <see cref="PaddingPx"/> extra pixels on every side so that
/// bilinear filtering samples real neighbouring art at tile joins (no seams).
/// </summary>
public static class BakeGrid
{
    public const int PaddingPx = 2;

    /// <summary>Distinct cells overlapped by <paramref name="rects"/> (right/bottom edges exclusive), sorted by row then column.</summary>
    public static IReadOnlyList<BakeCell> Cells(IEnumerable<Aabb> rects, float cellSize)
    {
        var set = new HashSet<BakeCell>();
        foreach (var r in rects)
        {
            if (r.Width <= 0f || r.Height <= 0f) continue;
            int c0 = (int)MathF.Floor(r.Left / cellSize), c1 = (int)MathF.Ceiling(r.Right / cellSize) - 1;
            int r0 = (int)MathF.Floor(r.Top / cellSize), r1 = (int)MathF.Ceiling(r.Bottom / cellSize) - 1;
            for (int row = r0; row <= r1; row++)
                for (int col = c0; col <= c1; col++)
                    set.Add(new BakeCell(col, row));
        }

        return set.OrderBy(c => c.Row).ThenBy(c => c.Col).ToArray();
    }

    /// <summary>World rectangle covered by a cell.</summary>
    public static Aabb CellRect(BakeCell cell, float cellSize) => new(cell.Col * cellSize, cell.Row * cellSize, cellSize, cellSize);

    /// <summary>Side of a tile's texture: the cell at <paramref name="scale"/>, rounded up, plus padding on both sides.</summary>
    public static int TexturePixels(float cellSize, float scale) => (int)MathF.Ceiling(cellSize * scale - 1e-3f) + 2 * PaddingPx;
}
