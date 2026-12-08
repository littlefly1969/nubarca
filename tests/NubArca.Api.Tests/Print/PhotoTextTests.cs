using NubArca.Api.Print;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace NubArca.Api.Tests.Print;

public sealed class PhotoTextTests
{
    [Theory]
    [InlineData(double.NaN, .5, .65, .35)]
    [InlineData(.5, double.PositiveInfinity, .65, .35)]
    [InlineData(.5, .5, .19, .35)]
    [InlineData(.5, .5, .65, .81)]
    public void Invalid_numbers_are_refused(double x, double y, double width, double height) =>
        Assert.False(new PhotoTextLayout("bubble", x, y, width, height).IsValid());

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(.5, .5)]
    public void Drawing_is_confined_to_the_requested_photo_box(double x, double y)
    {
        var red = new Rgba32(200, 30, 30);
        using var sheet = new Image<Rgba32>(500, 400, red);
        var frame = new Rectangle(50, 40, 400, 320);
        var layout = new PhotoTextLayout("bubble", x, y, .5, .5);
        PhotoTextRenderer.Draw(sheet, frame, "Auguri!", layout);
        var left = 50 + x * 200; var top = 40 + y * 160;
        var changed = 0;
        for (var row = 0; row < sheet.Height; row++)
            for (var col = 0; col < sheet.Width; col++)
            {
                if (sheet[col,row] == red) continue;
                changed++;
                Assert.InRange(col, (int)left, (int)left + 200);
                Assert.InRange(row, (int)top, (int)top + 160);
            }
        Assert.True(changed > 1000);
    }

    [Theory]
    [InlineData("star", 1)]
    [InlineData("cloud", -.01)]
    [InlineData("cloud", 1.01)]
    [InlineData("cloud", double.NaN)]
    public void Invalid_bubble_shape_or_opacity_is_refused(string shape, double opacity) =>
        Assert.False(new PhotoTextLayout("bubble", Shape: shape, Opacity: opacity).IsValid());

    [Fact]
    public void Stored_layouts_without_shape_keep_the_opaque_rectangle()
    {
        var layout = System.Text.Json.JsonSerializer.Deserialize<PhotoTextLayout>(
            """{"Mode":"bubble","X":0.5,"Y":0.5,"Width":0.65,"Height":0.35,"Tail":"left"}""")!;
        Assert.Equal("rect", layout.Shape);
        Assert.Equal(1, layout.Opacity);
        Assert.True(layout.IsValid());
        var web = System.Text.Json.JsonSerializer.Deserialize<PhotoTextLayout>(
            """{"mode":"bubble","x":0.5,"y":0.5,"width":0.65,"height":0.35,"tail":"right","shape":"cloud","opacity":0.4}""",
            new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web))!;
        Assert.Equal("cloud", web.Shape);
        Assert.Equal(.4, web.Opacity);
    }

    [Theory]
    [InlineData("left")]
    [InlineData("right")]
    public void Cloud_bubble_stays_in_its_box_and_leaves_the_corners_untouched(string tail)
    {
        var red = new Rgba32(200, 30, 30);
        using var sheet = new Image<Rgba32>(400, 300, red);
        var layout = new PhotoTextLayout("bubble", .5, .5, .5, .5, tail, "cloud");
        PhotoTextRenderer.Draw(sheet, new Rectangle(0, 0, 400, 300), "Auguri!", layout);
        // Box: 100..300 x 75..225. The cloud is round, so the box corners stay photo.
        Assert.Equal(red, sheet[102, 77]);
        Assert.Equal(red, sheet[297, 77]);
        Assert.Equal(new Rgba32(255, 255, 255), sheet[130, 137]); // inside the body, outside the words
        for (var row = 0; row < 300; row++)
            for (var col = 0; col < 400; col++)
                if (sheet[col, row] != red)
                {
                    Assert.InRange(col, 100, 300);
                    Assert.InRange(row, 75, 225);
                }
        // The trailing puffs sit on the tail side.
        var puffX = tail == "left" ? 100 + 0.26 * 200 : 100 + 0.74 * 200;
        Assert.NotEqual(red, sheet[(int)puffX, (int)(75 + .88 * 150)]);
    }

    [Fact]
    public void Bubble_transparency_lets_the_photo_show_through_the_fill()
    {
        var red = new Rgba32(200, 30, 30);
        Rgba32 Fill(double opacity)
        {
            using var sheet = new Image<Rgba32>(400, 300, red);
            PhotoTextRenderer.Draw(sheet, new Rectangle(0, 0, 400, 300), "Auguri!",
                new PhotoTextLayout("bubble", .5, .5, .5, .5, Opacity: opacity));
            return sheet[106, 80]; // inside the rectangle, away from words and outline
        }
        Assert.Equal(new Rgba32(255, 255, 255), Fill(1));
        Assert.Equal(red, Fill(0));
        var half = Fill(.5);
        Assert.InRange(half.R, 220, 235);
        Assert.InRange(half.G, 135, 150);
    }
}
