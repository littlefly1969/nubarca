using System.Numerics;
using System.Text.Json;
using NubArca.Api.Lithophanes;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace NubArca.Api.Tests.Lithophanes;

public sealed class LithophaneStudioTests
{
    private static LithophaneSettings Settings(double diameter = 80, double opening = 30) => new()
    {
        DiameterMm = diameter, OpeningMm = opening, ResolutionMm = 1, ExternalRelief = true,
        BackgroundThicknessMm = 0.8, Hanging = true, PrintAnchor = true, FrameAspect = 4d / 3, PictureScale = 0.8,
    };

    [Theory]
    [InlineData(80, 30, 0.4, 0.3, false, false, 1179360)]
    [InlineData(80, 30, 0.4, 0.3, true, true, 1221360)]
    [InlineData(80, 40, 0.8, 0.3, true, true, 1164240)]
    [InlineData(40, 16, 0.8, 1, true, true, 28928)]
    [InlineData(200, 130, 0.8, 0.6, true, false, 1693568)]
    public void Studio_Triangle_Budget_Matches_The_Browser(double diameter, double opening, double min, double step, bool hanging, bool anchor, int expected)
    {
        var s = Settings(diameter, opening) with { MinThicknessMm = min, ResolutionMm = step, Hanging = hanging, PrintAnchor = anchor, BaseCollar = true };
        Assert.Equal(expected, new LithophaneGrid(s).TriangleCount);
        Assert.True(s.IsValid());
    }

    [Theory]
    [InlineData(40, 16)]
    [InlineData(40, 26)]
    [InlineData(80, 30)]
    [InlineData(80, 40)]
    [InlineData(200, 130)]
    public void Body_And_Cap_Are_Independently_Closed_And_Oriented(double diameter, double opening)
    {
        foreach (var anchor in new[] { false, true })
        {
            var s = Settings(diameter, opening) with { PrintAnchor = anchor };
            Assert.True(s.IsValid());
            var grid = new LithophaneGrid(s);
            using var map = LithophaneImage.CreateMap(null, s);
            using var body = new MemoryStream();
            LithophaneMesh.WriteHeader(body, grid); LithophaneMesh.WriteStrip(body, s, map, 0, grid.Rows);
            Assert.Equal(grid.StlBytes, body.Length);
            var vertices = CheckMesh(body);
            var minZ = vertices.Min(v => v.Z);
            var joinZ = (float)Math.Cos(grid.BottomAngle) * (float)grid.Radius;
            Assert.Equal(joinZ - grid.BaseHeightMm, minZ, 4);
            // The extraction aperture remains unobstructed before capping.
            Assert.All(vertices.Where(v => v.Z < joinZ + 1e-4), v =>
                Assert.True(Math.Sqrt(v.X * v.X + v.Y * v.Y) >= opening / 2 - 1e-4));
            if (anchor) Assert.True(grid.PrintFootRadiusMm >= grid.BaseRadiusMm + 3);
        }
        using var cap = new MemoryStream();
        var settings = Settings(diameter, opening);
        LithophaneCap.Write(cap, settings);
        var points = CheckMesh(cap);
        var capJoin = -new LithophaneGrid(settings).Radius * Math.Cos(new LithophaneGrid(settings).BottomAngle);
        Assert.Equal(capJoin - LithophaneCap.SeatDepthMm, points.Min(v => v.Z), 4);
        var lip = points.Where(v => Math.Abs(v.Z - (capJoin - LithophaneCap.SeatDepthMm)) < 1e-4).ToList();
        Assert.Equal(opening / 2 - LithophaneCap.RadialClearanceMm, lip.Max(v => Math.Sqrt(v.X * v.X + v.Y * v.Y)), 4);
        // No triangle seals the axial cable bore, including the crown roof.
        Assert.All(points, v => Assert.True(Math.Sqrt(v.X * v.X + v.Y * v.Y) >= LithophaneCap.CableRadiusMm - 1e-5));
    }

    [Fact]
    public void External_Relief_Moves_The_Outer_Wall_And_Keeps_The_Inner_Sphere()
    {
        var s = Settings() with { Hanging = false, BaseCollar = true };
        using var white = new Image<Rgba32>(10, 10, new Rgba32(255, 255, 255));
        using var black = new Image<Rgba32>(10, 10, new Rgba32(0, 0, 0));
        var a = Equator(s, white); var b = Equator(s, black);
        Assert.Equal(s.InnerRadiusMm, a.Inner, 4);
        Assert.Equal(a.Inner, b.Inner, 4);
        Assert.Equal(s.MinThicknessMm, a.Outer - a.Inner, 4);
        Assert.Equal(s.MaxThicknessMm, b.Outer - b.Inner, 4);
        Assert.True(b.Outer > a.Outer);

        static (double Outer, double Inner) Equator(LithophaneSettings settings, Image<Rgba32> photo)
        {
            var grid = new LithophaneGrid(settings);
            using var map = LithophaneImage.CreateMap(photo, settings);
            using var output = new MemoryStream();
            LithophaneMesh.WriteHeader(output, grid);
            LithophaneMesh.WriteStrip(output, settings, map, grid.TopRows, grid.TopRows + 1);
            var points = Read(output).SelectMany(t => new[] { t.A, t.B, t.C }).Where(v => Math.Abs(v.X) < 1e-5 && v.Y < 0 && Math.Abs(v.Z) < 1e-5).Select(v => (double)v.Length()).ToList();
            return (points.Max(), points.Min());
        }
    }

    [Fact]
    public void Crop_Zoom_And_Sphere_Size_Are_Independent_And_Keep_The_Aspect()
    {
        var s = Settings() with { FrameAspect = 1, CenterX = 0.25, CenterY = 0.5, Zoom = 2 };
        using var photo = new Image<Rgba32>(120, 60, new Rgba32(255, 255, 255));
        for (var y = 0; y < photo.Height; y++) for (var x = 0; x < 60; x++) photo[x, y] = new Rgba32(0, 0, 0);
        var g = new LithophaneGrid(s);
        using var large = LithophaneImage.CreateMap(photo, s);
        using var small = LithophaneImage.CreateMap(photo, s with { PictureScale = 0.4 });
        Assert.Equal(0, large[g.Columns / 2, g.TopRows].L);
        Assert.Equal(large[g.Columns / 2, g.TopRows], small[g.Columns / 2, g.TopRows]);
        Assert.True(Covered(large) > Covered(small));
        static int Covered(Image<La16> image)
        {
            var count = 0;
            for (var y = 0; y < image.Height; y++) for (var x = 0; x < image.Width; x++) if (image[x, y].A > 0) count++;
            return count;
        }
        Assert.Equal(s.FrameAspect!.Value, s.PhotoWidthDegrees / s.PhotoHeightDegrees, 8);
        Assert.Equal(s.PhotoWidthDegrees / 2, (s with { PictureScale = 0.4 }).PhotoWidthDegrees, 8);
    }

    [Fact]
    public void Hanging_Photo_And_Words_Are_Rotated_Together_Without_Mirroring()
    {
        var standing = Settings() with { Hanging = false, BaseCollar = false, FrameAspect = null, PictureScale = null,
            PictureWidthDegrees = 100, PictureHeightDegrees = 70, Text = "R", TextPosition = "above", TextHeightMm = 6 };
        var hanging = standing with { Hanging = true };
        var grid = new LithophaneGrid(standing);
        using var photo = new Image<Rgba32>(100, 70);
        for (var y = 0; y < photo.Height; y++) for (var x = 0; x < photo.Width; x++)
            photo[x, y] = new Rgba32((byte)(x * 2), (byte)(y * 3), 0);
        using var a = LithophaneImage.CreateMap(photo, standing);
        using var b = LithophaneImage.CreateMap(photo, hanging);
        double error = 0; var count = 0;
        for (var row = 1; row < grid.Rows; row++)
        {
            var target = Math.PI - grid.Theta(row);
            if (target > grid.BottomAngle) continue;
            var otherRow = Enumerable.Range(1, grid.Rows - 1).MinBy(r => Math.Abs(grid.Theta(r) - target));
            for (var col = 0; col < grid.Columns; col++)
            {
                error += Math.Abs(standing.Thickness(a[col, row]) - hanging.Thickness(b[(grid.Columns - col) % grid.Columns, otherRow])); count++;
            }
        }
        Assert.True(error / count < 0.025, $"Mean wall error: {error / count}");
    }

    [Fact]
    public void Soft_Relief_And_Transparent_Photo_Keep_The_Background_And_Joint()
    {
        var s = Settings(40, 16) with { ResolutionMm = 0.5, PrintAnchor = false, InternalFit = true,
            BackgroundThicknessMm = 0.4, MinThicknessMm = 0.4, UseSourceAlpha = true,
            BackgroundTextureHeightMm = 0.15, BackgroundTextureGrainMm = 1.5 };
        Assert.True(s.IsValid());
        using var photo = new Image<Rgba32>(12, 12, new Rgba32(255, 0, 0, 0));
        using var map = LithophaneImage.CreateMap(photo, s);
        var g = new LithophaneGrid(s);
        Assert.Equal(0, map[g.Columns / 2, g.TopRows].A);
        var pixel = new La16(255, 0);
        var wall = LithophaneSurface.Wall(s, g, pixel, g.TopRows, 0);
        Assert.InRange(wall, 0.4, 0.55);
        Assert.Equal(wall, LithophaneSurface.Wall(s, g, pixel, g.TopRows, g.Columns));
        Assert.Equal(0.4, LithophaneSurface.Wall(s, g, pixel, g.Rows, 0));
        Assert.Equal(s.MinThicknessMm, LithophaneSurface.Wall(s, g, new La16(255, 255), g.TopRows, 0));
        using var full = new MemoryStream(); using var split = new MemoryStream();
        LithophaneMesh.WriteStrip(full, s, map, 0, g.Rows);
        LithophaneMesh.WriteStrip(split, s, map, 0, g.TopRows);
        LithophaneMesh.WriteStrip(split, s, map, g.TopRows, g.Rows);
        Assert.Equal(full.ToArray(), split.ToArray());
    }

    [Fact]
    public void Soft_Relief_Wraps_A_Cut_Out_Subject_Inside_The_Photo_Rectangle()
    {
        var s = new LithophaneSettings
        {
            DiameterMm = 80, OpeningMm = 20, ResolutionMm = 0.5, BaseCollar = true, ExternalRelief = true,
            BackgroundThicknessMm = 0.8, FrameAspect = 4d / 3, PictureScale = 0.8, UseSourceAlpha = true,
            BackgroundTextureHeightMm = 0.2, BackgroundTextureGrainMm = 1.5,
        };
        // A cut-out: an opaque disc on fully transparent pixels filling the rest of the photo.
        using var photo = new Image<Rgba32>(400, 300, new Rgba32(0, 0, 0, 0));
        for (var y = 0; y < 300; y++)
            for (var x = 0; x < 400; x++)
                if ((x - 200) * (x - 200) + (y - 150) * (y - 150) < 100 * 100) photo[x, y] = new Rgba32(60, 60, 60, 255);
        var g = new LithophaneGrid(s);
        using var map = LithophaneImage.CreateMap(photo, s);
        var row = g.TopRows;
        var centre = g.Columns / 2;
        // Subject: full coverage, no texture.
        Assert.Equal(255, map[centre, row].A);
        // Transparent part of the photo, between the subject and the photo's edge:
        // plain background wall plus texture, exactly like outside the photo.
        var photoHalfWidth = (int)(s.PhotoWidthDegrees / 360 * g.Columns / 2);
        var beside = centre - (int)(photoHalfWidth * 0.8);
        var outside = centre - photoHalfWidth - 20;
        var walls = new List<double>();
        foreach (var col in new[] { beside, outside })
        {
            Assert.Equal(0, map[col, row].A);
            for (var c = col - 6; c <= col + 6; c++) walls.Add(LithophaneSurface.Wall(s, g, map[c, row], row, c));
        }
        Assert.All(walls, w => Assert.InRange(w, 0.8, 1.0 + 1e-9));
        Assert.True(walls.Max() - walls.Min() > 0.03, "the soft texture is present");
    }

    [Fact]
    public void Soft_Relief_Is_Irregular_Not_A_Repeating_Lattice()
    {
        var s = new LithophaneSettings
        {
            DiameterMm = 80, OpeningMm = 20, ResolutionMm = 0.3, ExternalRelief = true, BackgroundThicknessMm = 0.8,
            BackgroundTextureHeightMm = 0.3, BackgroundTextureGrainMm = 1.5,
        };
        var g = new LithophaneGrid(s);
        var background = new La16(255, 0);
        var row = g.TopRows;
        var heights = Enumerable.Range(0, g.Columns)
            .Select(col => (LithophaneSurface.Wall(s, g, background, row, col) - 0.8) / 0.3).ToArray();
        Assert.All(heights, h => Assert.InRange(h, 0, 1 + 1e-9));
        // Uses its full height, with both hollows and tufts.
        Assert.True(heights.Min() < 0.1 && heights.Max() > 0.9, $"{heights.Min()}..{heights.Max()}");
        // No period: the profile never matches itself one, two or three lattice cells along.
        var cell = (int)Math.Round(s.TextureGrain / (2 * Math.PI * g.Radius / g.Columns));
        foreach (var lag in new[] { cell, 2 * cell, 3 * cell, 4 * cell })
            Assert.True(Correlation(heights, lag) < 0.6, $"lag {lag}: {Correlation(heights, lag)}");
        // Tufts of varied size: the distance between successive peaks varies.
        var peaks = Enumerable.Range(1, heights.Length - 2)
            .Where(i => heights[i] > heights[i - 1] && heights[i] >= heights[i + 1] && heights[i] > 0.5).ToArray();
        var gaps = peaks.Zip(peaks.Skip(1), (a, b) => (double)(b - a)).ToArray();
        var mean = gaps.Average();
        Assert.True(Math.Sqrt(gaps.Average(x => (x - mean) * (x - mean))) / mean > 0.3);

        static double Correlation(double[] v, int lag)
        {
            var a = v.Take(v.Length - lag).ToArray(); var b = v.Skip(lag).ToArray();
            var ma = a.Average(); var mb = b.Average();
            var cov = a.Zip(b, (x, y) => (x - ma) * (y - mb)).Sum();
            return cov / Math.Sqrt(a.Sum(x => (x - ma) * (x - ma)) * b.Sum(y => (y - mb) * (y - mb)));
        }
    }

    [Fact]
    public void Legacy_Settings_Omit_New_Fields_And_Invalid_Studio_Settings_Are_Rejected()
    {
        var old = new LithophaneSettings();
        var json = JsonSerializer.Serialize(old);
        foreach (var name in new[] { "ExternalRelief", "Hanging", "PrintAnchor", "InternalFit", "PrintBrim", "FrameAspect", "PictureScale", "PhotoWidthDegrees", "InnerRadiusMm" }) Assert.DoesNotContain(name, json);
        foreach (var s in new[] { Settings() with { FrameAspect = double.NaN }, Settings() with { PictureScale = 0 },
            Settings() with { FrameAspect = null }, Settings() with { OpeningMm = 10 },
            Settings() with { BackgroundThicknessMm = 0.4 }, Settings() with { ExternalRelief = false } }) Assert.False(s.IsValid());
    }

    [Theory]
    [InlineData(40, 16)]
    [InlineData(40, 26)]
    [InlineData(80, 30)]
    [InlineData(80, 40)]
    [InlineData(200, 130)]
    public void Short_Internal_Joint_And_Inward_Brims_Are_Closed_And_Leave_The_Exterior_Unchanged(double diameter, double opening)
    {
        foreach (var brim in new[] { false, true })
        {
            var s = Settings(diameter, opening) with { InternalFit = true, PrintAnchor = false, PrintBrim = brim };
            Assert.True(s.IsValid());
            var grid = new LithophaneGrid(s);
            Assert.Equal(0, grid.BaseHeightMm);
            Assert.Equal(brim ? 6 : 4, grid.RimSegments);
            using var map = LithophaneImage.CreateMap(null, s);
            using var body = new MemoryStream();
            LithophaneMesh.WriteHeader(body, grid);
            LithophaneMesh.WriteStrip(body, s, map, 0, grid.Rows);
            Assert.Equal(grid.StlBytes, body.Length);
            var vertices = CheckMesh(body);
            var z = vertices.Min(v => v.Z);
            Assert.Equal(grid.Radius * Math.Cos(grid.BottomAngle), z, 4);
            var rim = vertices.Where(v => Math.Abs(v.Z - z) < 1e-4).ToList();
            Assert.Equal(opening / 2 - (brim ? LithophaneSettings.BodyBrimWidthMm : 0), rim.Min(Radial), 4);
            Assert.Equal(grid.BaseRadiusMm, rim.Max(Radial), 4);
            var tip = vertices.Where(v => Math.Abs(v.Z - z - 2) < 1e-4 && Radial(v) <= opening / 2 + 1.001).ToList();
            Assert.NotEmpty(tip);
            Assert.Equal(opening / 2, tip.Min(Radial), 4);
            Assert.Equal(opening / 2 + 1, tip.Max(Radial), 4);
            Assert.All(vertices.Where(v => v.Z > z + LithophaneSettings.BrimThicknessMm + 1e-4 && v.Z < z + 2.001),
                v => Assert.True(Radial(v) >= opening / 2 - 1e-4));
            // Every exterior ring is byte-for-byte the ordinary spherical wall.
            var plain = s with { InternalFit = false, PrintBrim = false };
            using var plainBody = new MemoryStream();
            LithophaneMesh.WriteHeader(plainBody, new LithophaneGrid(plain));
            LithophaneMesh.WriteStrip(plainBody, plain, map, 0, grid.Rows);
            var expectedOuter = Read(plainBody).SelectMany(t => new[] { t.A, t.B, t.C })
                .Where(v => Math.Abs(v.Length() - grid.Radius) < 1e-4).ToHashSet();
            var actualOuter = vertices.Where(v => Math.Abs(v.Length() - grid.Radius) < 1e-4).ToHashSet();
            Assert.True(expectedOuter.SetEquals(actualOuter));

            using var cap = new MemoryStream();
            LithophaneCap.Write(cap, s);
            var capVertices = CheckMesh(cap);
            var seatZ = -grid.Radius * Math.Cos(grid.BottomAngle) - 2;
            Assert.Equal(seatZ, capVertices.Min(v => v.Z), 4);
            var seat = capVertices.Where(v => Math.Abs(v.Z - seatZ) < 1e-4).ToList();
            var plugOuter = opening / 2 - LithophaneCap.FitRadialClearanceMm;
            Assert.Equal(plugOuter, seat.Max(Radial), 4);
            Assert.Equal(plugOuter - 1 - (brim ? LithophaneSettings.CapBrimWidthMm : 0), seat.Min(Radial), 4);
            Assert.All(capVertices, v => Assert.True(Radial(v) >= LithophaneCap.CableRadiusMm - 1e-4));
            // Brim never extends outside the fitting cylinder or into its mating surface.
            Assert.All(capVertices.Where(v => v.Z < seatZ + LithophaneSettings.BrimThicknessMm + 1e-4),
                v => Assert.True(Radial(v) <= plugOuter + 1e-4));
            if (brim)
            {
                Assert.Contains(vertices, v => Math.Abs(v.Z - z - 0.16) < 1e-4 && Math.Abs(Radial(v) - opening / 2 + 5) < 1e-4);
                Assert.Contains(capVertices, v => Math.Abs(v.Z - seatZ - 0.16) < 1e-4 && Math.Abs(Radial(v) - plugOuter + 4) < 1e-4);
            }
        }

        static double Radial(Vector3 v) => Math.Sqrt(v.X * v.X + v.Y * v.Y);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void New_Joint_Is_Identical_When_Resuming_At_Every_Latitude(bool brim)
    {
        var s = Settings() with { PrintAnchor = false, InternalFit = true, PrintBrim = brim };
        var grid = new LithophaneGrid(s);
        using var map = LithophaneImage.CreateMap(null, s);
        using var whole = new MemoryStream();
        using var slices = new MemoryStream();
        LithophaneMesh.WriteHeader(whole, grid); LithophaneMesh.WriteHeader(slices, grid);
        LithophaneMesh.WriteStrip(whole, s, map, 0, grid.Rows);
        for (var row = 0; row < grid.Rows; row++) LithophaneMesh.WriteStrip(slices, s, map, row, row + 1);
        Assert.Equal(whole.ToArray(), slices.ToArray());
    }

    [Fact]
    public void Internal_Joint_Refuses_Legacy_Anchor_And_Orphan_Brims()
    {
        var s = Settings() with { PrintAnchor = false, InternalFit = true };
        Assert.True(s.IsValid());
        Assert.False((s with { Hanging = false }).IsValid());
        Assert.False((s with { PrintAnchor = true }).IsValid());
        Assert.False((s with { InternalFit = false, PrintBrim = true }).IsValid());
    }

    [Theory]
    [InlineData(80, 30, 0.3, false, 1218000)]
    [InlineData(80, 30, 0.3, true, 1221360)]
    [InlineData(40, 16, 1, false, 28416)]
    [InlineData(40, 16, 1, true, 28928)]
    [InlineData(200, 130, 0.6, false, 1699856)]
    [InlineData(200, 130, 0.6, true, 1704048)]
    public void Internal_Joint_Triangle_Budget_Matches_The_Browser(double diameter, double opening, double step, bool brim, int expected)
    {
        var s = Settings(diameter, opening) with { ResolutionMm = step, InternalFit = true, PrintBrim = brim, PrintAnchor = false };
        Assert.Equal(expected, new LithophaneGrid(s).TriangleCount);
        Assert.True(s.IsValid());
    }

    [Theory]
    [InlineData(40, 10, 1, 0.8, false, true, false)]
    [InlineData(80, 20, 10, 1.6, false, true, false)]
    [InlineData(80, 20, 10, 1.6, true, true, false)]
    [InlineData(80, 30, 25, 3, true, true, false)]
    [InlineData(200, 130, 50, 5, false, true, false)]
    [InlineData(80, 20.5, 10, 1.6, true, false, false)]
    [InlineData(80, 20.5, 10, 1.6, true, false, true)]
    [InlineData(80, 20, 10, 1.6, true, true, true)]
    [InlineData(40, 10, 1, 0.8, false, false, true)]
    [InlineData(200, 130, 50, 5, true, false, false)]
    public void Standing_Base_Fit_Tube_Is_One_Closed_Solid_With_The_Opening_As_Its_Outside(
        double diameter, double opening, double length, double wall, bool relief, bool collar, bool brim)
    {
        var s = new LithophaneSettings
        {
            DiameterMm = diameter, OpeningMm = opening, ResolutionMm = 1, BaseCollar = collar, PrintBrim = brim,
            ExternalRelief = relief, BackgroundThicknessMm = 0.8, BaseFitLengthMm = length, BaseFitWallMm = wall,
        };
        Assert.True(s.IsValid());
        var grid = new LithophaneGrid(s);
        using var map = LithophaneImage.CreateMap(null, s);
        using var body = new MemoryStream();
        LithophaneMesh.WriteHeader(body, grid); LithophaneMesh.WriteStrip(body, s, map, 0, grid.Rows);
        Assert.Equal(grid.StlBytes, body.Length);
        // Same sphere rows as the plain shell (a collar-free tube cuts the sphere a little lower,
        // so compare per row) plus the tube's own bands.
        Assert.Equal(4 * grid.Columns * grid.Rows + 2 * grid.Columns * (collar ? 2 : 0)
            + ((collar ? 6 : 8) + (brim ? 4 : 0)) * grid.Columns, grid.TriangleCount);
        if (collar)
            Assert.Equal(new LithophaneGrid(s with { BaseFitLengthMm = null, BaseFitWallMm = null, PrintBrim = false }).Rows, grid.Rows);
        var vertices = CheckMesh(body);
        var joinZ = (float)Math.Cos(grid.BottomAngle) * (float)grid.Radius;
        var foot = joinZ - grid.BaseHeightMm;
        Assert.Equal(foot - length, vertices.Min(v => v.Z), 3);
        var tube = vertices.Where(v => v.Z < foot - 1e-3).ToList();
        Assert.NotEmpty(tube);
        // Outside of the plug is exactly the opening; inside is opening minus the wall, per side;
        // only the 0.16 mm first-layer brim reaches further out.
        Assert.All(tube, v =>
        {
            var r = Math.Sqrt(v.X * v.X + v.Y * v.Y);
            var onBrim = brim && v.Z < foot - length + LithophaneSettings.BrimThicknessMm + 1e-3
                && Math.Abs(r - (opening / 2 + LithophaneSettings.BodyBrimWidthMm)) < 1e-3;
            Assert.True(onBrim || Math.Abs(r - opening / 2) < 1e-3 || Math.Abs(r - (opening / 2 - wall)) < 1e-3);
        });
        if (!collar) Assert.Equal(0, grid.BaseHeightMm);
        // The bore stays clear down the whole tube.
        Assert.All(vertices.Where(v => v.Z < joinZ - 1e-3), v =>
            Assert.True(Math.Sqrt(v.X * v.X + v.Y * v.Y) >= opening / 2 - wall - 1e-3));
        // Fused, not touching: just above the tube's top, across its wall up
        // to its outside, every point is inside the solid (the shell's cut
        // face, not a sliver meeting the tube on one circle).
        var triangles = Read(body);
        foreach (var r in new[] { opening / 2 - wall * 0.75, opening / 2 - wall / 2, opening / 2 - 0.05 })
            foreach (var angle in new[] { 0.3, 1.9, 4.4 })
            {
                var x = (float)(r * Math.Cos(angle)); var y = (float)(r * Math.Sin(angle));
                var z = (float)foot + 0.01f;
                var crossings = triangles.Count(t => RayUpHits(t.A, t.B, t.C, x, y, z));
                Assert.True(crossings % 2 == 1, $"Gap above the tube at r={r:0.00}");
            }
        if (!collar)
        {
            // The ring inside the sphere: solid right above the bore, well
            // above the two layers the shell alone shares with the tube, and
            // the bore itself stays clear up to the ring's top.
            var ringTop = (float)foot + (float)LithophaneSettings.BaseRingMm;
            foreach (var angle in new[] { 0.3, 1.9, 4.4 })
            {
                bool Inside(double r, float height) => triangles.Count(t => RayUpHits(t.A, t.B, t.C,
                    (float)(r * Math.Cos(angle)), (float)(r * Math.Sin(angle)), height)) % 2 == 1;
                Assert.True(Inside(opening / 2 - wall + 0.1, ringTop - 0.3f), "No ring above the bore");
                Assert.True(Inside(opening / 2 - wall + Math.Min(wall / 2, 0.5), (float)foot + 0.6f), "No ring over the tube wall");
                Assert.False(Inside(opening / 2 - wall - 0.1, ringTop - 0.3f), "Ring narrows the bore");
            }
            Assert.True(vertices.Max(v => v.Z < joinZ + 2 && Math.Sqrt(v.X * v.X + v.Y * v.Y) < opening / 2 - wall + 1e-3 ? v.Z : float.MinValue)
                >= ringTop - 1e-3);
        }

        static bool RayUpHits(Vector3 a, Vector3 b, Vector3 c, float x, float y, float z)
        {
            var d = (b.X - a.X) * (c.Y - a.Y) - (c.X - a.X) * (b.Y - a.Y);
            if (Math.Abs(d) < 1e-12) return false;
            var u = ((x - a.X) * (c.Y - a.Y) - (c.X - a.X) * (y - a.Y)) / d;
            var v = ((b.X - a.X) * (y - a.Y) - (x - a.X) * (b.Y - a.Y)) / d;
            if (u < 0 || v < 0 || u + v > 1) return false;
            return a.Z + u * (b.Z - a.Z) + v * (c.Z - a.Z) > z;
        }
    }

    [Fact]
    public void Collar_Free_Base_Fit_Cuts_The_Sphere_At_The_Bore_With_The_Frontend_Triangle_Count()
    {
        var bare = new LithophaneSettings
        {
            DiameterMm = 80, OpeningMm = 20, MinThicknessMm = 0.8, MaxThicknessMm = 2.8, ResolutionMm = 0.3,
            BaseFitLengthMm = 10, BaseFitWallMm = 1.6,
        };
        var grid = new LithophaneGrid(bare);
        // Pinned in lithophaneModel.test.ts too.
        Assert.Equal(1286880, grid.TriangleCount);
        Assert.Equal(1266720, new LithophaneGrid(bare with { BaseFitLengthMm = null, BaseFitWallMm = null }).TriangleCount);
        // The inner surface meets the bore exactly on the cut plane.
        var z = grid.Radius * Math.Cos(grid.BottomAngle);
        Assert.Equal(10 - 1.6, Math.Sqrt(bare.InnerRadiusMm * bare.InnerRadiusMm - z * z), 6);
    }

    [Fact]
    public void Base_Fit_Tube_Is_Optional_And_Bounded()
    {
        var standing = new LithophaneSettings { DiameterMm = 80, OpeningMm = 20, ResolutionMm = 1, BaseCollar = true };
        var json = JsonSerializer.Serialize(standing);
        Assert.DoesNotContain("BaseFit", json);
        Assert.True((standing with { BaseFitLengthMm = 10, BaseFitWallMm = 1.6 }).IsValid());
        Assert.True((standing with { BaseFitLengthMm = 10, BaseFitWallMm = 1.6, BaseCollar = false, PrintBrim = true }).IsValid());
        foreach (var s in new[]
        {
            standing with { BaseFitLengthMm = 10 },
            standing with { BaseFitWallMm = 1.6 },
            standing with { PrintBrim = true },
            standing with { BaseFitLengthMm = 0.5, BaseFitWallMm = 1.6 },
            standing with { BaseFitLengthMm = 51, BaseFitWallMm = 1.6 },
            standing with { BaseFitLengthMm = 10, BaseFitWallMm = 0.6 },
            standing with { BaseFitLengthMm = 10, BaseFitWallMm = 9.5 },
            standing with { BaseFitLengthMm = double.NaN, BaseFitWallMm = 1.6 },
            Settings() with { BaseCollar = true, BaseFitLengthMm = 10, BaseFitWallMm = 1.6 },
        }) Assert.False(s.IsValid());
    }

    private static List<Vector3> CheckMesh(MemoryStream stream)
    {
        stream.Position = 80;
        using (var header = new BinaryReader(stream, System.Text.Encoding.UTF8, leaveOpen: true))
            Assert.Equal(84L + 50L * header.ReadUInt32(), stream.Length);
        var edges = new Dictionary<(Vector3, Vector3), (int Count, int Balance)>();
        var vertices = new List<Vector3>();
        double volume = 0;
        foreach (var (a, b, c, normal) in Read(stream))
        {
            Assert.True(float.IsFinite(normal.X) && float.IsFinite(normal.Y) && float.IsFinite(normal.Z));
            Assert.True(Vector3.Cross(b - a, c - a).LengthSquared() > 1e-12);
            volume += Vector3.Dot(a, Vector3.Cross(b, c)) / 6d;
            vertices.AddRange([a, b, c]);
            Edge(a, b); Edge(b, c); Edge(c, a);
        }
        Assert.All(edges.Values, e => { Assert.Equal(2, e.Count); Assert.Equal(0, e.Balance); });
        Assert.True(volume > 0);
        return vertices;
        void Edge(Vector3 a, Vector3 b)
        {
            var cmp = a.X != b.X ? a.X.CompareTo(b.X) : a.Y != b.Y ? a.Y.CompareTo(b.Y) : a.Z.CompareTo(b.Z);
            var key = cmp < 0 ? (a, b) : (b, a);
            edges.TryGetValue(key, out var e); edges[key] = (e.Count + 1, e.Balance + (cmp < 0 ? 1 : -1));
        }
    }

    private static List<(Vector3 A, Vector3 B, Vector3 C, Vector3 Normal)> Read(MemoryStream stream)
    {
        stream.Position = 80;
        using var reader = new BinaryReader(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        var count = reader.ReadUInt32();
        // Equator tests intentionally contain one strip after a whole-file header.
        count = (uint)((stream.Length - 84) / 50);
        var result = new List<(Vector3, Vector3, Vector3, Vector3)>();
        for (var i = 0; i < count; i++)
        {
            var n = Vertex(); var a = Vertex(); var b = Vertex(); var c = Vertex(); reader.ReadUInt16(); result.Add((a, b, c, n));
        }
        return result;
        Vector3 Vertex() => new(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
    }
}
