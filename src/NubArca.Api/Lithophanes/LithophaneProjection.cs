namespace NubArca.Api.Lithophanes;

// The photograph's plane, laid on the sphere around the photograph's centre
// (azimuthal equidistant): a point's distance from the centre, in degrees of
// arc, is its distance on the plane, in every direction. X grows with
// longitude, Y downwards (towards larger angles from the north pole), so on
// the equator near the centre it matches the original longitude/latitude
// drawing. Angles are in the sphere's design orientation, as it is used.
public static class LithophaneProjection
{
    public static (double X, double Y) ToPlane(double thetaDegrees, double lonDegrees, double centreThetaDegrees)
    {
        var (sinT, cosT) = Math.SinCos(thetaDegrees * Math.PI / 180);
        var (sinL, cosL) = Math.SinCos(lonDegrees * Math.PI / 180);
        var (sinC, cosC) = Math.SinCos(centreThetaDegrees * Math.PI / 180);
        var (px, py, pz) = (sinT * cosL, sinT * sinL, cosT);
        var along = px * sinC + pz * cosC;
        var east = py;
        var down = px * cosC - pz * sinC;
        var side = Math.Sqrt(east * east + down * down);
        var rho = Math.Atan2(side, along) * 180 / Math.PI;
        // The antipode has no direction; it is never inside a frame (< 180°).
        if (side < 1e-12) return (rho, 0);
        return (east / side * rho, down / side * rho);
    }

    public static double ThetaOf(double x, double y, double centreThetaDegrees)
    {
        var rho = Math.Sqrt(x * x + y * y);
        var (sinC, cosC) = Math.SinCos(centreThetaDegrees * Math.PI / 180);
        if (rho < 1e-12) return centreThetaDegrees;
        var (sinR, cosR) = Math.SinCos(rho * Math.PI / 180);
        var z = cosR * cosC - sinR * (y / rho) * sinC;
        return Math.Acos(Math.Clamp(z, -1, 1)) * 180 / Math.PI;
    }

    // The largest (or, for an opening above, smallest) angle from the north
    // pole that any point of a centred width × height frame reaches.
    public static double FurthestTheta(double width, double height, double centreThetaDegrees, bool towardsOpeningBelow)
    {
        const int steps = 64;
        var best = towardsOpeningBelow ? double.MinValue : double.MaxValue;
        for (var i = 0; i <= steps; i++)
        {
            var t = (double)i / steps - 0.5;
            foreach (var (x, y) in new[] { (t * width, -height / 2), (t * width, height / 2),
                         (-width / 2, t * height), (width / 2, t * height) })
            {
                var theta = ThetaOf(x, y, centreThetaDegrees);
                best = towardsOpeningBelow ? Math.Max(best, theta) : Math.Min(best, theta);
            }
        }
        return best;
    }
}
