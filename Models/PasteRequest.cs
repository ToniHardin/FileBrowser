namespace FileBrowser.Models
{
    public class PasteRequest
    {
        public string? TargetPath { get; set; }
        public List<string> Items { get; set; } = new();
        public string Mode { get; set; } = "copy";
    }
}