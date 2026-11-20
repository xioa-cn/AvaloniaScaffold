namespace Scaffold.Mvvm.Mvvm;

[AttributeUsage(AttributeTargets.Class)]
public class LanguageDetectionAttribute : Attribute {
    public string Source { get; set; } = "Locales";

    public bool Instance { get; set; } = true;

    public string Generator { get; set; } = "LangSource";
}