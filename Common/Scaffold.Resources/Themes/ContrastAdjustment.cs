using Avalonia.Media;

namespace Scaffold.Resources.Themes;

public enum ContrastScope { All, Primary, Secondary }

public sealed record ContrastAdjustment(bool Enabled = false, double Ratio = 4.5, ContrastScope Scope = ContrastScope.All) {
    public ContrastAdjustment Normalize() => this with {
        Ratio = double.IsFinite(Ratio) ? Math.Clamp(Math.Round(Ratio, 1), 1, 21) : 4.5,
        Scope = Enum.IsDefined(Scope) ? Scope : ContrastScope.All
    };

    public static double Measure(Color first, Color second) {
        static double Linear(byte channel) {
            var value = channel / 255d;
            return value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
        }
        static double Luminance(Color color) => 0.2126 * Linear(color.R) + 0.7152 * Linear(color.G) + 0.0722 * Linear(color.B);
        var left = Luminance(first) + 0.05;
        var right = Luminance(second) + 0.05;
        return Math.Max(left, right) / Math.Min(left, right);
    }

    internal void Apply(Dictionary<string, Color> colors) {
        if (!Enabled) return;
        foreach (var role in colors.Keys.ToArray()) {
            if (Scope != ContrastScope.All && !role.StartsWith(Scope.ToString(), StringComparison.Ordinal)) continue;
            var textRole = role == "InverseSurface" ? "InverseOnSurface" : "On" + role;
            if (!colors.TryGetValue(textRole, out var foreground)) continue;
            var background = colors[role];
            if (Measure(foreground, background) >= Ratio) continue;
            var endpoint = Measure(Colors.Black, background) > Measure(Colors.White, background) ? Colors.Black : Colors.White;
            if (Measure(endpoint, background) >= Ratio) colors[textRole] = Adjust(foreground, endpoint, background);
            else {
                colors[textRole] = endpoint;
                colors[role] = Adjust(background, endpoint == Colors.Black ? Colors.White : Colors.Black, endpoint);
            }
        }
    }

    private Color Adjust(Color start, Color end, Color other) {
        Color Mix(int step) {
            byte Blend(byte from, byte to) => (byte)((from * (255 - step) + to * step + 127) / 255);
            return Color.FromRgb(Blend(start.R, end.R), Blend(start.G, end.G), Blend(start.B, end.B));
        }
        int low = 0, high = 255;
        while (low < high) {
            var middle = (low + high) / 2;
            if (Measure(Mix(middle), other) >= Ratio) high = middle;
            else low = middle + 1;
        }
        return Mix(high);
    }
}
