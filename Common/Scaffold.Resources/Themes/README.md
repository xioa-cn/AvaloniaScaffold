# Semi / Ursa HCT 动态色板

任意不透明种子色 → HCT → 六组 0–100 色调 → 明暗语义色 → Semi / Ursa 控件资源。
不再使用 RGB 混白、混黑近似整套色板，也不再限制为八种配色。

## 动态换色

在 Application XAML 加载完成后的 UI 线程调用：

```csharp
using Avalonia.Media;
using Avalonia.Styling;
using Scaffold.Resources.Themes;

ThemeManager.SetSeedColor("#FF6B35");
ThemeManager.SetSeedColor(Color.FromRgb(0x00, 0x96, 0x88));
ThemeManager.SetMode(ThemeVariant.Dark);
ThemeManager.SetMode(ThemeVariant.Light);
ThemeManager.SetMode(ThemeVariant.Default);

var seed = ThemeManager.CurrentSeedColor;
var colors = ThemeManager.CurrentColors;
var primary = colors.Dark["Primary"];
var primaryTone90 = colors.GetTone(ThemeColorFamily.Primary, 90);
```

颜色选择器的 ColorChanged 回调直接把所选 Color 传给 SetSeedColor 即可。
`CurrentPalette` 在任意种子色模式下返回 `ThemePalette.Custom`。
八个原选项只保留为快捷种子色：`ThemeManager.SetPalette(ThemePalette.Teal)`。
`ThemePalettes.All` 提供种子色、名称以及由算法生成的浅色预览颜色。
不自动保存设置；可将 `CurrentSeedColor.ToString()` 和主题模式交给应用配置层持久化。

默认种子色为 #6750A4。切换明暗不改变种子色；两套资源同时更新，跟随系统也生效。
拒绝透明种子色（避免未指定背景时产生歧义）、非法字符串和越界 tone，不会改变当前主题。
不依赖 UI 的纯计算入口为 `DynamicPalette.Create(seed)`，可用于预览，返回只读色板。

## 算法与依赖

使用 `MaterialColorUtilities` 0.3.0 的 HCT / CAM16 实现（Google Material Color Utilities 的
社区 C# 移植，Apache-2.0），由 NuGet 保留许可证；不是自行编造的 HSV/RGB 算法。
采用 MD3 Tonal Spot 的色族参数：Primary C36、Secondary C16、Tertiary hue+60/C24、
Neutral 和 NeutralVariant 共用无彩度灰阶（C0），Error hue25/C84。色域不允许的目标由 HCT 求解器处理。
种子色用来决定色相，不保证生成的 Primary 与种子色 RGB 完全相等。
黑、白和灰色同样可生成色板，但不能从无彩色种子中推断用户偏好的色相。

采用标准明暗角色色调，不包括动态对比度曲线、图片取色、系统壁纸同步或完整 Material 控件皮肤。
现有控件结构、圆角、动画仍为 Semi / Ursa。未引入反射或动态代码生成；完整应用 AOT 仍需发布验证。

## 页面资源

每个语义名称都有 `Scaffold{名称}Color` 和 `Scaffold{名称}Brush`：

- Primary / OnPrimary、Secondary / OnSecondary、Tertiary / OnTertiary、Error / OnError
- 每组的 Container / On…Container（例如 PrimaryContainer / OnPrimaryContainer）
- Background / OnBackground、Surface / OnSurface、SurfaceVariant / OnSurfaceVariant
- SurfaceDim、SurfaceBright、SurfaceContainerLowest / Low / 默认 / High / Highest
- Outline、OutlineVariant、InverseSurface、InverseOnSurface、InversePrimary、SurfaceTint
- Scrim、Shadow、Seed
- PrimarySolid / OnPrimarySolid 等 Solid 角色用于与 Semi 的白字实心按钮保持一致

```xml
<Border Background="{DynamicResource ScaffoldPrimaryContainerBrush}"
        BorderBrush="{DynamicResource ScaffoldOutlineBrush}"
        BorderThickness="1" Padding="16" CornerRadius="12">
    <TextBlock Text="动态色板"
               Foreground="{DynamicResource ScaffoldOnPrimaryContainerBrush}" />
</Border>
```

页面用 DynamicResource 引用配对的背景/前景资源。深色 Primary 是 tone80，OnPrimary 是 tone20；
不要给深色 Primary 背景硬编码白字。明暗切换通过 Avalonia ThemeDictionaries 完成。

## Semi / Ursa 适配边界

原地修改原有 SolidColorBrush，保留 StaticResource 别名、画刷身份与 Opacity。
主色、辅助色、第三色及使用这些角色的交互态、焦点和链接随种子变化。浅色页面背景为纯白；普通表面、正文和分隔线仅随明暗模式切换，不随种子染色。
Semi 的实心控件共用白字资源，因此其强调色使用 HCT tone40（悬停35、按下30），对应
`ScaffoldPrimarySolidBrush`，不直接套用深色 MD3 的 tone80，以免出现浅底白字。
链接和焦点使用明暗语义 Primary；自定义 MD3 风格页面使用配对的 Scaffold 资源。
Semi / Ursa 原成功、警告、错误状态色保留；生成的 Error 角色供应用页面使用。
此适配不等于所有控件已经通过无障碍审计，尤其是禁用态、透明叠加和自定义背景需实际验收。
硬编码颜色和不引用这些语义资源的独立渐变不会自动变化。

入口项目的 InvariantGlobalization 应为 false，以支持 zh-CN。
