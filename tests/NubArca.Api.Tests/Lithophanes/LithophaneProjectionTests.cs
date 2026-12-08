using System.Text.Json;
using NubArca.Api.Lithophanes;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace NubArca.Api.Tests.Lithophanes;

public sealed class LithophaneProjectionTests
{
    // A new standing project: square frame, external relief, the default collar.
    private static readonly LithophaneSettings Square = new()
    {
        DiameterMm = 80, OpeningMm = 20, ResolutionMm = 0.5, ExternalRelief = true, BaseCollar = true,
        BackgroundThicknessMm = 0.8, FrameAspect = 1, PictureScale = 0.6, PhotoLatitudeDegrees = 0,
    };

    [Theory]
    [InlineData(90, 0, 25)]
    [InlineData(60, 90, 40)]
    [InlineData(120, 180, 30)]
    [InlineData(30, 270, 100)]
    public void Distance_From_The_Centre_Is_Exact_In_Every_Direction(double centre, double azimuth, double distance)
    {
        // Walk `distance` degrees of arc from the centre along `azimuth` (0 = up, 90 = towards +longitude).
        var (sinA, cosA) = Math.SinCos(azimuth * Math.PI / 180);
        var theta = LithophaneProjection.ThetaOf(distance * sinA, -distance * cosA, centre);
        var (x, y) = LithophaneProjection.ToPlane(theta, Longitude(distance * sinA, -distance * cosA, centre), centre);
        Assert.Equal(distance * sinA, x, 6);
        Assert.Equal(-distance * cosA, y, 6);
        Assert.Equal(distance, Math.Sqrt(x * x + y * y), 6);
        // Straight up or down the meridian it is plain latitude.
        Assert.Equal(centre + 20, LithophaneProjection.ThetaOf(0, 20, centre), 9);
        Assert.Equal(centre - 20, LithophaneProjection.ThetaOf(0, -20, centre), 9);

        static double Longitude(double x, double y, double centreTheta)
        {
            // Inverse of the plane for the test only: the point's longitude.
            var rho = Math.Sqrt(x * x + y * y) * Math.PI / 180;
            var (sinC, cosC) = Math.SinCos(centreTheta * Math.PI / 180);
            var r = rho == 0 ? 0 : Math.Sin(rho) / (rho * 180 / Math.PI);
            var px = Math.Cos(rho) * sinC + r * y * cosC;
            var py = r * x;
            return Math.Atan2(py, px) * 180 / Math.PI;
        }
    }

    [Fact]
    public void A_Raised_Photo_Keeps_Its_Shape_And_Narrows_Less_Than_The_Old_Projection()
    {
        var level = Footprint(Square);
        var raised = Footprint(Square with { PhotoLatitudeDegrees = 30 });
        var height = Square.PhotoHeightDegrees;
        // Down its middle the raised photo is exactly 30° higher, and as tall.
        Assert.Equal(90 - height / 2, level.Top, 0);
        Assert.Equal(90 - 30 - height / 2, raised.Top, 0);
        Assert.Equal(level.Bottom - level.Top, raised.Bottom - raised.Top, 0);
        // Same shape wherever it sits: its corners are at their true distance
        // from its centre, raised or not (half the frame's diagonal, ±1 grid step).
        var diagonal = Math.Sqrt(Math.Pow(Square.PhotoWidthDegrees, 2) + Math.Pow(height, 2)) / 2;
        Assert.InRange(level.CornerDegrees, diagonal - 1.2, diagonal + 0.2);
        Assert.InRange(raised.CornerDegrees, diagonal - 1.2, diagonal + 0.2);
        // With longitude and latitude the corners are pulled in towards the
        // centre, because each circle of latitude is shorter than the equator.
        var legacy = Footprint(Square with { PhotoLatitudeDegrees = null });
        Assert.True(legacy.CornerDegrees < diagonal - 2, $"{legacy.CornerDegrees} vs {diagonal}");
        Assert.Equal(legacy.MiddleWidthMm, level.MiddleWidthMm, 0);
    }

    [Fact]
    public void A_Hanging_Photo_Is_Raised_Towards_Its_Hook()
    {
        var hanging = Square with { Hanging = true, BaseCollar = false, PhotoLatitudeDegrees = 20 };
        Assert.True(hanging.IsValid());
        Assert.InRange(Footprint(hanging).Top - (90 - 20 - hanging.PhotoHeightDegrees / 2), -0.8, 0.8);
    }

    [Fact]
    public void The_Opening_Bounds_How_Far_The_Photo_Moves_Towards_It()
    {
        Assert.True(Square.IsValid());
        Assert.True((Square with { PhotoLatitudeDegrees = 60 }).IsValid());
        Assert.True((Square with { PhotoLatitudeDegrees = -5 }).IsValid());
        Assert.False((Square with { PhotoLatitudeDegrees = -30 }).IsValid());
        Assert.False((Square with { PhotoLatitudeDegrees = 61 }).IsValid());
        // At full size the frame already reaches the opening: it may only go up.
        var full = Square with { PictureScale = 1 };
        Assert.True(full.IsValid());
        Assert.False((full with { PhotoLatitudeDegrees = -1 }).IsValid());
        Assert.True((full with { PhotoLatitudeDegrees = 10 }).IsValid());
        // Hanging: the opening is at the top, so raising is what is bounded.
        var hanging = full with { Hanging = true, BaseCollar = false };
        Assert.True(hanging.IsValid());
        Assert.False((hanging with { PhotoLatitudeDegrees = 1 }).IsValid());
        Assert.True((hanging with { PhotoLatitudeDegrees = -10 }).IsValid());
    }

    [Fact]
    public void Projects_Without_The_Field_Keep_Their_Settings_And_Old_Projection()
    {
        var legacy = Square with { PhotoLatitudeDegrees = null };
        Assert.DoesNotContain("photoLatitude", JsonSerializer.Serialize(legacy, JsonSerializerOptions.Web));
        Assert.Contains("\"photoLatitudeDegrees\":0", JsonSerializer.Serialize(Square, JsonSerializerOptions.Web));
        // The old projection narrows the top edge with the cosine of its latitude.
        var footprint = Footprint(legacy);
        var top = (90 - footprint.Top) * Math.PI / 180;
        Assert.InRange(footprint.TopWidthMm / (footprint.MiddleWidthMm * Math.Cos(top)), 0.97, 1.03);
    }

    [Fact]
    public void Words_Below_The_Photo_Follow_It_Up()
    {
        var words = Square with { Text = "Natale", TextLatitudeDegrees = null };
        var grid = new LithophaneGrid(words);
        int LowestInkRow(LithophaneSettings s)
        {
            using var map = Map(s);
            var rows = new List<int>();
            for (var row = 0; row <= grid.Rows; row++)
                for (var col = 0; col < grid.Columns; col++)
                    if (map[col, row].A == 255 && map[col, row].L == 0) rows.Add(row);
            return rows.Max();
        }
        var level = LowestInkRow(words);
        var raised = LowestInkRow(words with { PhotoLatitudeDegrees = 20 });
        Assert.Equal(20, (grid.DesignTheta(level, false) - grid.DesignTheta(raised, false)) * 180 / Math.PI, 0);
    }

    private static Image<La16> Map(LithophaneSettings s)
    {
        using var photo = new Image<Rgba32>(40, 40, new Rgba32(255, 255, 255));
        return LithophaneImage.CreateMap(photo, s);
    }

    // Fully covered vertices: the frame's top and bottom along the front
    // meridian (degrees from the north pole, as used), and the arc width of
    // the rows nearest its top edge, its middle and its bottom edge.
    private static (double Top, double Bottom, double TopWidthMm, double MiddleWidthMm, double CornerDegrees) Footprint(LithophaneSettings s)
    {
        Assert.True(s.IsValid());
        var grid = new LithophaneGrid(s);
        using var map = Map(s);
        var covered = new Dictionary<int, int>();
        double top = double.MaxValue, bottom = double.MinValue, corner = 0;
        var (sinC, cosC) = Math.SinCos((90 - (s.PhotoLatitudeDegrees ?? 0)) * Math.PI / 180);
        for (var row = 1; row < grid.Rows; row++)
            for (var col = 0; col < grid.Columns; col++)
            {
                if (map[col, row].A != 255) continue;
                covered[row] = covered.GetValueOrDefault(row) + 1;
                var t = grid.DesignTheta(row, s.Hanging);
                var l = grid.DesignLongitude(col, s.Hanging) * Math.PI / 180;
                var along = Math.Sin(t) * Math.Cos(l) * sinC + Math.Cos(t) * cosC;
                corner = Math.Max(corner, Math.Acos(Math.Clamp(along, -1, 1)) * 180 / Math.PI);
                if (Math.Abs(grid.DesignLongitude(col, s.Hanging)) > 1) continue;
                var theta = grid.DesignTheta(row, s.Hanging) * 180 / Math.PI;
                top = Math.Min(top, theta); bottom = Math.Max(bottom, theta);
            }
        double Width(double theta)
        {
            var row = covered.Keys.MinBy(r => Math.Abs(grid.DesignTheta(r, s.Hanging) * 180 / Math.PI - theta));
            return covered[row] * 2 * Math.PI * grid.Radius * Math.Sin(grid.Theta(row)) / grid.Columns;
        }
        return (top, bottom, Width(top + 1), Width((top + bottom) / 2), corner);
    }
}
