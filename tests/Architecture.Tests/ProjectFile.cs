using System.Xml.Linq;

namespace Architecture.Tests;

/// <summary>Reads the references that a .csproj file declares.</summary>
public sealed class ProjectFile
{
    private static readonly string SourceFolder = Path.Combine(FindRepositoryRoot(), "src");
    private readonly XDocument _xml;

    private ProjectFile(string path)
    {
        Name = Path.GetFileNameWithoutExtension(path);
        _xml = XDocument.Load(path);
    }

    public string Name { get; }

    public IReadOnlyList<string> ProjectReferences =>
        Includes("ProjectReference")
            .Select(path => path.Split('\\', '/')[^1].Replace(".csproj", string.Empty))
            .ToList();

    public IReadOnlyList<string> PackageReferences => Includes("PackageReference").ToList();

    public IReadOnlyList<string> FrameworkReferences => Includes("FrameworkReference").ToList();

    public static ProjectFile Load(string name) =>
        new(Directory.GetFiles(SourceFolder, $"{name}.csproj", SearchOption.AllDirectories).Single());

    private IEnumerable<string> Includes(string element) =>
        _xml.Descendants(element).Select(e => (string?)e.Attribute("Include") ?? string.Empty);

    private static string FindRepositoryRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "SpaceWeatherPlatform.slnx")))
        {
            folder = folder.Parent;
        }

        return folder?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }
}
