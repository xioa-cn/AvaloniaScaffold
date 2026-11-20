using Avalonia.Controls;

namespace Scaffold.Foundation.Views.Windows;

public partial class AboutPage : UserControl {
    public static string VersionLabel => $"V {typeof(AboutPage).Assembly.GetName().Version?.ToString(3)}";
    public AboutPage() => InitializeComponent();
}
