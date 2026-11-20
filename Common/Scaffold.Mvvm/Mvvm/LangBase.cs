using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Scaffold.Mvvm.Mvvm;

public class LangBase : INotifyPropertyChanged {
    public event PropertyChangedEventHandler? PropertyChanged;

    protected void SetProperty(ref string field, string value, [CallerMemberName] string? propertyName = null) {
        if (field == value) return;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}