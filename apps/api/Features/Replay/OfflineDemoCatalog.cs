using CsDemoMap.Api.Models;

namespace CsDemoMap.Api.Services;

public sealed class OfflineDemoCatalog
{
    public const string ConfigurationKey = "OfflineDemos:RootPath";

    private readonly string? dataDirectory;
    private readonly string? customRoot;

    public OfflineDemoCatalog(
        IConfiguration configuration,
        IWebHostEnvironment environment)
    {
        var configuredPath = configuration[ConfigurationKey];
        if (string.IsNullOrWhiteSpace(configuredPath))
            dataDirectory = FindDefaultDataDirectory(environment.ContentRootPath);
        else
            customRoot = ResolveConfiguredRoot(configuredPath, environment.ContentRootPath);
        Directory.CreateDirectory(RootFor(null));
    }

    private string RootFor(string? mapName)
    {
        // Use the canonical name from the allowlist. Never append an incoming path to a custom root.
        var map = WinMapContract.Find(mapName ?? WinMapContract.Mirage.MapName)
            ?? throw new ArgumentException("离线目录仅支持 Mirage 和 Dust II。", nameof(mapName));
        return customRoot ?? Path.Combine(dataDirectory!, map.MapName["de_".Length..]);
    }

    public OfflineDemoCatalogResponse List(string? mapName = null)
    {
        var root = RootFor(mapName);
        var directory = Directory.CreateDirectory(root);
        if (directory.Attributes.HasFlag(FileAttributes.ReparsePoint))
            throw new UnauthorizedAccessException("不允许使用链接目录。");
        var files = directory
            .EnumerateFiles("*", SearchOption.TopDirectoryOnly)
            .Where(file => DemoSource.IsSupported(file.Name) && (file.Attributes & FileAttributes.ReparsePoint) == 0)
            .OrderBy(file => file.Name, StringComparer.OrdinalIgnoreCase)
            .Select(ToOfflineFile)
            .ToArray();
        return new OfflineDemoCatalogResponse(root, files.Length, files);
    }

    public OfflineDemoSelection Resolve(string? fileName, string? mapName = null)
    {
        if (string.IsNullOrWhiteSpace(fileName))
            throw new ArgumentException("必须提供 fileName。", nameof(fileName));

        var normalizedName = fileName.Trim();
        if (!string.Equals(normalizedName, Path.GetFileName(normalizedName), StringComparison.Ordinal) ||
            normalizedName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            throw new ArgumentException("fileName 只能是离线目录中的文件名，不能包含路径。", nameof(fileName));

        if (!DemoSource.IsSupported(normalizedName))
            throw new ArgumentException("只接受 .dem 或 .dem.gz 文件。", nameof(fileName));

        var root = RootFor(mapName);
        if (Directory.Exists(root) && File.GetAttributes(root).HasFlag(FileAttributes.ReparsePoint))
            throw new UnauthorizedAccessException("不允许使用链接目录。");
        var candidatePath = Path.GetFullPath(Path.Combine(root, normalizedName));
        var rootPrefix = Path.TrimEndingDirectorySeparator(root) + Path.DirectorySeparatorChar;
        if (!candidatePath.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("文件路径不在允许的离线目录中。", nameof(fileName));

        var file = new FileInfo(candidatePath);
        if (!file.Exists && normalizedName.EndsWith(".dem", StringComparison.OrdinalIgnoreCase))
            file = new FileInfo(candidatePath + ".gz");
        if (!file.Exists)
            throw new FileNotFoundException("离线目录中找不到指定 demo。", normalizedName);
        if ((file.Attributes & FileAttributes.ReparsePoint) != 0)
            throw new ArgumentException("不允许通过符号链接或目录联接导入 demo。", nameof(fileName));

        return new OfflineDemoSelection(file.FullName, ToOfflineFile(file));
    }

    private static OfflineDemoFile ToOfflineFile(FileInfo file) =>
        new(file.Name, file.Length, file.LastWriteTimeUtc);

    private static string ResolveConfiguredRoot(string configuredPath, string contentRoot)
    {
        var expanded = Environment.ExpandEnvironmentVariables(configuredPath.Trim());
        return Path.GetFullPath(
            Path.IsPathRooted(expanded)
                ? expanded
                : Path.Combine(contentRoot, expanded));
    }

    private static string FindDefaultDataDirectory(string contentRoot)
    {
        var current = new DirectoryInfo(Path.GetFullPath(contentRoot));
        while (current is not null)
        {
            // Source archives and Git worktrees may have no .git directory.
            if (File.Exists(Path.Combine(current.FullName, "package.json")) &&
                File.Exists(Path.Combine(current.FullName, "apps", "api", "CsDemoMap.Api.csproj")))
                return Path.Combine(current.FullName, "data");

            current = current.Parent;
        }

        return Path.Combine(Path.GetFullPath(contentRoot), "data");
    }
}
