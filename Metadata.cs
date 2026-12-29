using SPTarkov.Server.Core.Models.Spt.Mod;
using Range = SemanticVersioning.Range;
using Version = SemanticVersioning.Version;
namespace GunsmithOnly;
public sealed record Metadata : IModMetadata
{
    public string ModGuid { get; init; } = "local.gunsmithonly.spt5";
    public string Name { get; init; } = "Gunsmith Only";
    public string Author { get; init; } = "Gunsmith Only";
    public List<string>? Contributors { get; init; } = null;
    public Version Version { get; init; } = new("1.0.0");
    public Range SptVersion { get; init; } = new(">=5.0.1 <=5.0.1");
    public bool HasPrepatcher { get; init; } = false;
    public List<string>? Incompatibilities { get; init; } = null;
    public Dictionary<string, Range>? ModDependencies { get; init; } = null;
    public string? Url { get; init; } = null;
    public string License { get; init; } = "MIT";
}
