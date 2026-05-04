using Microsoft.Extensions.Options;
using FileBrowser.Models;

namespace FileBrowser.Services
{
    public class FilePathService
    {
        private readonly string _root;

        public FilePathService(IOptions<FileBrowserOptions> options)
        {
            var basePath = Directory.GetCurrentDirectory();

            var configuredPath = options.Value.RootPath ?? "Storage";

            _root = Path.GetFullPath(Path.Combine(basePath, configuredPath));

            Directory.CreateDirectory(_root);
        }

        public string GetSafePath(string relativePath)
        {
            var combined = Path.GetFullPath(Path.Combine(_root, relativePath ?? ""));

            if (!combined.StartsWith(_root))
                throw new UnauthorizedAccessException("Invalid path access attempt.");

            return combined;
        }
    }
}