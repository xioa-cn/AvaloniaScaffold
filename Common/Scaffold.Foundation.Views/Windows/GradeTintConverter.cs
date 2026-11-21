using System.Globalization;
using Avalonia.Data.Converters;
using Scaffold.Authorization.AuthorizationMapper.Mapper;

namespace Scaffold.Foundation.Views.Windows;

public sealed class GradeTintConverter : IMultiValueConverter {
    public object Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture) {
        if (values.Count != 2 || values[0] is not int level || values[1] is not IReadOnlyList<AuthorizationGrade> grades || grades.Count == 0)
            return 0d;
        var index = 0;
        foreach (var grade in grades) {
            if (grade.Level == level) return grades.Count == 1 ? 0.40 : 0.40 - 0.36 * index / (grades.Count - 1);
            index++;
        }
        return 0d;
    }
}
