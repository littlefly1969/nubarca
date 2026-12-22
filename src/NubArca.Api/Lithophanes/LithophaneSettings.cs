using System.Text.Json.Serialization;
using NubArca.Api.Print;
using SixLabors.ImageSharp.PixelFormats;

namespace NubArca.Api.Lithophanes;

// All dimensions include the optional dark rim. Placement coordinates refer
// to the photograph after a clockwise quarter-turn rotation.
public sealed record LithophanePanelSettings(
    double WidthMm, double HeightMm, double BorderMm = 0, int RotationDegrees = 0, bool Invert = false)
{
    [JsonIgnore]
    public double FrameAspect => (WidthMm - 2 * BorderMm) / (HeightMm - 2 * BorderMm);

    public double RotatedAspect(double aspect) => RotationDegrees is 90 or 270 ? 1 / aspect : aspect;

    internal bool IsValid() =>
        WidthMm is >= 10 and <= 300 && HeightMm is >= 10 and <= 300
        && BorderMm is >= 0 and <= 20 && Math.Min(WidthMm, HeightMm) - 2 * BorderMm >= 5
        && RotationDegrees is 0 or 90 or 180 or 270;
}

public sealed record LithophaneSettings
{
    // Null (including an absent field in saved JSON) is the original sphere.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public LithophanePanelSettings? Panel { get; init; }

    public double DiameterMm { get; init; } = 80;
    public double MinThicknessMm { get; init; } = 0.8;
    public double MaxThicknessMm { get; init; } = 2.8;
    public double OpeningMm { get; init; } = 20;
    // Opted into by new projects. Omitted for legacy settings so their mesh,
    // checkpoints and idempotency fingerprint remain unchanged.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool BaseCollar { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool ExternalRelief { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Hanging { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool PrintAnchor { get; init; }
    // New hanging joint; absent fields preserve already generated projects.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool InternalFit { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool PrintBrim { get; init; }

    // Standing only: a plug tube under the sphere (or under its collar, when
    // there is one). Its outer diameter is the clear opening, its wall grows
    // inwards. With PrintBrim it ends in a removable first-layer brim.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? BaseFitLengthMm { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? BaseFitWallMm { get; init; }
    [JsonIgnore]
    public bool HasBaseFit => BaseFitLengthMm is not null;

    public const double FitDepthMm = 2;
    public const double FitWallMm = 1;
    public const double BrimThicknessMm = 0.16;
    public const double BaseRingMm = 1.6;
    public const double BodyBrimWidthMm = 5;
    public const double CapBrimWidthMm = 3;
    // The crop frame and its size on the sphere are independent. Missing in
    // legacy settings: their angular area and framing remain byte-compatible.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? FrameAspect { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? PictureScale { get; init; }
    // Null keeps the original projection, centred on the equator, in which a
    // degree of longitude narrows towards the poles. A value (new projects:
    // 0) raises (+) or lowers (−) the photograph's centre by that many degrees
    // in the sphere as it is used, and lays the photograph with a projection
    // centred on it: distances from its centre are exact in every direction,
    // so it keeps its shape wherever it sits and narrows far less at its edges.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? PhotoLatitudeDegrees { get; init; }
    public double ResolutionMm { get; init; } = 0.3;
    public double PictureWidthDegrees { get; init; } = 160;
    public double PictureHeightDegrees { get; init; } = 110;
    public double CenterX { get; init; } = 0.5;
    public double CenterY { get; init; } = 0.5;
    public double Zoom { get; init; } = 1;
    public double Brightness { get; init; }
    public double Contrast { get; init; } = 1;
    public double Gamma { get; init; } = 1;
    // The wall outside the photograph. Only its inner surface moves: the
    // outside stays a perfect sphere. Absent in projects saved before it
    // existed, which keeps their background at the photo's thinnest wall.
    public double? BackgroundThicknessMm { get; init; }

    // Opt-in keeps old projects and interrupted strips byte-compatible.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool UseSourceAlpha { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? BackgroundTextureHeightMm { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? BackgroundTextureGrainMm { get; init; }
    [JsonIgnore]
    public double TextureHeight => BackgroundTextureHeightMm ?? 0;
    [JsonIgnore]
    public double TextureGrain => BackgroundTextureGrainMm ?? 1.5;
    [JsonIgnore]
    public double ThickestWallMm => Math.Max(MaxThicknessMm, BackgroundWallMm + TextureHeight);

    // Words of the owner's own, drawn as the thickest wall so they read dark
    // against the light. Absent (null) in every project saved before text
    // existed and in every project without text; never written as null, so
    // such a project's stored settings are byte-for-byte what they were.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Text { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? TextFont { get; init; }
    // Height of a line of capitals on the sphere's surface, in mm.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? TextHeightMm { get; init; }
    // "below" (default) or "above" the photograph, or "onPhoto": inside it, at its foot.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? TextPosition { get; init; }

    // Null preserves the photo-relative positioning of existing projects.
    // Explicit zero centres the text block on the sphere's equator.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? TextLatitudeDegrees { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? TextLongitudeDegrees { get; init; }

    public const int TextMaxLength = 60;
    public const int TextMaxLines = 2;
    public const double DefaultTextHeightMm = 8;
    public static readonly string[] TextPositions = ["below", "above", "onPhoto"];

    [JsonIgnore]
    public double TextHeight => TextHeightMm ?? DefaultTextHeightMm;
    [JsonIgnore]
    public string TextPlacement => TextPosition ?? "below";
    [JsonIgnore]
    public bool HasText => !string.IsNullOrWhiteSpace(Text);

    public double BackgroundWallMm => BackgroundThicknessMm ?? MinThicknessMm;
    [JsonIgnore]
    public double InnerRadiusMm => DiameterMm / 2 - (ExternalRelief ? BackgroundWallMm : MinThicknessMm);
    [JsonIgnore]
    public double PhotoHeightDegrees => FrameAspect is null ? PictureHeightDegrees
        : PhotoHeightLimit * (PictureScale ?? 0.8);
    [JsonIgnore]
    public double PhotoWidthDegrees => FrameAspect is null ? PictureWidthDegrees : PhotoHeightDegrees * FrameAspect.Value;
    [JsonIgnore]
    private double PhotoHeightLimit
    {
        get
        {
            // Keep the crop away from the opening and the cap seam, including
            // its blend. A square/portrait frame must not disappear into a lid.
            var grid = new LithophaneGrid(this);
            var height = 2 * (grid.BottomAngle * 180 / Math.PI - 90)
                - 2 * BlendMm / grid.Radius * 180 / Math.PI - 4;
            return Math.Min(Math.Min(140, 280 / FrameAspect!.Value), height);
        }
    }
    // Width of the smooth ramp between the photograph's edge and the background.
    public const double BlendMm = 2;

    public const int MaxTriangles = 2_000_000;

    public bool IsValid() =>
        Between(MinThicknessMm, 0.4, 2)
        && (BackgroundThicknessMm is null || Between(BackgroundThicknessMm.Value, 0.4, 2))
        && Between(MaxThicknessMm, MinThicknessMm + 0.1, 5)
        && Between(ResolutionMm, 0.15, 1)
        && PhotoPlacementGeometry.IsStructurallyValid(new(CenterX, CenterY, Zoom))
        && Between(Brightness, -0.5, 0.5) && Between(Contrast, 0.25, 3) && Between(Gamma, 0.3, 3)
        && (Panel is null ? SphereIsValid() : Panel.IsValid()
            && !Hanging && !PrintAnchor && !InternalFit && !PrintBrim && !BaseCollar
            && BaseFitLengthMm is null && BaseFitWallMm is null
            && Text is null && BackgroundThicknessMm is null && TextureHeight == 0
            && PhotoLatitudeDegrees is null && FrameAspect is null && PictureScale is null)
        && new LithophaneGrid(this).TriangleCount <= MaxTriangles;

    private bool SphereIsValid() =>
        Between(DiameterMm, 40, 200) && Between(OpeningMm, 4, DiameterMm * 0.65)
        && (!Hanging || (ExternalRelief && Between(OpeningMm, 16, DiameterMm * 0.65)
            && (BackgroundWallMm >= 0.8 || InternalFit)))
        && (!InternalFit || (Hanging && !PrintAnchor))
        && (!PrintBrim || InternalFit || (HasBaseFit && !Hanging))
        && BaseFitIsValid()
        && Between(PictureWidthDegrees, 40, 300) && Between(PictureHeightDegrees, 30, 140)
        && (FrameAspect is null || Between(FrameAspect.Value, 0.2, 5))
        && (PictureScale is null || (FrameAspect is not null && Between(PictureScale.Value, 0.2, 1)))
        && Between(TextureHeight, 0, 0.4) && Between(TextureGrain, 0.8, 3)
        && (TextureHeight == 0 || ExternalRelief)
        && TextIsValid()
        && (PhotoLatitudeDegrees is null || (Between(PhotoLatitudeDegrees.Value, -60, 60) && PhotoClearOfOpening()));

    // The raised or lowered frame still keeps the opening and its blend clear,
    // corners included: off the equator they reach further than its middle.
    public bool PhotoClearOfOpening()
    {
        var grid = new LithophaneGrid(this);
        var limit = grid.BottomAngle * 180 / Math.PI - BlendMm / grid.Radius * 180 / Math.PI - 2;
        var reach = LithophaneProjection.FurthestTheta(PhotoWidthDegrees, PhotoHeightDegrees,
            90 - (PhotoLatitudeDegrees ?? 0), towardsOpeningBelow: !Hanging);
        return Hanging ? reach >= 180 - limit - 1e-6 : reach <= limit + 1e-6;
    }

    // One or two lines, nothing invisible but the line break, and nothing the
    // faces cannot draw (an emoji would print as an empty box). Refused, never
    // silently trimmed: the preview shows exactly what will be printed.
    private bool TextIsValid()
    {
        if (!TextFonts.IsKnown(TextFont)) return false;
        if (TextHeightMm is { } height && !Between(height, 3, 30)) return false;
        if (TextPosition is not null && !TextPositions.Contains(TextPosition)) return false;
        if (TextLatitudeDegrees is { } latitude && !Between(latitude, -60, 60)) return false;
        if (TextLongitudeDegrees is { } longitude && !Between(longitude, -180, 180)) return false;
        if (Text is null) return true;
        if (Text.Length > TextMaxLength || Text.Any(char.IsSurrogate)) return false;
        if (Text.Any(c => char.IsControl(c) && c != '\n')) return false;
        return Text.Split('\n').Length <= TextMaxLines;
    }

    private bool BaseFitIsValid()
    {
        if (BaseFitLengthMm is null && BaseFitWallMm is null) return true;
        if (BaseFitLengthMm is not { } length || BaseFitWallMm is not { } wall) return false;
        return !Hanging && Between(length, 1, 50)
            && Between(wall, 0.8, Math.Min(5, OpeningMm / 2 - 1));
    }

    private static bool Between(double v, double min, double max) => double.IsFinite(v) && v >= min && v <= max;

    public double Thickness(byte luminance) => MinThicknessMm + (1 - luminance / 255d) * (MaxThicknessMm - MinThicknessMm);

    // Photo wall and background wall mixed by coverage; a fully covered vertex
    // is exactly the photograph's own thickness.
    public double Thickness(La16 pixel) => pixel.A == 255 ? Thickness(pixel.L)
        : pixel.A / 255d * Thickness(pixel.L) + (1 - pixel.A / 255d) * BackgroundWallMm;
}

// The equator is an exact ring and the longitude count is divisible by four:
// even a coarse mesh has exactly the requested external bounding diameter.
public sealed class LithophaneGrid
{
    public LithophaneGrid(LithophaneSettings settings)
    {
        if (settings.Panel is { } panel)
        {
            // Unlike a closed sphere the last column cannot wrap to the first.
            IsPanel = true;
            Radius = panel.WidthMm / 2;
            Columns = (int)Math.Ceiling(panel.WidthMm / settings.ResolutionMm) + 1;
            Rows = (int)Math.Ceiling(panel.HeightMm / settings.ResolutionMm);
            return;
        }
        Radius = settings.DiameterMm / 2;
        Columns = 4 * (int)Math.Ceiling(Math.PI * settings.DiameterMm / settings.ResolutionMm / 4);
        TopRows = (int)Math.Ceiling(Math.PI * Radius / 2 / settings.ResolutionMm);
        var innerRadius = settings.InnerRadiusMm;
        var opening = settings.OpeningMm / 2;
        var bottomZ = -Math.Sqrt(innerRadius * innerRadius - opening * opening);
        HasBaseRing = settings.HasBaseFit && !settings.Hanging && !settings.BaseCollar;
        if (HasBaseRing)
        {
            // Near the opening the wall is the background wall on both sides
            // of the relief, so this is where the inner surface really lies.
            innerRadius = settings.ExternalRelief ? settings.InnerRadiusMm : Radius - settings.BackgroundWallMm;
            // A collar-free plug tube leaves the sphere's own rim. Cut the
            // sphere where its INNER surface reaches the tube's bore, not the
            // opening, so the shell's cut face lies on the tube's wall and the
            // two fuse face to face; cut at the opening they met on a single
            // circle, joined by a sliver a few tenths of a mm thick. Never so
            // low that the sphere's outside ends within 0.2 mm of the tube's
            // outside (a wide opening on a thin shell): keep a small ledge.
            var bore = opening - (settings.BaseFitWallMm ?? 0);
            bottomZ = Math.Max(-Math.Sqrt(innerRadius * innerRadius - bore * bore),
                -Math.Sqrt(Radius * Radius - (opening + 0.2) * (opening + 0.2)));

            // Near the opening the sphere's floor is almost flat, so above the
            // cut the shell leaves the tube's wall within two printed layers.
            // A ring inside the sphere carries the bore straight up by
            // BaseRingMm and returns to the shell at 45 degrees: the tube is
            // welded over that height, the outside is unchanged, the bore stays
            // clear, and no surface overhangs more than 45 degrees.
            var top = bottomZ + LithophaneSettings.BaseRingMm;
            double Floor(double r) => Math.Max(bottomZ, -Math.Sqrt(Math.Max(0, innerRadius * innerRadius - r * r)));
            double lo = bore, hi = bore + LithophaneSettings.BaseRingMm;
            for (var i = 0; i < 60; i++)
            {
                var mid = (lo + hi) / 2;
                if (top - (mid - bore) > Floor(mid)) lo = mid; else hi = mid;
            }
            BaseRingRadiusMm = lo;
            InnerJoinZ = Floor(lo);
            InnerBottomAngle = Math.Acos(InnerJoinZ / innerRadius);
        }
        if (settings.Hanging)
            BaseHeightMm = settings.PrintAnchor ? Math.Clamp(settings.OpeningMm * 0.1, 2, 4) : 0;
        else if (settings.BaseCollar)
        {
            // A wider, straight annular foot, scaled to the clear LED opening.
            // Truncate the sphere at the same outer radius as the collar so
            // the two share their seam instead of overlapping separate solids.
            var baseRadius = Math.Max(Math.Sqrt(Radius * Radius - bottomZ * bottomZ),
                settings.OpeningMm / 2 + Math.Clamp(settings.OpeningMm * 0.2, 1.2, 5));
            bottomZ = -Math.Sqrt(Radius * Radius - baseRadius * baseRadius);
            BaseHeightMm = Math.Clamp(settings.OpeningMm * 0.1, 1, 4);
        }
        BottomAngle = Math.Acos(bottomZ / Radius);
        if (!HasBaseRing)
        {
            InnerBottomAngle = settings.InternalFit
                ? Math.PI - Math.Asin((settings.OpeningMm / 2 + LithophaneSettings.FitWallMm) / innerRadius)
                : BottomAngle;
            InnerJoinZ = settings.InternalFit ? innerRadius * Math.Cos(InnerBottomAngle) : bottomZ;
        }
        Rows = TopRows + (int)Math.Ceiling((BottomAngle - Math.PI / 2) * Radius / settings.ResolutionMm);
        RimSegments = settings.InternalFit ? (settings.PrintBrim ? 6 : 4)
            : settings.Hanging && settings.PrintAnchor ? 6
            : settings.HasBaseFit ? (BaseHeightMm > 0 ? 6 : 5) + (settings.PrintBrim ? 2 : 0)
            : BaseHeightMm > 0 ? 3 : 1;
        PrintFootRadiusMm = BaseRadiusMm + (settings.Hanging && settings.PrintAnchor
            ? Math.Clamp(settings.OpeningMm * 0.15, 3, 6) : 0);
    }

    public double Radius { get; }
    public int Columns { get; }
    public int TopRows { get; }
    public int Rows { get; }
    public double BottomAngle { get; }
    public double InnerBottomAngle { get; }
    // Collar-free plug tube: the reinforcing ring inside the sphere, which
    // meets the inner surface at this radius and InnerJoinZ.
    public bool HasBaseRing { get; }
    public double BaseRingRadiusMm { get; }
    public double InnerJoinZ { get; }
    public double BaseHeightMm { get; }
    public double BaseRadiusMm => Radius * Math.Sin(BottomAngle);
    public double PrintFootRadiusMm { get; }
    public int RimSegments { get; }
    public bool IsPanel { get; }
    // Panel: two triangles per cell on each face, two per perimeter edge.
    public int TriangleCount => IsPanel
        ? checked(4 * ((Columns - 1) * Rows + (Columns - 1) + Rows))
        : checked(4 * Columns * Rows + 2 * Columns * (RimSegments - 1));
    public long StlBytes => 84L + 50L * TriangleCount;
    public double Theta(int row) => row <= TopRows
        ? Math.PI / 2 * row / TopRows
        : Math.PI / 2 + (BottomAngle - Math.PI / 2) * (row - TopRows) / (Rows - TopRows);

    public double InnerTheta(int row) => row <= TopRows ? Theta(row)
        : Math.PI / 2 + (InnerBottomAngle - Math.PI / 2) * (row - TopRows) / (Rows - TopRows);

    public double DesignTheta(int row, bool hanging) => hanging ? Math.PI - Theta(row) : Theta(row);
    public double DesignLongitude(int col, bool hanging) => (360d * col / Columns - 180) * (hanging ? -1 : 1);
}
