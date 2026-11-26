using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using AvaloniaEdit;
using AvaloniaEdit.Highlighting;
using AvaloniaEdit.Rendering;

namespace Scaffold.Modules.Scaffold.Docs.Views;

public sealed class DocsCodeEditor : TextEditor {
    public static readonly StyledProperty<string> CodeLanguageProperty = AvaloniaProperty.Register<DocsCodeEditor, string>(nameof(CodeLanguage), "C#");
    public string CodeLanguage { get => GetValue(CodeLanguageProperty); set => SetValue(CodeLanguageProperty, value); }
    public static readonly StyledProperty<string?> SnippetProperty = AvaloniaProperty.Register<DocsCodeEditor, string?>(nameof(Snippet));
    public string? Snippet { get => GetValue(SnippetProperty); set => SetValue(SnippetProperty, value); }
    protected override Type StyleKeyOverride => typeof(TextEditor);

    public DocsCodeEditor() {
        IsReadOnly = true;
        ShowLineNumbers = true;
        WordWrap = false;
        HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto;
        VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto;
        Options.AllowScrollBelowDocument = false;
        Options.LineHeightFactor = 1.25;
        SyntaxHighlighting = HighlightingManager.Instance.GetDefinition("C#");
        ActualThemeVariantChanged += (_, _) => TextArea.TextView.Redraw();
    }

    protected override Size MeasureOverride(Size availableSize) {
        var lineHeight = TextArea.TextView.DefaultLineHeight;
        var contentHeight = Math.Ceiling(Document.LineCount * lineHeight) + 2;
        var size = base.MeasureOverride(new Size(availableSize.Width, Math.Min(availableSize.Height, contentHeight)));
        return size;
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change) {
        base.OnPropertyChanged(change);
        if (change.Property == SnippetProperty) Text = Snippet ?? string.Empty;
        if (change.Property == CodeLanguageProperty) SyntaxHighlighting = HighlightingManager.Instance.GetDefinition(CodeLanguage);
    }

    protected override IVisualLineTransformer CreateColorizer(IHighlightingDefinition definition) => new CodeColorizer(definition, this);

    private sealed class CodeColorizer(IHighlightingDefinition definition, DocsCodeEditor editor) : HighlightingColorizer(definition) {
        protected override void ApplyColorToElement(VisualLineElement element, HighlightingColor color) {
            base.ApplyColorToElement(element, color);
            if (editor.ActualThemeVariant != ThemeVariant.Dark) return;
            var brush = color.Name switch {
                "Comment" or "XmlDoc/DocComment" => Brushes.DarkSeaGreen,
                "String" or "Char" => Brushes.LightSalmon,
                "NumberLiteral" => Brushes.PaleGreen,
                "MethodCall" => Brushes.Khaki,
                _ when color.Foreground != null => Brushes.LightSkyBlue,
                _ => null
            };
            if (brush != null) element.TextRunProperties.SetForegroundBrush(brush);
        }
    }
}
