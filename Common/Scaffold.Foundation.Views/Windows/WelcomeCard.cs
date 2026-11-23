using System.Globalization;
using System.Numerics;
using Avalonia;
using Avalonia.Media;
using Avalonia.Styling;

namespace Scaffold.Foundation.Views.Windows;

public enum WelcomeCardKind { Project, Team, Sync, Workflow, Chart }

public sealed class WelcomeCard : WelcomeSpinner {
    public WelcomeCardKind Kind { get; set; }
    private readonly Dictionary<(string, double), FormattedText> labels = new();
    public WelcomeCard() => ActualThemeVariantChanged += (_, _) => { labels.Clear(); InvalidateVisual(); };

    private const double Focal = 370;
    private const double HalfDepth = 3.5;
    private Point[]? perimeter;
    private Size perimeterSize;

    private Geometry SideWall(Matrix4x4 pose) {
        if (perimeter is null || perimeterSize != Bounds.Size) {
            perimeterSize = Bounds.Size;
            const int steps = 8;
            perimeter = new Point[4*(steps+1)];
            for (var corner = 0; corner < 4; corner++) {
                var center = new Point(corner is 0 or 3 ? Width-9 : 9, corner < 2 ? Height-9 : 9);
                for (var step = 0; step <= steps; step++) {
                    var angle = (corner + (double)step/steps)*Math.PI/2;
                    perimeter[corner*(steps+1)+step] = center + new Avalonia.Vector(9*Math.Cos(angle),9*Math.Sin(angle));
                }
            }
        }
        var eye = new Point(Width/2 - Focal*pose.M13, Height/2 - Focal*pose.M23);
        var front = Projection(pose,-HalfDepth);
        var rear = Projection(pose,HalfDepth);
        var wall = new StreamGeometry();
        using var path = wall.Open();
        for (var index = 0; index < perimeter.Length; index++) {
            var start = perimeter[index]; var end = perimeter[(index+1)%perimeter.Length];
            var edge = end-start; var sight = eye-start;
            if (edge.Y*sight.X-edge.X*sight.Y <= 0) continue;
            path.BeginFigure(front.Transform(start),true);
            path.LineTo(front.Transform(end)); path.LineTo(rear.Transform(end)); path.LineTo(rear.Transform(start));
            path.EndFigure(true);
        }
        return wall;
    }

    private Matrix Projection(Matrix4x4 pose, double depth) {
        var perspective = new Matrix(pose.M11, pose.M12, pose.M13/Focal,
            pose.M21, pose.M22, pose.M23/Focal, depth*pose.M31, depth*pose.M32, 1 + depth*pose.M33/Focal);
        return Matrix.CreateTranslation(-Width/2,-Height/2) * perspective * Matrix.CreateTranslation(Width/2,Height/2);
    }
    private Matrix4x4 Pose => Matrix4x4.CreateRotationY(.22f + Yaw) * Matrix4x4.CreateRotationX(.16f + Pitch) * Matrix4x4.CreateRotationZ(.085f);
    protected override bool OverModel(Point point) => new Rect(Bounds.Size).Contains(point);

    public override void Render(DrawingContext context) {
        var dark = ActualThemeVariant == ThemeVariant.Dark;
        SolidColorBrush Ink(string day, string night) => new(Color.Parse(dark ? night : day));
        var pose = Pose;
        var back = pose.M33 < 0;
        var pane = new Rect(Bounds.Size);
        Color Tint(string day, string night) => Color.Parse(dark ? night : day);
        LinearGradientBrush Finish(Color top, Color middle, Color bottom) => new() {
            StartPoint = new RelativePoint(.14 + .17 * pose.M31, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(.83, 1, RelativeUnit.Relative),
            GradientStops = [new(top,0),new(middle,.48),new(bottom,1)]
        };
        var glass = Finish(Tint("#F7FFFFFF","#E35C6986"),Tint("#BCEEF4FC","#C32A344E"),Tint("#CADAE4F4","#D11B253E"));
        var bevel = Finish(Tint("#F9FFFFFF","#D9C2CDFA"),Tint("#D7A9C0DE","#B46C799E"),Tint("#D599A6CC","#C04C5177"));
        var border = new Pen(bevel, 1.4);
        var accent = Ink("#508ACF", "#76C9EB");
        var side = Finish(Tint("#BACDE9","#91A8D7"),Tint("#8D9BC4","#515D87"),Tint("#B4A6CE","#8076A8"));
        var wall = SideWall(pose);
        if (!back) {
            using (context.PushTransform(Projection(pose,HalfDepth)))
                context.DrawRectangle(Ink("#55A8B9D5","#55646B92"), border, pane, 9, 9);
            context.DrawGeometry(side,null,wall);
        }
        using (context.PushTransform(Projection(pose,-HalfDepth))) {
            context.DrawRectangle(glass, border, pane, 9, 9);
            context.DrawRectangle(null,new Pen(Ink("#90FFFFFF","#345F82AD"),.75),pane.Deflate(1.5),7.5,7.5);
            using var transmission = context.PushOpacity(back ? .76 : 1);
            if (Kind == WelcomeCardKind.Chart) {
                context.DrawRectangle(Ink("#AADCE6F3", "#AA151D31"), null, pane.Deflate(6), 5, 5);
                string[] palette = dark ? ["#516574", "#5F7687", "#6D8798", "#829EAF", "#98B3C2", "#ADD0E0"] : ["#B5C5CE", "#A3B6C2", "#8FA8B8", "#7695A7", "#628498", "#467188"];
                var previous = new Point(10,Height-26);
                for (var index = 0; index < palette.Length; index++) {
                    var left = 13 + index*(Width-25)/6; var top = 18 + index*index*1.25;
                    context.DrawRectangle(new SolidColorBrush(Color.Parse(palette[index])),null,new Rect(left,Height-top,7,top-11));
                    var next = new Point(left+4,Height-top-(index%2 == 0 ? 12 : 19));
                    context.DrawLine(new Pen(accent,1.1),previous,next); context.DrawEllipse(accent,null,next,1.4,1.4); previous = next;
                }
            } else {
                void Label(string text, double size, Point at) {
                    if (!labels.TryGetValue((text,size),out var label)) labels[(text,size)] = label = new FormattedText(text,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,Typeface.Default,size,Ink("#52627C","#DFE5FF"));
                    context.DrawText(label,at);
                }
                if (Kind == WelcomeCardKind.Project) {
                    Label("Sprint progress",10,new Point(11,8));
                    Label("12 / 16 tasks",8,new Point(11,28));
                    context.DrawRectangle(Ink("#CDD9EA","#45536E"),null,new Rect(11,46,Width-22,5),2.5,2.5);
                    context.DrawRectangle(accent,null,new Rect(11,46,(Width-22)*.75,5),2.5,2.5);
                } else if (Kind == WelcomeCardKind.Team) {
                    Label("Team online",10,new Point(11,6));
                    var members = new[] { accent, Ink("#8977C9","#A392E8"),Ink("#489788","#73C3AE") };
                    for (var index = 0; index < members.Length; index++) {
                        var center = new Point(17+index*13,33);
                        context.DrawEllipse(members[index],new Pen(Ink("#EBF2FF","#404D66"),1),center,8,8);
                        var silhouette = Ink("#EFFFFFFF","#EF253047");
                        context.DrawEllipse(silhouette,null,new Point(center.X,31),2,2);
                        context.DrawEllipse(silhouette,null,new Point(center.X,36),3.5,1.7);
                    }
                    Label("+2",8,new Point(58,27));
                } else if (Kind == WelcomeCardKind.Sync) {
                    Label("Cloud sync",10,new Point(11,8));
                    var ready = Ink("#348578","#6FCDB8");
                    context.DrawEllipse(ready,null,new Point(20,39),8,8);
                    var check = new Pen(Brushes.White,1.4);
                    context.DrawLine(check,new Point(16,39),new Point(19,42));
                    context.DrawLine(check,new Point(19,42),new Point(24,36));
                    Label("Up to date",8,new Point(34,33));
                } else {
                    context.DrawEllipse(Ink("#8173D9","#BB82FF"),null,new Point(15,16),4,4);
                    Label("Workflow",9,new Point(25,10));
                    for (var index = 0; index < 3; index++) {
                        var row = 30 + index*12;
                        context.DrawEllipse(Ink("#ACC1D6","#7794B7"),null,new Point(15,row),2.4,2.4);
                        Label(index switch { 0 => "Projects", 1 => "Reviews", _ => "Approvals" },7.5,new Point(23,row-5));
                    }
                }
            }
        }
        if (back) {
            context.DrawGeometry(side,null,wall);
            using (context.PushTransform(Projection(pose,HalfDepth)))
                context.DrawRectangle(Ink("#28D9E6FF","#263F5076"),border,pane,9,9);
        }
    }
}
