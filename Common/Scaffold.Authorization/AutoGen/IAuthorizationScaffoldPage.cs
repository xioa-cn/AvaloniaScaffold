using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Ursa.Controls;

namespace Scaffold.Authorization.AutoGen;

/// <summary>定义可参与页面操作级权限管理的控件类型。</summary>
/// <remarks>
/// 此清单是候选类型，不代表页面上的所有匹配控件都会自动受权限控制。
/// 页面需将实际参与授权的命名控件加入 IAuthorizationScaffoldPage.InputElements。
/// 类型匹配包含派生类，Ursa 图标按钮及自定义按钮无需逐个登记。
/// 不将 DataGrid 行、单元格默认作为按钮权限目标；表格中的操作按钮仍按 Button 匹配。
/// </remarks>
public static class AuthorizationInclude {
    /// <summary>内置候选类型的只读清单，外部不能替换或修改清单内容。</summary>
    public static IReadOnlyList<Type> Include { get; } = Array.AsReadOnly<Type>([
        // 操作按钮：包含普通按钮、切换按钮、重复按钮、分裂按钮和链接按钮。
        typeof(Button),
        typeof(ToggleButton),
        typeof(RepeatButton),
        typeof(SplitButton),
        typeof(ToggleSplitButton),
        typeof(DropDownButton),
        typeof(HyperlinkButton),

        // 菜单和导航入口：NavMenuItem 来自当前项目已经引用的 Ursa。
        typeof(MenuItem),
        typeof(NavMenuItem),

        // 状态选择操作：仅在页面明确登记为权限目标时参与授权。
        typeof(CheckBox),
        typeof(RadioButton),
        typeof(ToggleSwitch),
        typeof(ComboBoxItem),
        typeof(ListBoxItem),

        // 内容入口：用于限制整个选项卡或可展开区域，不等同于其中每个按钮的权限。
        typeof(TabItem),
        typeof(Expander)
    ]);

    /// <summary>判断控件类型是否在候选清单中，包含清单类型的派生类。</summary>
    /// <param name="controlType">实际控件类型，例如自定义 Button 派生类。</param>
    /// <returns>可以作为权限目标时返回 true；其他类型返回 false。</returns>
    /// <exception cref="ArgumentNullException">controlType 为 null。</exception>
    public static bool IsSupported(Type controlType) {
        ArgumentNullException.ThrowIfNull(controlType);
        return Include.Any(includedType => includedType.IsAssignableFrom(controlType));
    }
}

/// <summary>公开页面中明确参与按钮或操作级权限管理的控件集合。</summary>
/// <remarks>
/// 跨页面的权限标识可由 AuthorizationScaffoldPageAttribute.RouteName 与控件名称共同组成。
/// 只登记需要授权且类型受支持的控件，不收集模板内部或虚拟化生成的临时控件。
/// 只读接口保护映射结构，控件本身仍可由权限服务设置 IsEnabled 或 IsVisible。
/// 此接口仅定义数据契约，不执行权限校验；命令或业务服务仍需独立校验权限，不能只依赖 UI 禁用。
/// </remarks>
public interface IAuthorizationScaffoldPage {
    string AuthorizationRoute { get; }
    /// <summary>页面内控件名称到实际权限目标的映射；没有权限目标时返回空集合而不是 null。</summary>
    IReadOnlyDictionary<string, InputElement> InputElements { get; }

    void LoadAuthorization(IReadOnlyList<string> inputElements);
}