namespace CsDemoMap.Api.Services;

public static class DemoInputFiles
{
    public static IReadOnlyList<string> Resolve(string inputPath)
    {
        if (File.Exists(inputPath))
        {
            if (!string.Equals(Path.GetExtension(inputPath), ".dem", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("输入文件必须是 .dem 文件。", nameof(inputPath));
            return [Path.GetFullPath(inputPath)];
        }

        if (!Directory.Exists(inputPath))
            throw new FileNotFoundException("找不到 demo 文件或目录。", inputPath);

        var paths = Directory.EnumerateFiles(inputPath, "*.dem", SearchOption.AllDirectories)
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
            .Select(Path.GetFullPath)
            .ToArray();
        if (paths.Length == 0)
            throw new InvalidOperationException("输入目录中没有 .dem 文件。");
        return paths;
    }
}
