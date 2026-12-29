using System.Text.Json;
using System.Text.Json.Serialization;
namespace GunsmithOnly;
public sealed record Settings
{
    [JsonPropertyName("enabled")] public bool Enabled {get;init;} = true;
    [JsonPropertyName("replace_task")] public bool ReplaceTask {get;init;} = true;
    [JsonPropertyName("kills")] public int Kills {get;init;} = 10;
    [JsonPropertyName("verboseLogging")] public bool VerboseLogging {get;init;} = false;
    public static Settings Parse(string json)
    {
        var s=JsonSerializer.Deserialize<Settings>(json,new JsonSerializerOptions{UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow}) ?? throw new InvalidDataException("Null config");
        if(s.Kills<1||s.Kills>1000) throw new InvalidDataException("kills must be 1..1000");
        return s;
    }
}
