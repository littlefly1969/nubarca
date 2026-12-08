using SixLabors.Fonts;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Drawing;
using SixLabors.ImageSharp.Drawing.Processing;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace NubArca.Api.Print;

public static class PhotoTextRenderer
{
    // Geometry mirrors photoTextRect and the browser's speech polygon.
    public static void Draw(Image<Rgba32> sheet, Rectangle frame, string? text,
        PhotoTextLayout? layout, string? fontId = null, string? assetRoot = null)
    {
        if (string.IsNullOrEmpty(text) || layout is null || layout.Mode == "below") return;
        if (!layout.IsValid()) throw new ArgumentException("Invalid text layout", nameof(layout));
        var width = (float)(frame.Width * layout.Width);
        var height = (float)(frame.Height * layout.Height);
        var left = frame.X + (float)((frame.Width - width) * layout.X);
        var top = frame.Y + (float)((frame.Height - height) * layout.Y);
        var bubble = layout.Mode == "bubble";
        var cloud = bubble && layout.Shape == "cloud";
        if (bubble)
        {
            PointF P(double x, double y) => new(left + (float)x * width, top + (float)y * height);
            var fill = Color.White.WithAlpha((float)layout.Opacity);
            var ink = Color.FromRgb(23, 23, 23);
            var stroke = Math.Max(1, width * .003f);
            IPath[] shapes;
            if (cloud)
            {
                var (body, puffs) = CloudOutline(layout.Tail);
                shapes = [new Polygon(new LinearLineSegment(body.Select(p => P(p.X / 100, p.Y / 100)).ToArray())),
                    .. puffs.Select(p => (IPath)new EllipsePolygon(P(p.Cx / 100, p.Cy / 100),
                        new SizeF((float)(2 * p.Rx / 100 * width), (float)(2 * p.Ry / 100 * height))))];
            }
            else
            {
                PointF[] points = layout.Tail == "left"
                    ? [P(.01,.01),P(.99,.01),P(.99,.84),P(.32,.84),P(.16,.98),P(.20,.84),P(.01,.84)]
                    : [P(.01,.01),P(.99,.01),P(.99,.84),P(.80,.84),P(.84,.98),P(.68,.84),P(.01,.84)];
                shapes = [new Polygon(new LinearLineSegment(points))];
            }
            foreach (var shape in shapes)
                sheet.Mutate(x => x.Fill(fill, shape).Draw(ink, stroke, shape));
        }
        var (insetLeft, insetTop, insetBottom) = cloud ? (.19f, .17f, .35f) : bubble ? (.08f, .08f, .24f) : (.08f, .08f, .08f);
        var insetX = width * insetLeft;
        var insetY = height * insetTop;
        var availableWidth = width - 2 * insetX;
        var availableHeight = height * (1 - insetTop - insetBottom);
        var family = TextFonts.Family(fontId, assetRoot);
        var size = width * .075f;
        RichTextOptions Options(float px) => new(family.CreateFont(px))
        {
            WrappingLength = availableWidth, TextAlignment = TextAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        var options = Options(size);
        var bounds = TextMeasurer.MeasureBounds(text, options);
        while (size > 1 && (bounds.Width > availableWidth || bounds.Height > availableHeight))
        {
            size *= .9f; options = Options(size); bounds = TextMeasurer.MeasureBounds(text, options);
        }
        options.Origin = new PointF(left + width / 2, top + insetY + (availableHeight - bounds.Height) / 2 - bounds.Y);
        if (!bubble)
        {
            var origin = options.Origin;
            options.Origin = new PointF(origin.X, origin.Y + Math.Max(1, size * .04f));
            sheet.Mutate(x => x.DrawText(options, text, Color.Black));
            options.Origin = origin;
        }
        sheet.Mutate(x => x.DrawText(options, text, bubble ? Color.FromRgb(23,23,23) : Color.White));
    }

    public const int CloudScallops = 11;

    // Same numbers as cloudOutline in packages/contracts/src/photoText.ts, in a
    // 0..100 box stretched to the bubble: a scalloped ellipse and two puffs.
    public static (PointF[] Body, (double Cx, double Cy, double Rx, double Ry)[] Puffs) CloudOutline(string tail)
    {
        const int samples = 132;
        var body = new PointF[samples];
        for (var i = 0; i < samples; i++)
        {
            var a = i / (double)samples * 2 * Math.PI;
            var r = .86 + .14 * Math.Sqrt(Math.Abs(Math.Sin(CloudScallops * a / 2)));
            body[i] = new PointF((float)(50 + 49 * r * Math.Cos(a)), (float)(41 + 40 * r * Math.Sin(a)));
        }
        double Side(double x) => tail == "left" ? x : 100 - x;
        return (body, [(Side(26), 88, 6, 4.5), (Side(16), 96, 3.5, 2.8)]);
    }
}
