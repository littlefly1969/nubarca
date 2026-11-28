using SixLabors.ImageSharp.PixelFormats;

namespace NubArca.Api.Lithophanes;

// A deterministic continuous field in physical millimetres: no seam, no
// per-strip random state, no extra triangles, and no removal of wall material.
public static class LithophaneSurface
{
    public static double Wall(LithophaneSettings settings, LithophaneGrid grid, La16 pixel, int row, int col)
    {
        var wall = settings.Thickness(pixel);
        if (settings.TextureHeight == 0 || pixel.A == 255 || row == grid.Rows) return wall;
        var theta = grid.Theta(row);
        var rim = Smooth(Math.Clamp((grid.BottomAngle - theta) * grid.Radius / Math.Max(2, settings.TextureGrain), 0, 1));
        var phi = 2 * Math.PI * (col % grid.Columns) / grid.Columns - Math.PI;
        var scale = grid.Radius / settings.TextureGrain;
        var x = row == 0 ? 0 : scale * Math.Sin(theta) * Math.Sin(phi);
        var y = row == 0 ? 0 : -scale * Math.Sin(theta) * Math.Cos(phi);
        var z = scale * Math.Cos(theta);
        var noise = Padding(x, y, z);
        return wall + settings.TextureHeight * Smooth(1 - pixel.A / 255d) * rim * noise;
    }

    // Irregular padding: fractal noise whose octaves are rotated and offset so
    // no lattice axis lines up, read through a second noise field (domain
    // warping) so the tufts vary in size and shape and never repeat. Still a
    // pure function of the position: identical across strips and the seam.
    private static double Padding(double x, double y, double z)
    {
        var wx = Fractal(x + 17.3, y - 4.1, z + 9.7) - 0.5;
        var wy = Fractal(x - 11.9, y + 23.5, z - 6.2) - 0.5;
        var wz = Fractal(x + 5.4, y + 13.8, z + 31.1) - 0.5;
        var n = Fractal(x + 1.6 * wx, y + 1.6 * wy, z + 1.6 * wz);
        // Fractal sums crowd around one half: spread them over the full height.
        return Smooth(Math.Clamp((n - 0.5) * 2.2 + 0.5, 0, 1));
    }

    private static double Fractal(double x, double y, double z)
    {
        double sum = 0, weight = 0, amplitude = 1;
        for (var octave = 0; octave < 4; octave++)
        {
            sum += amplitude * Noise(x, y, z);
            weight += amplitude;
            amplitude *= 0.5;
            // Rotate (non-axis-aligned, irrational-ish angles), scale and shift.
            (x, y, z) = (
                2.03 * (0.36 * x + 0.48 * y - 0.80 * z) + 3.7,
                2.03 * (-0.80 * x + 0.60 * y) - 1.9,
                2.03 * (0.48 * x + 0.64 * y + 0.60 * z) + 7.3);
        }
        return sum / weight;
    }

    private static double Smooth(double v) => v * v * (3 - 2 * v);
    private static double Mix(double a, double b, double t) => a + (b - a) * t;

    private static double Noise(double x, double y, double z)
    {
        var ix = (int)Math.Floor(x); var iy = (int)Math.Floor(y); var iz = (int)Math.Floor(z);
        var fx = Smooth(x - ix); var fy = Smooth(y - iy); var fz = Smooth(z - iz);
        double Plane(int k) => Mix(
            Mix(Hash(ix, iy, k), Hash(ix + 1, iy, k), fx),
            Mix(Hash(ix, iy + 1, k), Hash(ix + 1, iy + 1, k), fx), fy);
        return Mix(Plane(iz), Plane(iz + 1), fz);
    }

    private static double Hash(int x, int y, int z)
    {
        unchecked
        {
            uint h = (uint)x * 374761393u ^ (uint)y * 668265263u ^ (uint)z * 2246822519u;
            h = (h ^ (h >> 13)) * 1274126177u;
            return (h ^ (h >> 16)) / (double)uint.MaxValue;
        }
    }
}
