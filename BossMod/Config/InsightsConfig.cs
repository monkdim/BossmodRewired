namespace BossMod;

[ConfigDisplay(Name = "Optional usage statistics", Order = 6)]
public sealed class InsightsConfig : ConfigNode
{
    [PropertyDisplay("Include usage statistics with automatic recording sharing", tooltip: "On by default with complete replay sharing to Rewired. Sends the UTC date, plugin version, duty number and enabled feature switches separately to Rewired's Cloudflare service. A random installation key resets monthly. No gameplay, character names, account IDs or chat in this report. Cloudflare receives the network connection. Disabling stops reporting and forgets the key. Past counts remain.")]
    public bool Enabled = true;

    public bool Allowed(SetupConfig sharing) => Enabled && sharing.ShareFightData && sharing.ShareFullReplayEvidence
        && (string.IsNullOrWhiteSpace(sharing.ShareEndpoint) || sharing.ShareEndpoint.Trim() == ExportUploader.DefaultEndpoint);
}
