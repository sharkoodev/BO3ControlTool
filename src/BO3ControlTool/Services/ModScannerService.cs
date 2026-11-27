using System.IO;

namespace BO3ControlTool.Services;

public sealed record ModFileInfo(
    string Name,
    string FullPath,
    string Extension,
    long SizeBytes,
    string Category,
    string Status
);

public sealed record ModScanProgress(
    ModFileInfo? File,
    int FilesScanned,
    string CurrentDirectory
);

public sealed class ModScannerService
{
    private static readonly Dictionary<string, (string Category, string Status)> Formats =
        new(StringComparer.OrdinalIgnoreCase)
        {
            [".gsc"] = ("GSC Script", "Source script - compatibility to verify"),
            [".gscc"] = ("Compiled GSC", "Compiled script - build compatibility to verify"),
            [".ff"] = ("Fastfile", "Game asset container - contents not validated"),
            [".sprx"] = ("PS4 Plugin", "Plugin - compatible loader required"),
            [".self"] = ("PS4 Executable", "Executable - not inspected or launched"),
            [".pkg"] = ("PS4 Package", "Package - metadata not validated"),
            [".zip"] = ("Archive", "Archive - contents not extracted"),
            [".7z"] = ("Archive", "Archive - contents not extracted"),
            [".rar"] = ("Archive", "Archive - contents not extracted"),
            [".iwd"] = ("Game Archive", "Archive - contents not validated"),
            [".ini"] = ("Configuration", "Configuration file"),
            [".cfg"] = ("Configuration", "Configuration file"),
            [".json"] = ("Configuration / Data", "Data file"),
            [".lua"] = ("Lua Script", "Script source - compatibility to verify"),
            [".dll"] = ("Windows Library", "Not a PS4 plugin"),
            [".bin"] = ("Binary", "Binary file - format unknown"),
            [".dat"] = ("Data", "Data file - format unknown")
        };

    private static readonly HashSet<string> ExcludedDirectories =
        new(StringComparer.OrdinalIgnoreCase)
        {
            "bin",
            "obj",
            ".git",
            ".vs",
            ".idea",
            "node_modules",
            "packages",
            "TestResults",
            "__pycache__",
            "venv",
            ".venv"
        };

    public IReadOnlyList<ModFileInfo> ScanDirectory(
        string rootPath,
        IProgress<ModScanProgress>? progress,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(rootPath))
            throw new ArgumentException("A directory path is required.");

        if (!Directory.Exists(rootPath))
            throw new DirectoryNotFoundException(
                $"Directory not found: {rootPath}");

        var results = new List<ModFileInfo>();
        var pendingDirectories = new Stack<string>();

        pendingDirectories.Push(rootPath);

        int filesScanned = 0;

        while (pendingDirectories.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();

            string currentDirectory = pendingDirectories.Pop();

            try
            {
                foreach (string filePath in Directory.EnumerateFiles(currentDirectory))
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    try
                    {
                        var file = new FileInfo(filePath);
                        string extension = file.Extension;

                        var format = Formats.TryGetValue(extension, out var known)
                            ? known
                            : ("Unknown", "Unknown format - manual inspection required");

                        var info = new ModFileInfo(
                            file.Name,
                            file.FullName,
                            extension.ToUpperInvariant(),
                            file.Length,
                            format.Item1,
                            format.Item2
                        );

                        results.Add(info);
                        filesScanned++;

                        progress?.Report(new ModScanProgress(
                            info,
                            filesScanned,
                            currentDirectory
                        ));
                    }
                    catch (UnauthorizedAccessException)
                    {
                        // Ignore inaccessible files.
                    }
                    catch (IOException)
                    {
                        // Ignore unavailable files.
                    }
                }

                foreach (string directoryPath in Directory.EnumerateDirectories(currentDirectory))
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    try
                    {
                        string directoryName = Path.GetFileName(directoryPath);

                        if (ExcludedDirectories.Contains(directoryName))
                            continue;

                        var attributes = File.GetAttributes(directoryPath);

                        if ((attributes & FileAttributes.ReparsePoint) == 0)
                            pendingDirectories.Push(directoryPath);
                    }
                    catch (UnauthorizedAccessException)
                    {
                        // Ignore inaccessible directories.
                    }
                    catch (IOException)
                    {
                        // Ignore unavailable directories.
                    }
                }
            }
            catch (UnauthorizedAccessException)
            {
                // Continue scanning other directories.
            }
            catch (IOException)
            {
                // Continue scanning other directories.
            }
        }

        cancellationToken.ThrowIfCancellationRequested();

        return results;
    }
}
