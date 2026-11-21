using Avalonia;
using Avalonia.Controls;
using System.Windows.Input;

namespace Scaffold.Foundation.Views.Windows;

public class ManagementTable : ItemsControl {
    public static readonly StyledProperty<ICommand?> SortGradeCommandProperty = AvaloniaProperty.Register<ManagementTable, ICommand?>(nameof(SortGradeCommand));
    public ICommand? SortGradeCommand { get => GetValue(SortGradeCommandProperty); set => SetValue(SortGradeCommandProperty, value); }
    public static readonly StyledProperty<string?> SortArrowProperty = AvaloniaProperty.Register<ManagementTable, string?>(nameof(SortArrow));
    public string? SortArrow { get => GetValue(SortArrowProperty); set => SetValue(SortArrowProperty, value); }
    public static readonly StyledProperty<IReadOnlyList<Scaffold.Authorization.AuthorizationMapper.Mapper.AuthorizationGrade>?> GradesProperty =
        AvaloniaProperty.Register<ManagementTable, IReadOnlyList<Scaffold.Authorization.AuthorizationMapper.Mapper.AuthorizationGrade>?>(nameof(Grades));
    public IReadOnlyList<Scaffold.Authorization.AuthorizationMapper.Mapper.AuthorizationGrade>? Grades { get => GetValue(GradesProperty); set => SetValue(GradesProperty, value); }
    public static readonly StyledProperty<string?> FirstHeaderProperty = AvaloniaProperty.Register<ManagementTable, string?>(nameof(FirstHeader));
    public static readonly StyledProperty<string?> SecondHeaderProperty = AvaloniaProperty.Register<ManagementTable, string?>(nameof(SecondHeader));
    public static readonly StyledProperty<string?> ThirdHeaderProperty = AvaloniaProperty.Register<ManagementTable, string?>(nameof(ThirdHeader));
    public static readonly StyledProperty<string?> EmptyTextProperty = AvaloniaProperty.Register<ManagementTable, string?>(nameof(EmptyText));
    public string? FirstHeader { get => GetValue(FirstHeaderProperty); set => SetValue(FirstHeaderProperty, value); }
    public string? SecondHeader { get => GetValue(SecondHeaderProperty); set => SetValue(SecondHeaderProperty, value); }
    public string? ThirdHeader { get => GetValue(ThirdHeaderProperty); set => SetValue(ThirdHeaderProperty, value); }
    public string? EmptyText { get => GetValue(EmptyTextProperty); set => SetValue(EmptyTextProperty, value); }
}

public class ManagementTableGrid : Grid {
    public ManagementTableGrid() {
        ColumnDefinitions = new ColumnDefinitions("2*,3*,*,44");
        ColumnSpacing = 12;
    }
}
