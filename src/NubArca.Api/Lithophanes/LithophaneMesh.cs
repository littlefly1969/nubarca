using System.Numerics;
using System.Buffers.Binary;
using System.Text;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace NubArca.Api.Lithophanes;

// Pure geometry, no persistence or dependency on a particular job host. Strips
// contain STL records only; a complete file is a header followed by the strips.
public static class LithophaneMesh
{
    public static void WriteHeader(Stream destination, LithophaneGrid grid)
    {
        Span<byte> header = stackalloc byte[80];
        header.Clear();
        Encoding.ASCII.GetBytes(grid.IsPanel
            ? $"NubArca panel lithophane engine {LithophaneEngine.Current}; millimetres"
            : LithophaneEngine.StlHeader, header);
        destination.Write(header);
        using var writer = new BinaryWriter(destination, Encoding.UTF8, leaveOpen: true);
        writer.Write((uint)grid.TriangleCount);
    }

    public static void WriteStrip(Stream destination, LithophaneSettings settings, Image<La16> map,
        int firstRow, int endRow, CancellationToken cancellationToken = default)
    {
        var grid = new LithophaneGrid(settings);
        if (map.Width != grid.Columns || map.Height != grid.Rows + 1
            || firstRow < 0 || endRow <= firstRow || endRow > grid.Rows)
            throw new ArgumentException("Invalid lithophane strip.");

        if (settings.Panel is { } panel)
        {
            WritePanelStrip(settings, panel, map, firstRow, endRow, Triangle, cancellationToken);
            return;
        }

        var longitudeSin = new double[grid.Columns];
        var longitudeCos = new double[grid.Columns];
        for (var col = 0; col < grid.Columns; col++)
        {
            var phi = 2 * Math.PI * col / grid.Columns - Math.PI;
            (longitudeSin[col], longitudeCos[col]) = Math.SinCos(phi);
        }
        var outer = new Vector3[grid.Columns + 1];
        var inner = new Vector3[grid.Columns + 1];
        var nextOuter = new Vector3[grid.Columns + 1];
        var nextInner = new Vector3[grid.Columns + 1];
        Ring(firstRow, outer, inner);
        for (var row = firstRow; row < endRow; row++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Ring(row + 1, nextOuter, nextInner);
            for (var col = 0; col < grid.Columns; col++)
            {
                if (row == 0)
                {
                    Triangle(outer[0], nextOuter[col], nextOuter[col + 1]);
                    Triangle(inner[0], nextInner[col + 1], nextInner[col]);
                }
                else
                {
                    Triangle(outer[col], nextOuter[col], nextOuter[col + 1]);
                    Triangle(outer[col], nextOuter[col + 1], outer[col + 1]);
                    Triangle(inner[col], nextInner[col + 1], nextInner[col]);
                    Triangle(inner[col], inner[col + 1], nextInner[col + 1]);
                }
                if (row + 1 == grid.Rows)
                {
                    if (settings.InternalFit)
                    {
                        // Follow the boundary of ONE solid: flat natural rim,
                        // optional inward first-layer brim, short socket, then
                        // back to the inner sphere. No overlapping cylinders.
                        var z = nextOuter[col].Z;
                        var opening = settings.OpeningMm / 2;
                        var profile = new List<(double Radius, float Z)>();
                        if (settings.PrintBrim)
                        {
                            profile.Add((opening - LithophaneSettings.BodyBrimWidthMm, z));
                            profile.Add((opening - LithophaneSettings.BodyBrimWidthMm, z + (float)LithophaneSettings.BrimThicknessMm));
                            profile.Add((opening, z + (float)LithophaneSettings.BrimThicknessMm));
                        }
                        else profile.Add((opening, z));
                        profile.Add((opening, z + (float)LithophaneSettings.FitDepthMm));
                        profile.Add((opening + LithophaneSettings.FitWallMm, z + (float)LithophaneSettings.FitDepthMm));
                        var a = nextOuter[col]; var b = nextOuter[col + 1];
                        foreach (var p in profile)
                        {
                            var c = Point(p.Radius, p.Z, col); var d = Point(p.Radius, p.Z, col + 1);
                            Triangle(a, c, d); Triangle(a, d, b);
                            a = c; b = d;
                        }
                        Triangle(a, nextInner[col], nextInner[col + 1]);
                        Triangle(a, nextInner[col + 1], b);
                        Vector3 Point(double radius, float height, int c) => new(
                            (float)(radius * longitudeSin[c % grid.Columns]),
                            (float)(-radius * longitudeCos[c % grid.Columns]), height);
                    }
                    else if (settings.Hanging && settings.PrintAnchor)
                    {
                        // A broad sacrificial foot and a 0.6 mm radial neck.
                        // The groove is 0.32 mm below the final mating plane:
                        // cut there and dress the rim before gluing the cap.
                        var z = nextOuter[col].Z;
                        Vector3 Point(double radius, float height, int c) => new(
                            (float)(radius * longitudeSin[c % grid.Columns]),
                            (float)(-radius * longitudeCos[c % grid.Columns]), height);
                        var profile = new (double Radius, float Z)[]
                        {
                            (grid.BaseRadiusMm, z - 0.32f),
                            (grid.PrintFootRadiusMm, z - (float)grid.BaseHeightMm + 0.4f),
                            (grid.PrintFootRadiusMm, z - (float)grid.BaseHeightMm),
                            (settings.OpeningMm / 2, z - (float)grid.BaseHeightMm),
                            (grid.BaseRadiusMm - 0.6, z - 0.32f),
                        };
                        var a = nextOuter[col]; var b = nextOuter[col + 1];
                        foreach (var p in profile)
                        {
                            var c = Point(p.Radius, p.Z, col); var d = Point(p.Radius, p.Z, col + 1);
                            Triangle(a, c, d); Triangle(a, d, b);
                            a = c; b = d;
                        }
                        Triangle(a, nextInner[col], nextInner[col + 1]);
                        Triangle(a, nextInner[col + 1], b);
                    }
                    else if (settings.HasBaseFit)
                    {
                        // One boundary: (collar wall and floor out to the
                        // opening,) the plug tube down, its optional outward
                        // first-layer brim, back up inside the bore and on to
                        // the sphere's inner rim. The tube's outside is the
                        // opening; its wall grows inwards. Without a collar the
                        // tube leaves the sphere's own rim and the inner rim
                        // closes at the bore, so no edge is shared twice.
                        var z = nextOuter[col].Z;
                        var collar = grid.BaseHeightMm > 0;
                        var top = z - (float)grid.BaseHeightMm;
                        var end = top - (float)settings.BaseFitLengthMm!.Value;
                        var opening = settings.OpeningMm / 2;
                        var bore = opening - settings.BaseFitWallMm!.Value;
                        var brim = (float)LithophaneSettings.BrimThicknessMm;
                        var profile = new List<(double Radius, float Z)> { (opening, top) };
                        if (settings.PrintBrim)
                        {
                            profile.Add((opening, end + brim));
                            profile.Add((opening + LithophaneSettings.BodyBrimWidthMm, end + brim));
                            profile.Add((opening + LithophaneSettings.BodyBrimWidthMm, end));
                        }
                        else profile.Add((opening, end));
                        profile.Add((bore, end));
                        // With the collar the bore rises to the sphere's rim; without
                        // it, on into the reinforcing ring inside the sphere.
                        profile.Add((bore, collar ? z : z + (float)LithophaneSettings.BaseRingMm));
                        var a = nextOuter[col]; var b = nextOuter[col + 1];
                        if (collar)
                        {
                            // The collar's outer wall drops straight from the sphere's rim.
                            var drop = Vector3.UnitZ * (float)grid.BaseHeightMm;
                            Triangle(a, a - drop, b - drop);
                            Triangle(a, b - drop, b);
                            a -= drop; b -= drop;
                        }
                        foreach (var p in profile)
                        {
                            var c = Point(p.Radius, p.Z, col); var d = Point(p.Radius, p.Z, col + 1);
                            Triangle(a, c, d); Triangle(a, d, b);
                            a = c; b = d;
                        }
                        Triangle(a, nextInner[col], nextInner[col + 1]);
                        Triangle(a, nextInner[col + 1], b);
                        Vector3 Point(double radius, float height, int c) => new(
                            (float)(radius * longitudeSin[c % grid.Columns]),
                            (float)(-radius * longitudeCos[c % grid.Columns]), height);
                    }
                    else
                    {
                        var baseOffset = Vector3.UnitZ * (float)grid.BaseHeightMm;
                        var a = nextOuter[col] - baseOffset;
                        var b = nextOuter[col + 1] - baseOffset;
                        var c = nextInner[col] - baseOffset;
                        var d = nextInner[col + 1] - baseOffset;
                        if (grid.BaseHeightMm > 0)
                        {
                            Triangle(nextOuter[col], a, b);
                            Triangle(nextOuter[col], b, nextOuter[col + 1]);
                            Triangle(nextInner[col], d, c);
                            Triangle(nextInner[col], nextInner[col + 1], d);
                        }
                        Triangle(a, c, d);
                        Triangle(a, d, b);
                    }
                }
            }
            (outer, nextOuter) = (nextOuter, outer);
            (inner, nextInner) = (nextInner, inner);
        }

        void Ring(int row, Vector3[] outside, Vector3[] inside)
        {
            var theta = grid.Theta(row);
            var sin = Math.Sin(theta);
            var cos = Math.Cos(theta);
            var innerOwn = settings.InternalFit || grid.HasBaseRing;
            var (innerSin, innerCos) = innerOwn ? Math.SinCos(grid.InnerTheta(row)) : (sin, cos);
            for (var col = 0; col < grid.Columns; col++)
            {
                var direction = row == 0 ? Vector3.UnitZ
                    : new Vector3((float)(sin * longitudeSin[col]), (float)(-sin * longitudeCos[col]), (float)cos);
                var wall = LithophaneSurface.Wall(settings, grid, map[col, row], row, col);
                outside[col] = direction * (float)(settings.ExternalRelief ? settings.InnerRadiusMm + wall : grid.Radius);
                inside[col] = direction * (float)(settings.ExternalRelief ? settings.InnerRadiusMm : grid.Radius - wall);
                if (innerOwn && row > grid.TopRows)
                {
                    // The inner rows end where the joint (sleeve or ring) meets them.
                    var r = settings.ExternalRelief ? settings.InnerRadiusMm : grid.Radius - wall;
                    inside[col] = new Vector3(
                        (float)(r * innerSin * longitudeSin[col]),
                        (float)(-r * innerSin * longitudeCos[col]),
                        (float)(r * innerCos));
                }
                if (row == grid.Rows)
                {
                    var innerRadius = grid.HasBaseRing ? grid.BaseRingRadiusMm
                        : settings.OpeningMm / 2 + (settings.InternalFit ? LithophaneSettings.FitWallMm : 0);
                    inside[col] = new Vector3((float)(innerRadius * longitudeSin[col]),
                        (float)(-innerRadius * longitudeCos[col]), innerOwn ? (float)grid.InnerJoinZ : outside[col].Z);
                }
            }
            // Exact same vertex at the seam, not sin(2π)'s rounded neighbour.
            outside[grid.Columns] = outside[0];
            inside[grid.Columns] = inside[0];
        }

        void Triangle(Vector3 a, Vector3 b, Vector3 c)
        {
            var normal = Vector3.Normalize(Vector3.Cross(b - a, c - a));
            Span<byte> record = stackalloc byte[50];
            Vertex(record, 0, normal); Vertex(record, 12, a); Vertex(record, 24, b); Vertex(record, 36, c);
            record[48] = 0; record[49] = 0;
            destination.Write(record);
        }
        static void Vertex(Span<byte> target, int offset, Vector3 v)
        {
            BinaryPrimitives.WriteSingleLittleEndian(target[offset..], v.X);
            BinaryPrimitives.WriteSingleLittleEndian(target[(offset + 4)..], v.Y);
            BinaryPrimitives.WriteSingleLittleEndian(target[(offset + 8)..], v.Z);
        }
    }

    // The map's first row is the top edge when looking down +Z towards
    // the flat back at Z=0. Reconstruct the very same shared edge on resume.
    private static void WritePanelStrip(LithophaneSettings settings, LithophanePanelSettings panel,
        Image<La16> map, int firstRow, int endRow, Action<Vector3, Vector3, Vector3> triangle,
        CancellationToken cancellationToken)
    {
        var lastCol = map.Width - 1;
        var lastRow = map.Height - 1;
        var upper = new Vector3[map.Width];
        var lower = new Vector3[map.Width];
        Fill(firstRow, upper);
        for (var row = firstRow; row < endRow; row++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Fill(row + 1, lower);
            for (var col = 0; col < lastCol; col++)
            {
                var a = upper[col];
                var b = lower[col];
                var c = lower[col + 1];
                var d = upper[col + 1];
                Quad(a, b, c, d);
                Quad(Back(a), Back(d), Back(c), Back(b));
                if (row == 0) Quad(a, d, Back(d), Back(a));
                if (row + 1 == lastRow) Quad(c, b, Back(b), Back(c));
                if (col == 0) Quad(b, a, Back(a), Back(b));
                if (col + 1 == lastCol) Quad(d, c, Back(c), Back(d));
            }
            (upper, lower) = (lower, upper);
        }

        void Fill(int row, Vector3[] edge)
        {
            var y = (float)(panel.HeightMm * (lastRow - row) / lastRow);
            for (var col = 0; col <= lastCol; col++)
                edge[col] = new Vector3((float)(panel.WidthMm * col / lastCol), y,
                    (float)settings.Thickness(map[col, row]));
        }

        static Vector3 Back(Vector3 p) => new(p.X, p.Y, 0);

        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            triangle(a, b, c);
            triangle(a, c, d);
        }
    }
}
