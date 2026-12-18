using Avalonia.Media;
using Scaffold.Mvvm.Desktops;

namespace Scaffold.Modules.Scaffold.Docs;

public partial class DocsModule : INavIcon {
    private static readonly Pen Outline = new(Brushes.Black, 1.35) {
        LineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round
    };

    private const string Window = "M3,4 H19 V18 H3 Z M3,8 H19 ";
    private const string Store = "M3,6 C3,2 19,2 19,6 C19,10 3,10 3,6 Z M3,6 V16 C3,20 19,20 19,16 V6 ";
    private const string Shield = "M11,2 L19,5 V10 Q19,16 11,20 Q3,16 3,10 V5 Z ";
    private const string Box = "M3,7 L11,3 L19,7 L11,11 Z M3,7 V15 L11,19 L19,15 V7 M11,11 V19";
    private const string Link = "M9,13 L13,9 M8,11 L6,13 A3,3 0 0 0 10,17 L13,14 M14,11 L16,9 A3,3 0 0 0 12,5 L9,8";
    private const string Graph = "M8,3 H14 V8 H8 Z M11,8 V11 M5,14 V11 H17 V14 M2,14 H8 V19 H2 Z M14,14 H20 V19 H14 Z";
    private const string Code = "M7,6 L2,11 L7,16 M15,6 L20,11 L15,16 M13,4 L9,18";
    private const string Sliders = "M3,6 H9 M13,6 H19 M9,3 H13 V9 H9 Z M3,16 H6 M10,16 H19 M6,13 H10 V19 H6 Z";
    private const string History = "M3,10 A8,8 0 1 1 5,17 M2,5 V10 H7 M11,6 V11 L15,13";
    private const string Layers = "M2,7 L11,3 L20,7 L11,11 Z M2,11 L11,15 L20,11 M2,15 L11,19 L20,15";
    private const string Play = "M6,3 L19,11 L6,19 Z";

    public Geometry? Icon(string navKeyed) {
        var path = navKeyed switch {
            DocsModuleCfg.Module => "M3,4 Q7,3 11,6 Q15,3 19,4 V17 Q15,16 11,19 Q7,16 3,17 Z M11,6 V19",
            "PipeDocsMessenger" => Play,
            "PipeDocsModule" => Graph,
            "PipeDocsAsyncPublisher" => "M2,10 L20,3 L13,20 L10,13 Z M10,13 L20,3",
            "PipeDocsBufferedPublisher" => History,
            "PipeDocsSingletonPublisher" => Link,
            "PipeDocsScopedPublisher" => Layers,
            "PipeDocsRequestHandler" => "M3,7 H18 L14,3 M18,7 L14,11 M19,15 H4 L8,11 M4,15 L8,19",
            "PipeDocsHandlerFilter" => "M2,4 H20 L13,12 V18 L9,20 V12 Z",
            "PipeDocsEventFactory" => "M12,2 L4,12 H10 L9,20 L18,9 H12 Z",
            "PipeDocsDiagnostics" => Sliders,
            "ComponentDocs" or "ScaffoldModuleDocs" => Box,
            "BackgroundWorkDocs" => "M3,5 H19 M3,10 H13 M3,15 H8 M13,12 L20,16 L13,20 Z",
            "TaskCenterDocsStart" => Play,
            "TaskCenterDocsSchedule" => History,
            "TaskCenterDocsManage" => Sliders,
            "TaskCenterDocsInternals" => Graph,
            "ScheduledTimeWorkDocs" or "QuartzDocs" => "M11,2 A9,9 0 1 1 11,20 A9,9 0 1 1 11,2 Z M11,5 V11 L15,14",
            "DiDocsPage" or "ModuleCreateDocs" => "M3,5 H14 V9 M3,5 V18 H14 V15 M11,12 H20 M16,8 V16",
            "InjectDocs" or "ModuleContainerDocs" => "M3,4 H17 V8 M3,4 V18 H17 V14 M20,11 H8 M12,7 L8,11 L12,15",
            "InjectionConstructorDocs" or "RouterGenDocs" => Code,
            "IAutomaticGenerationDocs" or "HostStartupDocs" => "M12,2 L4,12 H10 L9,20 L18,9 H12 Z",
            "ScaffoldConstructorDocs" or "BuilderFactoryDocs" => "M2,18 V10 L8,7 V10 L14,7 V10 H16 V3 H19 L20,18 Z M6,14 H8 M11,14 H13",
            "KeyedServicesDocs" or "RegionBehaviorCollectionDocs" => "M13,3 A5,5 0 1 1 12,12 L6,18 H3 V15 L9,9 A5,5 0 0 1 13,3 Z M15,6 H16",
            "ResponsibilityChainDocs" or "XamlBindingDocs" or "BindingReferenceDocs" => Link,
            "ResponsibilityChainDemoDocs" or "RelayCommandDocs" => Play,
            "ViewModelBaseDocs" or "INotificationMessageDocs" => "M3,4 H19 V15 H10 L6,19 V15 H3 Z M7,8 H15 M7,11 H12",
            "CollectionBindingDocs" or "SelectionListDocs" => "M3,5 H5 V7 H3 Z M9,6 H19 M3,10 H5 V12 H3 Z M9,11 H19 M3,15 H5 V17 H3 Z M9,16 H19",
            "ParentCommandDocs" => "M5,10 L10,5 L15,10 M10,5 V15 H19",
            "TopLevelDocs" or "ScaffoldViewDocs" => Window + "M7,12 H15",
            "IDesktopToplevelDocs" or "PlatformDetectionDocs" => "M2,3 H20 V15 H2 Z M11,15 V19 M7,19 H15",
            "PropertiesSourceDocs" or "BasicsPropertyDocs" or "ModuleConfigDocs" => Sliders,
            "IPageViewModelDocs" => Window + "M6,15 L9,11 L12,15 L16,10",
            "RegionManagerDocs" or "BasicsTemplateDocs" => Window + "M9,8 V18",
            "NavigationParametersDocs" => "M3,5 H12 L20,13 L13,20 L3,10 Z M7,8 H8",
            "NavigationAwareDocs" => "M3,7 H18 L14,3 M18,7 L14,11 M19,15 H4 L8,11 M4,15 L8,19",
            "NavigationContextDocs" or "PageRouterDocs" => "M6,5 A2,2 0 1 1 5.99,5 Z M6,9 V15 Q6,18 10,18 H13 Q16,18 16,15 V8 M12,11 L16,7 L20,11",
            "NavigationLifetimeDocs" => Shield + "M7,10 L10,13 L15,8",
            "RegionNavigationJournalDocs" => History,
            "RegionViewsDocs" => Layers,
            "RegionNavigationServiceDocs" => "M2,10 L20,3 L13,20 L10,13 Z M10,13 L20,3",
            "NavigationRegistryDocs" or "RouteRegisterDocs" or "DependencyGraphDocs" => Graph,
            "RegionBehaviorDocs" => Window + "M5,14 H8 L10,10 L13,16 L15,13 H17",
            "RegionAnimationDocs" or "BasicsAnimationDocs" => "M2,7 H7 M2,11 H5 M2,15 H7 M10,4 L20,11 L10,18 Z",
            "SqlSugarDocs" => Store,
            "AppDbContextDocs" => Store + "M7,13 H15 M12,10 L15,13 L12,16",
            "RepositoryDocs" => "M3,4 H17 V8 M3,4 V18 H10 M6,8 H10 M16,10 A3,3 0 1 1 15.99,10 Z M18,15 L21,18",
            "UnitOfWorkDocs" => Store + "M7,13 L10,16 L15,11",
            "DbSetMapperDocs" => Window + "M8,8 V18 M3,13 H19",
            "CreateDbContextDocs" => Store + "M8,13 H14 M11,10 V16",
            "CreateRepositoryDocs" => "M3,6 H8 L10,8 H19 V18 H3 Z M8,13 H14 M11,10 V16",
            "CodeFirstDocs" => Store + "M8,11 L6,13 L8,15 M14,11 L16,13 L14,15",
            "UrsaResourcesDocs" => Layers,
            "ColorRolesDocs" => "M11,2 C6,2 2,6 2,11 C2,16 6,20 11,20 Q15,20 13,16 Q12,13 16,13 Q21,13 20,9 Q19,3 11,2 Z M6,9 H7 M9,6 H10 M14,6 H15",
            "BasicsStyleDocs" => "M4,3 H15 V8 H4 Z M15,5 H19 V11 L11,13 V15 M9,15 H13 V20 H9 Z",
            "BasicsAttachedPropertyDocs" => "M7,13 L14,6 Q17,3 19,6 Q21,8 18,11 L10,19 Q6,22 3,18 Q1,15 4,12 L12,4 M6,15 L14,7",
            "LoggerDocsBuiltInDebugger" => Window + "M6,11 L9,13 L6,15 M12,15 H16",
            "LoggerDocsNLog" => "M4,2 H13 L18,7 V20 H4 Z M13,2 V7 H18 M7,11 H15 M7,15 H13",
            "DynamicAuthDocs" => Shield + "M7,10 H15 M11,6 V14",
            "PageAuthDocs" => Shield + "M7,7 H15 V13 H7 Z M7,9 H15",
            "ButtonAuthDocs" => "M3,4 H17 Q19,4 19,6 V11 M3,4 V13 H8 M6,8 H11 M10,10 L20,14 L15,15 L13,20 Z",
            "ModuleNameDocs" => "M2,4 H11 L20,13 L13,20 L2,9 Z M6,7 H7",
            "SingletonModuleDocs" => Window + "M9,12 L11,10 V16 M9,16 H13",
            "UsingAutoModuleDocs" => "M3,3 H13 V7 M3,3 V13 H7 M13,8 A5,5 0 1 1 12.99,8 Z M17,17 L21,21",
            "SidebarEntryDocs" => Window + "M8,8 V18 M11,13 H17 M14,10 L17,13 L14,16",
            "RouterJsonDocs" => "M8,3 Q5,3 5,6 V8 Q5,11 2,11 Q5,11 5,14 V16 Q5,19 8,19 M14,3 Q17,3 17,6 V8 Q17,11 20,11 Q17,11 17,14 V16 Q17,19 14,19",
            "INavIconDocs" => "M11,2 L14,8 L20,9 L15,14 L16,20 L11,17 L5,20 L6,14 L2,9 L8,8 Z",
            "LanguageDetectionDocs" => "M2,5 H13 M7,2 V5 M11,5 Q10,13 3,16 M4,8 Q6,12 11,14 M12,19 L16,9 L20,19 M14,16 H18",
            _ => null
        };
        return path is null ? null : Geometry.Parse(path).GetWidenedGeometry(Outline);
    }
}
