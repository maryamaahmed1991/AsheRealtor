using AsheRealtor.Core;
using Dalamud.Configuration;

namespace AsheRealtor;

[Serializable]
public sealed record Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 1;
    public string Pseudonym { get; set; } = string.Empty;
    public Dictionary<string, DraftPrices> Drafts { get; set; } = [];
}
