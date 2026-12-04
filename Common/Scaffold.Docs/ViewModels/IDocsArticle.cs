namespace Scaffold.Modules.Scaffold.Docs.ViewModels;

public interface IDocsArticle {
    string PageTitle { get; }
    string Breadcrumb { get; }
    string Title { get; }
    string Summary { get; }
    IReadOnlyList<DocsSection> Sections { get; }
}

public sealed record DocsSection(string Heading, string Body, string? Code = null, string Language = "C#") {
    public System.Windows.Input.ICommand? DemoCommand { get; init; }
    public bool HasDemo => DemoCommand is not null;
    public bool HasCode => Code is not null;
}
