using Avalonia.Controls;
using Avalonia.Media;
using AvaloniaEdit;
using AvaloniaEdit.Highlighting;
using AvaloniaEdit.Rendering;

namespace Scaffold.Foundation.Views.Windows;

public sealed class ModuleXmlEditor : TextEditor {
    protected override Type StyleKeyOverride => typeof(TextEditor);

    public ModuleXmlEditor() {
        Options.LineHeightFactor = 1.25;
        ActualThemeVariantChanged += (_, _) => TextArea.TextView.Redraw();
    }

    protected override IVisualLineTransformer CreateColorizer(IHighlightingDefinition definition) =>
        new XmlColorizer(definition, this);

    private sealed class XmlColorizer(IHighlightingDefinition definition, ModuleXmlEditor editor) : HighlightingColorizer(definition) {
        protected override void ApplyColorToElement(VisualLineElement element, HighlightingColor color) {
            var key = color.Name switch {
                "Comment" => "XmlCommentBrush",
                "AttributeName" => "XmlAttributeBrush",
                "AttributeValue" => "XmlValueBrush",
                "BrokenEntity" => "XmlErrorBrush",
                "Entity" or "XmlDeclaration" or "CData" or "DocType" => "XmlMarkupBrush",
                _ => "XmlTagBrush"
            };
            if (editor.TryFindResource(key, editor.ActualThemeVariant, out var value) && value is IBrush brush)
                element.TextRunProperties.SetForegroundBrush(brush);
        }
    }
}
