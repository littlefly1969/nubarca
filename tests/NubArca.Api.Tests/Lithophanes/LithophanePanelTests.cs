using System.Numerics;
using NubArca.Api.Lithophanes;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace NubArca.Api.Tests.Lithophanes;

public sealed class LithophanePanelTests
{
    private static readonly LithophaneSettings Panel = new()
    {
        Panel = new LithophanePanelSettings(150, 100, 0, 0),
        MinThicknessMm = 0.4, MaxThicknessMm = 3.2, ResolutionMm = 0.2
    };

    [Fact]
    public void Panel_limits_and_triangle_budget_match_the_browser()
    {
        Assert.True(Panel.IsValid());
        Assert.Equal(1_505_000, new LithophaneGrid(Panel).TriangleCount);
        Assert.False((Panel with { ResolutionMm = 0.15 }).IsValid());
        Assert.False((Panel with { Hanging = true }).IsValid());
        Assert.False((Panel with { Text = "Sphere only" }).IsValid());
        foreach (var invalid in new[]
        {
            new LithophanePanelSettings(9, 100, 0, 0),
            new LithophanePanelSettings(100, 301, 0, 0),
            new LithophanePanelSettings(double.NaN, 100, 0, 0),
            new LithophanePanelSettings(100, 100, -1, 0),
            new LithophanePanelSettings(100, 20, 8, 0),
            new LithophanePanelSettings(100, 100, 0, 45)
        })
            Assert.False((Panel with { Panel = invalid }).IsValid());
    }

    [Theory]
    [InlineData(0, 5, 10, 15, 10)]
    [InlineData(90, 10, 5, 10, 15)]
    [InlineData(180, 15, 10, 5, 10)]
    [InlineData(270, 10, 15, 10, 5)]
    public void Clockwise_rotation_and_inversion_preserve_the_dark_border(int degrees, int darkX, int darkY, int lightX, int lightY)
    {
        using var photo = new Image<Rgba32>(20, 20, new Rgba32(255, 255, 255));
        for (var y = 0; y < 20; y++)
            for (var x = 0; x < 10; x++)
                photo[x, y] = new Rgba32(0, 0, 0);

        foreach (var invert in new[] { false, true })
        {
            var s = Panel with { Panel = new LithophanePanelSettings(20, 20, 2, degrees, invert), ResolutionMm = 1 };
            using var map = LithophaneImage.CreateMap(photo, s);
            using var light = LithophaneImage.Transmission(map, s);
            Assert.Equal(invert ? 255 : 0, (int)light[darkX, darkY].PackedValue);
            Assert.Equal(invert ? 0 : 255, (int)light[lightX, lightY].PackedValue);
            Assert.Equal(0, (int)light[0, 10].PackedValue);
            Assert.Equal(0, (int)light[10, 20].PackedValue);
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1.5)]
    public void Strips_close_exactly_once_with_flat_back_and_unmirrored_relief(double border)
    {
        var s = Panel with { Panel = new LithophanePanelSettings(25.3, 17.7, border, 0), ResolutionMm = 0.6 };
        var grid = new LithophaneGrid(s);
        using var photo = new Image<Rgba32>(32, 32, new Rgba32(255, 255, 255));
        for (var y = 0; y < 16; y++)
            for (var x = 0; x < 16; x++)
                photo[x, y] = new Rgba32(0, 0, 0);
        using var map = LithophaneImage.CreateMap(photo, s);
        using var full = new MemoryStream();
        LithophaneMesh.WriteHeader(full, grid);
        LithophaneMesh.WriteStrip(full, s, map, 0, grid.Rows);
        using var sliced = new MemoryStream();
        LithophaneMesh.WriteHeader(sliced, grid);
        for (var row = 0; row < grid.Rows; row += 7)
            LithophaneMesh.WriteStrip(sliced, s, map, row, Math.Min(grid.Rows, row + 7));
        Assert.Equal(full.ToArray(), sliced.ToArray());
        Assert.Equal(grid.StlBytes, full.Length);

        full.Position = 80;
        using var reader = new BinaryReader(full);
        Assert.Equal(grid.TriangleCount, reader.ReadInt32());
        var edges = new HashSet<(Vector3 A, Vector3 B)>();
        var vertices = new HashSet<Vector3>();
        double backArea = 0;
        for (var i = 0; i < grid.TriangleCount; i++)
        {
            var normal = Read(); var a = Read(); var b = Read(); var c = Read();
            reader.ReadUInt16();
            var cross = Vector3.Cross(b - a, c - a);
            Assert.True(cross.LengthSquared() > 0);
            Assert.True(Vector3.Dot(Vector3.Normalize(cross), normal) > 0.999f);
            if (a.Z == 0 && b.Z == 0 && c.Z == 0)
                backArea -= cross.Z / 2;
            vertices.Add(a); vertices.Add(b); vertices.Add(c);
            Assert.True(edges.Add((a, b)));
            Assert.True(edges.Add((b, c)));
            Assert.True(edges.Add((c, a)));
        }
        foreach (var (a, b) in edges)
            Assert.True(edges.Contains((b, a)), "Open edge or inconsistent winding");
        Assert.Equal(2, vertices.Count - edges.Count / 2 + grid.TriangleCount);
        Assert.Equal(25.3 * 17.7, backArea, 3);
        Assert.Equal(0f, vertices.Min(v => v.X));
        Assert.Equal(0f, vertices.Min(v => v.Y));
        Assert.Equal(25.3f, vertices.Max(v => v.X));
        Assert.Equal(17.7f, vertices.Max(v => v.Y));
        Assert.All(vertices, v =>
        {
            if (v.Z == 0) return;
            Assert.InRange(v.Z, 0.4f, 3.2f);
            if (v.X is > 5 and < 8 && v.Y is > 11 and < 14) Assert.Equal(3.2f, v.Z, 4);
            if (v.X is > 16 and < 19 && v.Y is > 4 and < 7) Assert.Equal(0.4f, v.Z, 4);
        });

        Vector3 Read() => new(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
    }
}
