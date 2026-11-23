using System.Numerics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using Avalonia.Styling;
using SkiaSharp;

namespace Scaffold.Foundation.Views.Windows;

public sealed class WelcomeCloud : WelcomeSpinner {
    protected override float SpinDamping => 1.35f;
    protected override bool LimitPitch => false;
    protected override float ReleaseMomentum(double idleSeconds) {
        var pause = (float)Math.Clamp((idleSeconds - .045) / .18, 0, 1);
        return 1 - pause * pause * (3 - 2 * pause);
    }
    public WelcomeCloud() => ActualThemeVariantChanged += (_, _) => InvalidateVisual();
    public override void Render(DrawingContext context) => context.Custom(new CloudFrame(Yaw, Pitch, ActualThemeVariant == ThemeVariant.Dark));
    protected override bool OverModel(Point point) => new CloudFrame(Yaw, Pitch, false).HitTest(point);

    private sealed class CloudFrame(float yaw, float pitch, bool dark) : ICustomDrawOperation {
        public Rect Bounds => new(157, 27, 377, 353);
        private readonly Matrix4x4 pose = Matrix4x4.CreateRotationY(.58f + yaw) * Matrix4x4.CreateRotationX(.36f + pitch) * Matrix4x4.CreateRotationZ(-.035f);
        private const float HalfDepth = 29;
        private const int Samples = 96;
        private readonly record struct Curve(Vector2 Start, Vector2 First, Vector2 Second, Vector2 End) {
            public Vector2 Tangent(float time) => (1-time)*(1-time)*(First-Start) + 2*(1-time)*time*(Second-First) + time*time*(End-Second);
            public Vector2 At(float time) => Vector2.Lerp(Vector2.Lerp(Vector2.Lerp(Start,First,time),Vector2.Lerp(First,Second,time),time),
                Vector2.Lerp(Vector2.Lerp(First,Second,time),Vector2.Lerp(Second,End,time),time),time);
        }
        private static readonly Curve[] Curves = [
            new(new(-105,75),new(-173,75),new(-175,-16),new(-107,-18)),
            new(new(-107,-18),new(-99,-36),new(-84,-46),new(-65,-43)),
            new(new(-65,-43),new(-28,-132),new(82,-122),new(99,-27)),
            new(new(99,-27),new(171,-24),new(176,74),new(110,75)),
            new(new(110,75),new(55,77),new(-55,75),new(-105,75))
        ];
        private static readonly SKPath Profile = CreateProfile();
        private static readonly SKPoint[] Contour = Sample();
        private static readonly Lazy<SKPicture> Night = new(() => Face(true, true)), Day = new(() => Face(false, true)),
            NightBack = new(() => Face(true, false)), DayBack = new(() => Face(false, false));

        private static SKPath CreateProfile() {
            var path = new SKPath();
            path.MoveTo(Curves[0].Start.X, Curves[0].Start.Y);
            foreach (var curve in Curves) path.CubicTo(curve.First.X,curve.First.Y,curve.Second.X,curve.Second.Y,curve.End.X,curve.End.Y);
            path.Close();
            return path;
        }

        private static SKPoint[] Sample() {
            using var measure = new SKPathMeasure(Profile, true);
            return Enumerable.Range(0, Samples).Select(index => measure.GetPosition(measure.Length * index / Samples)).ToArray();
        }

        private static SKPicture Face(bool dark, bool badge) {
            using var recorder = new SKPictureRecorder();
            var canvas = recorder.BeginRecording(new SKRect(-180,-140,180,100));
            using var paint = new SKPaint { IsAntialias = true };
            SKColor Ink(string night, string day) => SKColor.Parse(dark ? night : day);
            using var glass = SKShader.CreateLinearGradient(new(-42,-106), new(12,82),
                [Ink("#46536C","#FFFFFF"), Ink("#252C43","#EBF2FC"), Ink("#182038","#CEDBED"), Ink("#415078","#B7C7E6")], [0,.38f,.73f,1], SKShaderTileMode.Clamp);
            paint.Shader = glass; canvas.DrawPath(Profile, paint);
            canvas.Save(); canvas.ClipPath(Profile, antialias:true);
            using var reflection = SKShader.CreateLinearGradient(new(-36,32),new(-32,81),
                [SKColors.Transparent,Ink("#565E75BB","#90FFFFFF"),SKColors.Transparent], [0,.55f,1],SKShaderTileMode.Clamp);
            paint.Shader = reflection; canvas.DrawRect(new SKRect(-175,-120,175,82),paint);
            canvas.Save(); canvas.Translate(-78,62); canvas.RotateDegrees(-19); canvas.Scale(1,.15f);
            using var glint = SKShader.CreateRadialGradient(default,96,[Ink("#705D84B9","#A0FFFFFF"),SKColors.Transparent],null,SKShaderTileMode.Clamp);
            paint.Shader = glint; canvas.DrawCircle(0,0,96,paint); canvas.Restore(); canvas.Restore();
            using var rim = SKShader.CreateLinearGradient(new(-110,65),new(93,-54),
                [Ink("#ABEBFF","#88B5DC"),Ink("#99B8FF","#FCFFFF"),Ink("#5D5B94","#AB9DCB")],null,SKShaderTileMode.Clamp);
            paint.Shader = rim; paint.Style = SKPaintStyle.Stroke; paint.StrokeWidth = 1.9f; canvas.DrawPath(Profile,paint);
            if (badge) {
                canvas.Translate(3,4);
                paint.Style = SKPaintStyle.Fill;
                using var glow = SKShader.CreateRadialGradient(new(0,0),55,[Ink("#AA8477FC","#888C78E0"),SKColors.Transparent],null,SKShaderTileMode.Clamp);
                paint.Shader = glow; canvas.DrawCircle(0,0,55,paint); paint.Shader = null;
                for (var index = 0; index < 8; index++) {
                    canvas.Save(); canvas.RotateDegrees(index*45);
                    paint.Color = index is 1 or 3 ? Ink("#D4DFCE","#84ADA7") : index is 2 or 4 ? Ink("#98BCFF","#719FDD") : Ink("#9387F2","#8F83CE");
                    canvas.DrawRoundRect(new SKRect(-7,-41,7,-28),4,4,paint); canvas.Restore();
                }
                paint.Color = Ink("#8983DF","#9888CB"); canvas.DrawCircle(0,0,23,paint);
                paint.Color = Ink("#8FCFFF","#819DC5"); canvas.DrawCircle(0,0,18,paint);
                paint.Color = Ink("#E6E4FF","#FFFFFF"); canvas.DrawCircle(0,0,15,paint);
                paint.Color = Ink("#39375A","#B1BCDC"); canvas.DrawCircle(0,0,12.5f,paint);
            }
            return recorder.EndRecording();
        }

        private SKPoint Project(SKPoint point, float depth) => new(346 + point.X*pose.M11 + point.Y*pose.M21 + depth*pose.M31,
            203 + point.X*pose.M12 + point.Y*pose.M22 + depth*pose.M32);

        public bool HitTest(Point point) {
            if (!Bounds.Contains(point)) return false;
            bool Contains(float depth) {
                var inside = false;
                var previous = Project(Contour[^1],depth);
                foreach (var vertex in Contour) {
                    var current = Project(vertex,depth);
                    if ((current.Y > point.Y) != (previous.Y > point.Y) && point.X < (previous.X-current.X)*(point.Y-current.Y)/(previous.Y-current.Y)+current.X) inside = !inside;
                    previous = current;
                }
                return inside;
            }
            for (int slice = -4; slice <= 4; slice++) if (Contains(slice * HalfDepth / 4)) return true;
            return false;
        }

        public void Render(ImmediateDrawingContext context) {
            var feature = context.TryGetFeature<ISkiaSharpApiLeaseFeature>();
            if (feature is null) return;
            using var lease = feature.Lease();
            var canvas = lease.SkCanvas;
            bool front = pose.M33 >= 0;
            void Cap(float depth, bool hasBadge) {
                var origin = Project(default, depth);
                var transform = new SKMatrix(pose.M11,pose.M21,origin.X,pose.M12,pose.M22,origin.Y,0,0,1);
                canvas.Save(); canvas.Concat(in transform);
                canvas.DrawPicture((dark ? hasBadge ? Night : NightBack : hasBadge ? Day : DayBack).Value); canvas.Restore();
            }
            DrawWall(canvas);
            Cap(front ? -HalfDepth : HalfDepth,front);
        }

        private void DrawWall(SKCanvas canvas) {
            float Facing(Vector2 tangent) => tangent.Y * pose.M13 - tangent.X * pose.M23;
            SKPoint Map(Vector2 point, float depth) => Project(new(point.X,point.Y),depth);
            using var wall = new SKPath();
            Span<float> cuts = stackalloc float[4];
            foreach (var curve in Curves) {
                var start = Facing(curve.First-curve.Start);
                var middle = Facing(curve.Second-curve.First);
                var end = Facing(curve.End-curve.Second);
                var quadratic = start-2*middle+end;
                var linear = 2*(middle-start);
                cuts[0] = 0; cuts[1] = 1;
                var count = 2;
                if (Math.Abs(quadratic) < .00001f) {
                    if (Math.Abs(linear) > .00001f) cuts[count++] = -start/linear;
                } else if (linear*linear-4*quadratic*start is var discriminant && discriminant > 0) {
                    var root = MathF.Sqrt(discriminant);
                    cuts[count++] = (-linear-root)/(2*quadratic);
                    cuts[count++] = (-linear+root)/(2*quadratic);
                }
                cuts[..count].Sort();
                for (var index = 1; index < count; index++) {
                    var from = cuts[index-1]; var to = cuts[index];
                    if (from < 0 || to > 1 || to <= from || Facing(curve.Tangent((from+to)/2)) >= 0) continue;
                    var first = curve.At(from); var last = curve.At(to);
                    var control1 = first + (to-from)*curve.Tangent(from);
                    var control2 = last - (to-from)*curve.Tangent(to);
                    wall.MoveTo(Map(first,-HalfDepth));
                    wall.CubicTo(Map(control1,-HalfDepth),Map(control2,-HalfDepth),Map(last,-HalfDepth));
                    wall.LineTo(Map(last,HalfDepth));
                    wall.CubicTo(Map(control2,HalfDepth),Map(control1,HalfDepth),Map(first,HalfDepth));
                    wall.Close();
                }
            }
            if (wall.IsEmpty) return;
            var bounds = wall.TightBounds;
            using var material = SKShader.CreateLinearGradient(new(bounds.Left,bounds.Top),new(bounds.Right,bounds.MidY),
                dark ? [new(95,150,242),new(89,84,160),new(166,133,239),new(246,160,245)] :
                    [new(178,206,242),new(161,161,200),new(199,185,239),new(233,202,244)], [0,.35f,.7f,1],SKShaderTileMode.Clamp);
            using var paint = new SKPaint { IsAntialias = true, Shader = material };
            canvas.DrawPath(wall,paint);
        }
        public bool Equals(ICustomDrawOperation? other) => ReferenceEquals(this,other);
        public void Dispose() { }
    }
}
