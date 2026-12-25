namespace CsDemoMap.Api.Services;

internal sealed record WinMapContract(string MapName, string Label, string SemanticVersion)
{
    public static readonly WinMapContract Mirage = new("de_mirage", "Mirage", WinFeatureSampleBuilder.SemanticVersion);
    public static readonly WinMapContract Dust2 = new("de_dust2", "Dust II", "dust2-semantics-v4.2");

    public static WinMapContract? Find(string mapName) => mapName switch
    {
        "de_mirage" => Mirage,
        "de_dust2" => Dust2,
        _ => null
    };
}
