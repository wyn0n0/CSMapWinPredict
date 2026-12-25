using System.Buffers.Binary;
using System.IO.Compression;

namespace CsDemoMap.Api.Services;

/// <summary>Maps disk storage to the original, seekable Demo.</summary>
public static class DemoSource
{
    public const long MaxImportBytes = 1024L * 1024 * 1024;
    private const int BufferSize = 128 * 1024;

    public static bool IsCompressed(string path) => path.EndsWith(".dem.gz", StringComparison.OrdinalIgnoreCase);
    public static bool IsSupported(string path) =>
        IsCompressed(path) || path.EndsWith(".dem", StringComparison.OrdinalIgnoreCase);
    public static string Name(string path) => Path.GetFileName(IsCompressed(path) ? path[..^3] : path);

    private static long GzipLength(FileStream file)
    {
        if (file.Length < 18) throw new InvalidDataException("Demo 压缩包不完整。");
        Span<byte> size = stackalloc byte[4];
        file.Seek(-size.Length, SeekOrigin.End);
        file.ReadExactly(size);
        file.Position = 0;
        return BinaryPrimitives.ReadUInt32LittleEndian(size);
    }

    public static async Task<FileStream> OpenAsync(string path, CancellationToken token, long limit)
    {
        token.ThrowIfCancellationRequested();
        var options = FileOptions.Asynchronous | FileOptions.SequentialScan;
        if (!IsCompressed(path))
            return new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, BufferSize, options);

        await using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, BufferSize, options);
        var size = GzipLength(file);
        if (size == 0 || size > limit)
            throw new InvalidDataException($"解压后的 Demo 为空或超过 {limit} 字节限制。");

        // The parser needs a seekable stream. Materialize only
        // the current match in OS temp, never beside the archive or in the replay cache.
        var decoded = new FileStream(Path.Combine(Path.GetTempPath(), Path.GetRandomFileName()),
            FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, BufferSize, options | FileOptions.DeleteOnClose);
        try
        {
            await using var gzip = new GZipStream(file, CompressionMode.Decompress, leaveOpen: true);
            var buffer = new byte[BufferSize];
            int read;
            while ((read = await gzip.ReadAsync(buffer, token)) != 0)
            {
                // Never rely on the untrusted gzip trailer alone for the expansion limit.
                if (decoded.Position + read > size) throw new InvalidDataException("Demo 解压长度超过声明值。");
                await decoded.WriteAsync(buffer.AsMemory(0, read), token);
            }
            if (decoded.Position != size) throw new InvalidDataException("Demo 压缩包内容不完整。");
            decoded.Position = 0;
            return decoded;
        }
        catch
        {
            await decoded.DisposeAsync();
            throw;
        }
    }
}
