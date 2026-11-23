using Avalonia;
using Avalonia.Input;
using Avalonia.Controls;
using System.Diagnostics;
using System.Numerics;

namespace Scaffold.Foundation.Views.Windows;

public abstract class WelcomeSpinner : Control {
    private IPointer? dragPointer;
    private Point lastPointer;
    protected float Yaw { get; private set; }
    protected float Pitch { get; private set; }
    private Vector2 velocity;
    private long lastMove, lastFrame;
    private bool pending;
    private static readonly Cursor Hand = new(StandardCursorType.Hand);

    protected abstract bool OverModel(Point point);
    protected virtual float SpinDamping => 3.4f;
    protected virtual bool LimitPitch => true;
    protected virtual float ReleaseMomentum(double idleSeconds) => idleSeconds < .14 ? 1 : 0;
    private void Rotate(Vector2 delta) {
        Yaw = MathF.IEEERemainder(Yaw + delta.X, MathF.Tau);
        Pitch = LimitPitch ? Math.Clamp(Pitch + delta.Y, -1.05f, 1.05f) : MathF.IEEERemainder(Pitch + delta.Y, MathF.Tau);
        InvalidateVisual();
    }
    private void Schedule() {
        if (pending || TopLevel.GetTopLevel(this) is not { } root) return;
        pending = true;
        root.RequestAnimationFrame(_ => {
            pending = false;
            if (dragPointer != null || velocity == Vector2.Zero || !IsEffectivelyVisible) { velocity = default; return; }
            var now = Stopwatch.GetTimestamp();
            var dt = (float)Stopwatch.GetElapsedTime(lastFrame,now).TotalSeconds;
            lastFrame = now;
            var damping = SpinDamping;
            var decay = MathF.Exp(-damping*dt);
            Rotate(velocity*((1-decay)/damping));
            velocity *= decay;
            if (LimitPitch && Math.Abs(Pitch) >= 1.05f && Math.Sign(Pitch) == Math.Sign(velocity.Y)) velocity.Y = 0;
            if (velocity.LengthSquared() < .001f) velocity = default; else Schedule();
        });
    }
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs args) {
        velocity = default;
        dragPointer?.Capture(null);
        base.OnDetachedFromVisualTree(args);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs args) {
        base.OnPointerPressed(args);
        var point = args.GetPosition(this);
        if (dragPointer != null || !args.GetCurrentPoint(this).Properties.IsLeftButtonPressed || !OverModel(point)) return;
        args.Handled = true;
        velocity = default;
        lastMove = Stopwatch.GetTimestamp();
        if (args.ClickCount == 2) {
            Yaw = Pitch = 0;
            InvalidateVisual();
            return;
        }
        lastPointer = point;
        dragPointer = args.Pointer;
        dragPointer.Capture(this);
        Cursor = Hand;
    }

    protected override void OnPointerMoved(PointerEventArgs args) {
        base.OnPointerMoved(args);
        var point = args.GetPosition(this);
        if (dragPointer is null) {
            Cursor = OverModel(point) ? Hand : null;
            return;
        }
        if (dragPointer != args.Pointer) return;
        var delta = point - lastPointer;
        var now = Stopwatch.GetTimestamp();
        var dt = Math.Max(1f/240,(float)Stopwatch.GetElapsedTime(lastMove,now).TotalSeconds);
        var angle = new Vector2(-(float)delta.X*.011f,(float)delta.Y*.009f);
        velocity = Vector2.Lerp(velocity,Vector2.Clamp(angle/dt,new(-7),new(7)),1-MathF.Exp(-dt*35));
        lastMove = now;
        Rotate(angle);
        lastPointer = point;
        args.Handled = true;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs args) {
        base.OnPointerReleased(args);
        if (dragPointer != args.Pointer) return;
        var releaseVelocity = velocity * ReleaseMomentum(Stopwatch.GetElapsedTime(lastMove).TotalSeconds);
        args.Pointer.Capture(null);
        velocity = releaseVelocity;
        lastFrame = Stopwatch.GetTimestamp();
        if (velocity.LengthSquared() > .001f) Schedule();
        args.Handled = true;
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs args) {
        base.OnPointerCaptureLost(args);
        if (dragPointer != args.Pointer) return;
        dragPointer = null;
        velocity = default;
        Cursor = null;
    }
}
