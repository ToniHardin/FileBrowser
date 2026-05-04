using Microsoft.AspNetCore.Mvc;
using FileBrowser.Services;
using FileBrowser.Models;

namespace FileBrowser.Controllers
{
    [ApiController]
    [Route("api/files")]   // 👈 THIS defines /api/files
    public class FileBrowserController : ControllerBase
    {
        private readonly FilePathService _pathService;

        public FileBrowserController(FilePathService pathService)
        {
            _pathService = pathService;
        }

        [HttpGet("browse")]
        public IActionResult Browse(
            [FromQuery] string? path,
            [FromQuery] string? search)
        {
            path ??= "";
            search ??= "";

            var fullPath = _pathService.GetSafePath(path);

            if (!Directory.Exists(fullPath))
                return NotFound("Directory not found");

            IEnumerable<string> dirs;
            IEnumerable<string> files;

            if (string.IsNullOrWhiteSpace(search))
            {
                dirs = Directory.GetDirectories(fullPath);
                files = Directory.GetFiles(fullPath);
            }
            else
            {
                dirs = Directory.GetDirectories(
                    fullPath,
                    "*",
                    SearchOption.AllDirectories)
                    .Where(x =>
                        Path.GetFileName(x)
                        .Contains(search, StringComparison.OrdinalIgnoreCase));

                files = Directory.GetFiles(
                    fullPath,
                    "*",
                    SearchOption.AllDirectories)
                    .Where(x =>
                        Path.GetFileName(x)
                        .Contains(search, StringComparison.OrdinalIgnoreCase));
            }

            var result = new List<FileItemDto>();

            foreach (var dir in dirs)
            {
                var info = new DirectoryInfo(dir);

                result.Add(new FileItemDto
                {
                    Name = info.Name,
                    Path = Path.GetRelativePath(
                        _pathService.GetSafePath(""),
                        dir),
                    IsDirectory = true,
                    Size = 0,
                    LastModified = info.LastWriteTime
                });
            }

            foreach (var file in files)
            {
                var info = new FileInfo(file);

                result.Add(new FileItemDto
                {
                    Name = info.Name,
                    Path = Path.GetRelativePath(
                        _pathService.GetSafePath(""),
                        file),
                    IsDirectory = false,
                    Size = info.Length,
                    LastModified = info.LastWriteTime
                });
            }

            return Ok(
                result
                .OrderBy(x => x.IsDirectory ? 0 : 1)
                .ThenBy(x => x.Name)
            );
        }

        [HttpPost("upload")]
        public async Task<IActionResult> Upload(
            [FromForm] IFormFile file,
            [FromQuery] string? path)
        {
            if (file == null || file.Length == 0)
                return BadRequest("No file provided");

            path ??= "";

            var folder = _pathService.GetSafePath(path);

            if (!Directory.Exists(folder))
                return BadRequest("Target folder does not exist");

            string fileName = file.FileName;
            string targetPath = Path.Combine(folder, fileName);

            // If exists, auto-rename
            if (System.IO.File.Exists(targetPath))
            {
                fileName = GetNextAvailableFileName(folder, fileName);
                targetPath = Path.Combine(folder, fileName);
            }

            using var stream = new FileStream(targetPath, FileMode.Create);
            await file.CopyToAsync(stream);

            return Ok(new
            {
                message = "Uploaded successfully",
                file = fileName
            });
        }
        [HttpGet("exists")]
        public IActionResult Exists([FromQuery] string? path, [FromQuery] string name)
        {
            if (string.IsNullOrWhiteSpace(name))
                return BadRequest("File name required");

            path ??= "";

            var folder = _pathService.GetSafePath(path);
            var fullFile = Path.Combine(folder, name);

            return Ok(new
            {
                exists = System.IO.File.Exists(fullFile)
            });
        }

        [HttpGet("download")]
        public IActionResult Download(string path)
        {
            var fullPath = _pathService.GetSafePath(path);

            if (!System.IO.File.Exists(fullPath))
                return NotFound("File not found");

            var fileBytes = System.IO.File.ReadAllBytes(fullPath);
            var fileName = Path.GetFileName(fullPath);

            return File(fileBytes, "application/octet-stream", fileName);
        }

        [HttpDelete("delete")]
        public IActionResult Delete([FromQuery] string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                return BadRequest("Path is required");

            var fullPath = _pathService.GetSafePath(path);

            // FILE DELETE
            if (System.IO.File.Exists(fullPath))
            {
                System.IO.File.Delete(fullPath);
                return Ok(new { message = "File deleted", path });
            }

            // DIRECTORY DELETE
            if (Directory.Exists(fullPath))
            {
                Directory.Delete(fullPath, recursive: true);
                return Ok(new { message = "Folder deleted", path });
            }

            return NotFound("File or folder not found");
        }

        [HttpPost("create-folder")]
        public IActionResult CreateFolder([FromQuery] string? path)
        {
            path ??= "";

            var fullPath = _pathService.GetSafePath(path);

            if (!Directory.Exists(fullPath))
                return BadRequest("Target folder does not exist");

            string folderName = GetNextAvailableFolderName(fullPath, "New Folder");

            string newFolderPath = Path.Combine(fullPath, folderName);

            Directory.CreateDirectory(newFolderPath);

            return Ok(new
            {
                message = "Folder created",
                name = folderName
            });
        }

        [HttpPost("rename")]
        public IActionResult Rename(
            [FromQuery] string path,
            [FromQuery] string newName)
        {
            if (string.IsNullOrWhiteSpace(path))
                return BadRequest("Path required");

            if (string.IsNullOrWhiteSpace(newName))
                return BadRequest("New name required");

            var fullPath = _pathService.GetSafePath(path);

            if (!System.IO.File.Exists(fullPath) && !Directory.Exists(fullPath))
                return NotFound("Item not found");

            var parentFolder = Path.GetDirectoryName(fullPath);

            if (string.IsNullOrWhiteSpace(parentFolder))
                return BadRequest("Invalid parent folder");

            var newFullPath = Path.Combine(parentFolder, newName);

            if (System.IO.File.Exists(newFullPath) || Directory.Exists(newFullPath))
                return BadRequest("An item with that name already exists");

            if (System.IO.File.Exists(fullPath))
                System.IO.File.Move(fullPath, newFullPath);
            else
                Directory.Move(fullPath, newFullPath);

            return Ok(new
            {
                message = "Renamed successfully",
                oldPath = path,
                newName = newName
            });
        }

        [HttpPost("paste")]
        public IActionResult Paste([FromBody] PasteRequest request)
        {
            if (request == null || request.Items == null || request.Items.Count == 0)
                return BadRequest("No items supplied");

            request.TargetPath ??= "";

            var targetFolder = _pathService.GetSafePath(request.TargetPath);

            foreach (var relativePath in request.Items)
            {
                var sourcePath = _pathService.GetSafePath(relativePath);

                // 🚫 Prevent invalid folder moves
                if (IsInvalidMove(sourcePath, targetFolder))
                {
                    return BadRequest("Cannot move or copy a folder into itself or its subdirectory.");
                }

                // 🔁 CUT = MOVE
                if (request.Mode == "cut")
                {
                    if (System.IO.File.Exists(sourcePath))
                    {
                        var fileName = Path.GetFileName(sourcePath);

                        var finalName = GetNextAvailableFileName(targetFolder, fileName);

                        var targetPath = Path.Combine(targetFolder, finalName);

                        System.IO.File.Move(sourcePath, targetPath);
                    }
                    else if (Directory.Exists(sourcePath))
                    {
                        var folderName = Path.GetFileName(sourcePath);

                        var finalName = GetNextAvailableFolderName(targetFolder, folderName);
                        var targetPath = Path.Combine(targetFolder, finalName);

                        Directory.Move(sourcePath, targetPath);
                    }
                }
                // 📄 COPY (your existing behavior)
                else
                {
                    if (System.IO.File.Exists(sourcePath))
                    {
                        CopyFileWithRename(sourcePath, targetFolder);
                    }
                    else if (Directory.Exists(sourcePath))
                    {
                        CopyFolderWithRename(sourcePath, targetFolder);
                    }
                }
            }

            return Ok(new { message = "Paste complete" });
        }

        [HttpPost("move")]
        public IActionResult Move([FromBody] PasteRequest request)
        {
            if (request == null || request.Items == null || request.Items.Count == 0)
                return BadRequest("No items supplied");

            request.TargetPath ??= "";
            // todo make var and string consistent
            var targetFolder = _pathService.GetSafePath(request.TargetPath);

            foreach (var relativePath in request.Items)
            {
                var sourcePath = _pathService.GetSafePath(relativePath);

                if (System.IO.File.Exists(sourcePath))
                {
                    MoveFileWithRename(sourcePath, targetFolder);
                }
                else if (Directory.Exists(sourcePath))
                {
                    MoveFolderWithRename(sourcePath, targetFolder);
                }
            }

            return Ok(new { message = "Move complete" });
        }

        private string GetNextAvailableFileName(string folder, string originalName)
        {
            string fullOriginalPath = Path.Combine(folder, originalName);

            // If no conflict, keep original name
            if (!System.IO.File.Exists(fullOriginalPath))
                return originalName;

            string name = Path.GetFileNameWithoutExtension(originalName);
            string ext = Path.GetExtension(originalName);

            int counter = 1;
            string candidate;

            do
            {
                candidate = $"{name} ({counter}){ext}";
                counter++;
            }
            while (System.IO.File.Exists(Path.Combine(folder, candidate)));

            return candidate;
        }

        private string GetNextAvailableFolderName(string parentFolder, string baseName)
        {
            string fullPath = Path.Combine(parentFolder, baseName);

            if (!Directory.Exists(fullPath))
                return baseName;

            int counter = 1;
            string candidate;

            do
            {
                candidate = $"{baseName} ({counter})";
                counter++;
            }
            while (Directory.Exists(Path.Combine(parentFolder, candidate)));

            return candidate;
        }

        private void MoveFileWithRename(string sourceFile, string targetFolder)
        {
            string sourceFull = Path.GetFullPath(sourceFile);
            string targetFull = Path.GetFullPath(targetFolder);

            string sourceParent = Path.GetDirectoryName(sourceFull)!;

            // same folder = no-op
            if (string.Equals(sourceParent, targetFull,
                StringComparison.OrdinalIgnoreCase))
                return;

            string fileName = Path.GetFileName(sourceFile);
            string finalName = GetNextAvailableFileName(targetFolder, fileName);

            string targetPath = Path.Combine(targetFolder, finalName);

            System.IO.File.Move(sourceFile, targetPath);
        }

        private void MoveFolderWithRename(string sourceFolder, string targetFolder)
        {
            string sourceFull = Path.GetFullPath(sourceFolder).TrimEnd('\\', '/');
            string targetFull = Path.GetFullPath(targetFolder).TrimEnd('\\', '/');

            // Rule 1: cannot move into itself
            if (string.Equals(sourceFull, targetFull, StringComparison.OrdinalIgnoreCase))
                return;

            // Rule 2: cannot move into child folder
            if (targetFull.StartsWith(sourceFull + Path.DirectorySeparatorChar,
                StringComparison.OrdinalIgnoreCase))
                return;

            // Rule 3: same parent folder = unnecessary
            string sourceParent = Path.GetDirectoryName(sourceFull)!;

            if (string.Equals(sourceParent, targetFull,
                StringComparison.OrdinalIgnoreCase))
                return;

            string folderName = Path.GetFileName(sourceFolder);
            string finalName = GetNextAvailableFolderName(targetFolder, folderName);

            string targetPath = Path.Combine(targetFolder, finalName);

            Directory.Move(sourceFolder, targetPath);
        }

        private void CopyFolderWithRename(string sourceFolder, string targetFolder)
        {
            string folderName = Path.GetFileName(sourceFolder);
            string finalName = GetNextAvailableFolderName(targetFolder, folderName);

            string newFolder = Path.Combine(targetFolder, finalName);

            DirectoryCopy(sourceFolder, newFolder);
        }

        private void CopyFileWithRename(string sourceFile, string targetFolder)
        {
            string fileName = Path.GetFileName(sourceFile);
            string finalName = GetNextAvailableFileName(targetFolder, fileName);

            string target = Path.Combine(targetFolder, finalName);

            System.IO.File.Copy(sourceFile, target);
        }

        private void DirectoryCopy(string sourceDir, string destDir)
        {
            Directory.CreateDirectory(destDir);

            foreach (var file in Directory.GetFiles(sourceDir))
            {
                string target = Path.Combine(destDir, Path.GetFileName(file));
                System.IO.File.Copy(file, target);
            }

            foreach (var dir in Directory.GetDirectories(sourceDir))
            {
                string target = Path.Combine(destDir, Path.GetFileName(dir));
                DirectoryCopy(dir, target);
            }
        }

        private bool IsInvalidMove(string source, string target)
        {
            var src = Path.GetFullPath(source).TrimEnd(Path.DirectorySeparatorChar);
            var tgt = Path.GetFullPath(target).TrimEnd(Path.DirectorySeparatorChar);

            // same folder OR inside folder
            return string.Equals(src, tgt, StringComparison.OrdinalIgnoreCase)
                || tgt.StartsWith(src + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
        }
    }
}