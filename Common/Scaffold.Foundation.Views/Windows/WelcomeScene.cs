using System.Numerics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;

namespace Scaffold.Foundation.Views.Windows;

public sealed partial class WelcomeScene : Control {
    public WelcomeScene() => ActualThemeVariantChanged += (_, _) => InvalidateVisual();

    private static Point Project(Vector3 point) => new(346 + point.X + point.Z * .56, 326 - point.Y + point.X * .12 - point.Z * .42);


    private static StreamGeometry Outline(IEnumerable<Vector3> points) {
        var geometry = new StreamGeometry();
        using var path = geometry.Open();
        using var vertices = points.GetEnumerator();
        if (!vertices.MoveNext()) return geometry;
        path.BeginFigure(Project(vertices.Current), true);
        while (vertices.MoveNext()) path.LineTo(Project(vertices.Current));
        path.EndFigure(true);
        return geometry;
    }

    private static Vector2[] Rounded(float halfWidth, float halfHeight, float radius) {
        var points = new List<Vector2>(36);
        for (var corner = 0; corner < 4; corner++) {
            var center = new Vector2(corner is 0 or 3 ? halfWidth - radius : radius - halfWidth,
                corner < 2 ? halfHeight - radius : radius - halfHeight);
            for (var step = 0; step <= 8; step++) {
                var angle = (corner + step / 8f) * MathF.PI / 2;
                points.Add(center + radius * new Vector2(MathF.Cos(angle), MathF.Sin(angle)));
            }
        }
        return points.ToArray();
    }

    public override void Render(DrawingContext context) {
        base.Render(context);
        var dark = ActualThemeVariant == ThemeVariant.Dark;
        Color Tint(string light, string night) => Color.Parse(dark ? night : light);
        var rim = new SolidColorBrush(Tint("#C8D3E7", "#606C99"));
        var cyan = new SolidColorBrush(Tint("#518BCF", "#70DFFF"));
        var violet = new SolidColorBrush(Tint("#8173D9", "#BB82FF"));
        var quiet = new SolidColorBrush(Tint("#ACC1D6", "#607DAE"));
        LinearGradientBrush Material(Color top, Color middle, Color bottom) => new() {
            StartPoint = new RelativePoint(.23, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(.76, 1, RelativeUnit.Relative),
            GradientStops = [new(top, 0), new(middle, .52), new(bottom, 1)]
        };
        var face = Material(Tint("#FFFFFF", "#47547B"), Tint("#E7EDF6", "#17243B"), Tint("#C4CFE2", "#354666"));
        var edge = Material(Tint("#E4DAFA", "#DE9AFF"), Tint("#B5BDE5", "#827BDE"), Tint("#91ADD2", "#354A8E"));
        void Line(Vector3 start, Vector3 end, IBrush brush, double width) => context.DrawLine(new Pen(brush, width), Project(start), Project(end));
        void Dot(Vector3 at, IBrush brush, double size) => context.DrawEllipse(brush, null, Project(at), size, size);
        void Halo(Point center, double width, double height, Color color) {
            var brush = new RadialGradientBrush { GradientStops = [new(color, 0), new(Color.FromArgb((byte)(color.A / 3), color.R, color.G, color.B), .58), new(Color.FromArgb(0, color.R, color.G, color.B), 1)] };
            context.DrawEllipse(brush, null, center, width, height);
        }
        Halo(new Point(365, 340), 225, 77, Tint("#70384983", "#9F020616"));
        void Extrude(Vector3[] front, Vector3 offset, IBrush surface, IBrush side, IBrush outline) {
            var back = front.Select(point => point + offset).ToArray();
            var all = new StreamGeometry();
            using (var sides = all.Open()) {
                for (var index = 0; index < front.Length; index++) {
                    var next = (index + 1) % front.Length;
                    var a = Project(front[index]); var b = Project(front[next]); var c = Project(back[next]);
                    if ((b.X - a.X) * (c.Y - b.Y) - (b.Y - a.Y) * (c.X - b.X) <= 0) continue;
                    sides.BeginFigure(a, true); sides.LineTo(b); sides.LineTo(c); sides.LineTo(Project(back[index])); sides.EndFigure(true);
                }
            }
            context.DrawGeometry(side, new Pen(outline, 1), Outline(back));
            context.DrawGeometry(side, null, all);
            context.DrawGeometry(surface, new Pen(outline, 1.6), Outline(front));
        }
        void Deck(float width, float depth, float height, float thickness, IBrush surface, IBrush side) {
            var vertices = Rounded(width, depth, 43).Select(point => new Vector3(point.X, height, point.Y)).ToArray();
            Extrude(vertices, new(0, -thickness, 0), surface, side, rim);
        }
        using (context.PushOpacity(.26)) {
            for (var index = -3; index <= 3; index++) {
                Line(new(index * 70, -27, -165), new(index * 70, -27, 180), quiet, .7);
                Line(new(-220, -27, index * 55), new(220, -27, index * 55), quiet, .7);
            }
        }
        void Link(Vector3 start, Vector3 elbow, Vector3 end) {
            var first = Project(start); var bend = Project(elbow); var last = Project(end);
            var wire = new StreamGeometry();
            using (var path = wire.Open()) {
                path.BeginFigure(first, false); path.CubicBezierTo(bend, bend, last); path.EndFigure(false);
            }
            context.DrawGeometry(null, new Pen(quiet, 1.2), wire);
            var direction = new Avalonia.Vector(last.X - bend.X, last.Y - bend.Y);
            direction /= Math.Max(1, direction.Length);
            var across = new Avalonia.Vector(-direction.Y, direction.X);
            var arrow = new StreamGeometry();
            using (var path = arrow.Open()) {
                path.BeginFigure(last, true); path.LineTo(last - direction * 9 + across * 3.6); path.LineTo(last - direction * 9 - across * 3.6); path.EndFigure(true);
            }
            context.DrawGeometry(quiet, null, arrow); Dot(start, quiet, 1.8);
        }
        var plinth = Material(Tint("#FFFFFF", "#616680"), Tint("#E3E8F2", "#353A54"), Tint("#BAC7DD", "#1B2031"));
        var wall = Material(Tint("#DCE2EB", "#292D42"), Tint("#BDC9DB", "#171C32"), Tint("#EFF4FC", "#32394F"));
        Deck(165, 120, -4, 27, plinth, wall);
        var strip = new LinearGradientBrush {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(1, .18, RelativeUnit.Relative),
            GradientStops = [new(Tint("#C3C9DB", "#303954"), 0), new(Tint("#D2B5F4", "#C480E6"), .23), new(Tint("#BCC7DE", "#28324E"), .53), new(Tint("#A8D5E7", "#60BFDE"), .85), new(Tint("#BABED8", "#504578"), 1)]
        };
        Deck(146, 103, 4, 3, wall, strip);
        Deck(135, 95, 17, 11, plinth, wall);
        Deck(119, 77, 18, 1, face, edge);
        Link(new(-135, 17, 40), new(-165, 17, 40), new(-165, 149, 40));
        Link(new(135, 17, 32), new(199, 17, 32), new(199, 152, 32));
        Halo(Project(new(8, 22, -15)), 126, 24, Tint("#A2586B98", "#F0060E21"));
        Link(new(-108, 8, -76), new(-167, 8, -76), new(-167, 8, -125));
        Link(new(111, 3, -70), new(208, 3, -70), new(208, 3, -122));
    }
}
