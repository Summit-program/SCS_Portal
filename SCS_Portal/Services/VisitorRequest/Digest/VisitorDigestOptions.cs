namespace SCS_Portal.Services.VisitorRequest.Digest
{
    public class VisitorDigestOptions
    {
        public string RunTime { get; set; } = "07:50";              // HH:mm — the digest round used by ClassifyTiming
        public LineOptions Line { get; set; } = new();
    }

    public class LineOptions
    {
        public string? ChannelAccessToken { get; set; }             // empty = dry-run (logs instead of calling LINE)
        public List<LineGroupOption> Groups { get; set; } = new();
    }

    public class LineGroupOption
    {
        public string Key { get; set; } = "";
        public string? GroupId { get; set; }
        public string Variant { get; set; } = "managers";           // managers | security
    }
}
