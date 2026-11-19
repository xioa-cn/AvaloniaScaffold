using Scaffold.Mvvm.Desktops;

namespace Scaffold.Foundation.Views;

using Avalonia.Controls;
using Avalonia.Media;

public partial class FoundationModule : INavIcon {
    public object? Icon(string navKeyed) {
        var path = navKeyed switch {
            "MainPage" => "M1,7 L8,1 L15,7 V15 H10 V10 H6 V15 H1 Z",
            "Dashboard" => "M1,1 H7 V7 H1 Z M9,1 H15 V7 H9 Z M1,9 H7 V15 H1 Z M9,9 H15 V15 H9 Z",
            "Customers" =>
                "M8,1 A3.5,3.5 0 1 0 8,8 A3.5,3.5 0 1 0 8,1 Z M8,2.4 A2.1,2.1 0 1 1 8,6.6 A2.1,2.1 0 1 1 8,2.4 Z M1,15 V13 C1,7 15,7 15,13 V15 H13.6 V13 C13.6,9 2.4,9 2.4,13 V15 Z",
            "Orders" => "M1,5 H4 L7,1 H9 L12,5 H15 V15 H1 Z M2.4,6.4 V13.6 H13.6 V6.4 Z M5.7,5 H10.3 L8,2 Z",
            "Contracts" =>
                "M2,1 H14 V15 H2 Z M3.4,2.4 V13.6 H12.6 V2.4 Z M5,5 H11 V6.2 H5 Z M5,8 H11 V9.2 H5 Z M5,11 H9 V12 H5 Z",
            "Invoices" =>
                "M2,1 L4,2 L6,1 L8,2 L10,1 L12,2 L14,1 V15 L12,14 L10,15 L8,14 L6,15 L4,14 L2,15 Z M3.5,3.5 V12.5 H12.5 V3.5 Z M5,5 H11 V6.3 H5 Z M5,8 H9 V9.3 H5 Z",
            "FinancialReports" =>
                "M1,1 H2.4 V13.6 H15 V15 H1 Z M4,11 V7 H5.6 V11 Z M8,11 V3 H9.6 V11 Z M12,11 V5 H13.6 V11 Z",
            "TeamPermissions" =>
                "M8,0 L14,3 V8 Q14,12 8,16 Q2,12 2,8 V3 Z M8,1.6 L3.5,4 V8 Q3.5,11 8,14 Q12.5,11 12.5,8 V4 Z M5,8 L6,7 L7.5,8.5 L11,5 L12,6 L7.5,10.6 Z",
            "Themes" => "M8,0 L16,8 L8,16 L0,8 Z M8,3 L3,8 L8,13 L13,8 Z",
            _ => null
        };
        return path is null ? null : new PathIcon { Data = Geometry.Parse(path) };
    }
}