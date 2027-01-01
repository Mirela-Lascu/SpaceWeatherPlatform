namespace Architecture.Tests;

/// <summary>Checks which projects and packages each project may reference.</summary>
public class ProjectReferenceTests
{
    private static readonly string[] SharedProjects = ["SpaceWeather.Contracts", "SpaceWeather.Messaging"];

    // Core may use small abstractions such as logging, but no framework, database or broker.
    private static readonly string[] AllowedCorePackages =
    [
        "Microsoft.Extensions.Logging.Abstractions",
        "Microsoft.Extensions.Options",
    ];

    public static TheoryData<string> Services => ["Observation", "Assessment", "Subscription", "Notification"];

    [Theory]
    [MemberData(nameof(Services))]
    public void Core_references_no_other_project_or_framework(string service)
    {
        var core = ProjectFile.Load($"{service}.Core");

        Assert.Empty(core.ProjectReferences);
        Assert.Empty(core.FrameworkReferences);
        Assert.Empty(core.PackageReferences.Except(AllowedCorePackages));
    }

    [Theory]
    [MemberData(nameof(Services))]
    public void Api_references_only_its_own_core_and_shared_projects(string service)
    {
        var api = ProjectFile.Load($"{service}.Api");

        Assert.Contains($"{service}.Core", api.ProjectReferences);
        Assert.Empty(api.ProjectReferences.Except([$"{service}.Core", .. SharedProjects]));
    }

    [Theory]
    [InlineData("SpaceWeather.Contracts")]
    [InlineData("SpaceWeather.Messaging")]
    [InlineData("SpaceWeather.Portal")]
    public void Shared_projects_and_portal_do_not_reference_services(string project)
    {
        var references = ProjectFile.Load(project).ProjectReferences;

        Assert.Empty(references.Except(SharedProjects));
    }

    [Fact]
    public void Contracts_depend_on_nothing()
    {
        var contracts = ProjectFile.Load("SpaceWeather.Contracts");

        Assert.Empty(contracts.ProjectReferences);
        Assert.Empty(contracts.PackageReferences);
        Assert.Empty(contracts.FrameworkReferences);
    }
}
