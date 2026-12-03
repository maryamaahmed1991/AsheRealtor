using AsheRealtor.Core;
using Dalamud.Configuration;

namespace AsheRealtor;

[Serializable]
public sealed class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 1;
    public Dictionary<string, DraftPrices> Drafts { get; set; } = [];
}
