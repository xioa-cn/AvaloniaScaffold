using Scaffold.Mvvm.Desktops;
using Avalonia.Media;

namespace Scaffold.Foundation.Views;

public partial class FoundationModule : INavIcon {
    private static readonly Pen IconOutline = new(Brushes.Black, 1.35) {
        LineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round
    };

    public static Geometry FolderIconGeometry => field ??= Geometry.Parse(
        "M2,5 Q2,3 4,3 H8 L10,5 H18 Q20,5 20,7 V15 Q20,17 18,17 H4 Q2,17 2,15 Z").GetWidenedGeometry(IconOutline);

    public static Geometry WorkspaceTabFallbackIcon => field ??= Geometry.Parse(GroupIconPath("工作台"));

    internal static string GroupIconPath(string title) => title switch {
        "容器" => "M3,7 L12,3 L21,7 L12,11 Z M3,7 V17 L12,21 L21,17 V7 M12,11 V21",
        "Mvvm" => "M2,5 H11 V12 H2 Z M13,13 H22 V20 H13 Z M14,7 H18 V10 M10,18 H6 V15",
        "区域导航" => "M3,3 H21 V21 H3 Z M9,3 V21 M12,12 H18 M15,9 L18,12 L15,15",
        "数据持久化" => "M4,6 C4,2 20,2 20,6 C20,10 4,10 4,6 Z M4,6 V18 C4,22 20,22 20,18 V6 M4,12 C4,16 20,16 20,12",
        "资源" => "M2,7 L12,3 L22,7 L12,11 Z M2,12 L12,16 L22,12 M2,17 L12,21 L22,17",
        "日志" => "M3,4 H21 V20 H3 Z M6,9 L9,12 L6,15 M12,15 H17",
        "动态权限" => "M12,2 L20,5 V11 Q20,17 12,22 Q4,17 4,11 V5 Z M8,11 L11,14 L16,8",
        "模块" => "M3,3 H10 V10 H3 Z M15,2 L21,6 L17,12 L11,8 Z M3,14 H10 V21 H3 Z M14,15 H21 V22 H14 Z",
        "工作台" => "M3,3 H10 V10 H3 Z M14,3 H21 V10 H14 Z M3,14 H10 V21 H3 Z M14,14 H21 V21 H14 Z",
        "财务管理" => "M3,3 V21 H22 M8,17 V12 M13,17 V6 M18,17 V9",
        "系统设置" => "M3,7 H8 M12,7 H21 M3,17 H14 M18,17 H21 M8,4 H12 V10 H8 Z M14,14 H18 V20 H14 Z",
        _ => "M3,5 H9 L11,7 H21 V19 H3 Z"
    };

    public Geometry? Icon(string navKeyed) {
        var path = navKeyed switch {
            "MainPage" => "M2.5,10 L11,3 L19.5,10 M5,9 V18 Q5,19 6,19 H9 V13 H13 V19 H16 Q17,19 17,18 V9",
            "Dashboard" => "M3,16 A8.5,8.5 0 1 1 19,16 Q18.5,17.5 17,17.5 H5 Q3.5,17.5 3,16 Z M11,13 L15.5,8.5",
            "Customers" =>
                "M9,3 A3.4,3.4 0 1 1 9,9.8 A3.4,3.4 0 1 1 9,3 Z M2.5,18 Q2.8,12.5 9,12.5 Q15.2,12.5 15.5,18 M15,4 Q19.5,5.5 16.5,9.5 M17,13 Q20,14 20.5,17.5",
            "Orders" => "M4,7.5 H18 L19,17.5 Q19,19 17.5,19 H4.5 Q3,19 3,17.5 Z M7.5,9 V6 A3.5,3.5 0 0 1 14.5,6 V9",
            "Contracts" or nameof(Windows.LoggerSettingsPage) =>
                "M13,2.5 H5.5 Q4,2.5 4,4 V18 Q4,19.5 5.5,19.5 H16.5 Q18,19.5 18,18 V7.5 Z M13,3 V7.5 H17.5 M7.5,11 H14 M7.5,15 H12",
            "Invoices" =>
                "M4,3 H18 V19 L14.5,17 L11,19 L7.5,17 L4,19 Z M7.5,7 H14.5 M7.5,11 H12",
            "FinancialReports" =>
                "M3,3.5 V17.5 Q3,19 4.5,19 H19.5 M7.5,15 V11 M12.5,15 V6 M17.5,15 V9",
            "UserPage" =>
                "M4,4 H18 Q20,4 20,6 V16 Q20,18 18,18 H4 Q2,18 2,16 V6 Q2,4 4,4 Z M8,7 A2,2 0 1 1 8,11 A2,2 0 1 1 8,7 Z M4.8,15 Q5.2,12.7 8,12.7 Q10.8,12.7 11.2,15 M14,9 H17 M14,13 H16",
            "RoutePage" =>
                "M5,7 A2,2 0 1 1 5,3 A2,2 0 1 1 5,7 Z M5,7 V15 M5,15 A2,2 0 1 1 5,19 A2,2 0 1 1 5,15 Z M5,13 H10 Q17,13 17,7 M17,7 A2,2 0 1 1 17,3 A2,2 0 1 1 17,7 Z",
            "TeamPermissions" =>
                "M11,2.5 Q14,4.5 18.5,5 V10.5 Q18.5,16 11,20 Q3.5,16 3.5,10.5 V5 Q8,4.5 11,2.5 Z M7.8,10.8 L10,13 L14.4,8.6",
            "AuthPage" =>
                "M7,9 V6.5 A4,4 0 0 1 15,6.5 V9 M6,9 H16 Q18,9 18,11 V17 Q18,19 16,19 H6 Q4,19 4,17 V11 Q4,9 6,9 Z M11,13 V15.5",
            nameof(Windows.ModulePage) =>
                "M11,2 L19,6.5 V15.5 L11,20 L3,15.5 V6.5 Z M3,6.5 L11,11 L19,6.5 M11,11 V20",
            "SettingsAuthPage" =>
                "M9,18 H4 Q2,18 2,16 V5 Q2,3 4,3 H17 Q19,3 19,5 V8 M2,7 H19 M15.5,9 L20,10.5 V14 Q20,18 15.5,20.5 Q11,18 11,14 V10.5 Z",
            "BtnAuthPage" =>
                "M8,15 H5 Q2,15 2,12 V7 Q2,4 5,4 H16 Q19,4 19,7 V9 M6,8 H10 M11,10 L20,14.5 L16,15.5 L14.5,20 Z",
            "BtnAuthDemoPage" =>
                "M4,3 H18 Q20,3 20,5 V17 Q20,19 18,19 H4 Q2,19 2,17 V5 Q2,3 4,3 Z M2,7 H20 M9,10 L14,13 L9,16 Z",
            "Themes" => "M4.5,3.5 H14 Q15.5,3.5 15.5,5 V8 Q15.5,9.5 14,9.5 H4.5 Q3,9.5 3,8 V5 Q3,3.5 4.5,3.5 Z M15.5,6.5 H18.5 V11 L10,13.5 V15 M8.5,15 H11.5 V18.5 A1.5,1.5 0 0 1 8.5,18.5 Z",
            _ => null
        };
        return path is null ? null : Geometry.Parse(path).GetWidenedGeometry(IconOutline);
    }
}