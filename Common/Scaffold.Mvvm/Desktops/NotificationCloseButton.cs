using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;

namespace Scaffold.Mvvm.Desktops;

internal sealed class NotificationCloseButton : Button {
    private static readonly Geometry CloseGlyph =
        Geometry.Parse("M0,1.5 L1.5,0 6,4.5 10.5,0 12,1.5 7.5,6 12,10.5 10.5,12 6,7.5 1.5,12 0,10.5 4.5,6 Z");

    public NotificationCloseButton() {
        Width = Height = 24;
        MinWidth = MinHeight = 0;
        Padding = default;
        Background = Brushes.Transparent;
        VerticalAlignment = VerticalAlignment.Top;
        HorizontalContentAlignment = HorizontalAlignment.Center;
        VerticalContentAlignment = VerticalAlignment.Center;
        Content = new PathIcon { Width = 12, Height = 12, Data = CloseGlyph };
        AutomationProperties.SetName(this, "关闭通知");
        this.Bind(ForegroundProperty, new DynamicResourceExtension("ScaffoldOnSurfaceVariantBrush"));
    }

    protected override Type StyleKeyOverride => typeof(Button);
}