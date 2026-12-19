using Microsoft.Extensions.Options;

namespace Rtm.Infrastructure.Storage;

/// <summary>Object storage for packages and raw submissions. Production: S3 / MinIO / Azure Blob with WORM retention.</summary>
public interface IBlobStore
{
    /// <summary>Stores content under <paramref name="key"/>. Objects are immutable: an existing key is never overwritten.</summary>
    /// <returns>Number of bytes written.</returns>
    Task<long> PutAsync(string key, Stream content, CancellationToken ct);

    Task<Stream> OpenReadAsync(string key, CancellationToken ct);

    Task<bool> ExistsAsync(string key, CancellationToken ct);
}

public sealed class BlobStoreOptions
{
    public const string Section = "BlobStore";

    public string RootPath { get; set; } = "./data/blobs";
}

/// <summary>MVP implementation on the local file system (or a mounted volume).</summary>
public sealed class FileSystemBlobStore(IOptions<BlobStoreOptions> options) : IBlobStore
{
    private readonly string _root = Path.GetFullPath(options.Value.RootPath);

    public async Task<long> PutAsync(string key, Stream content, CancellationToken ct)
    {
        var path = Resolve(key);
        if (File.Exists(path))
        {
            throw new IOException($"Blob '{key}' already exists; blobs are immutable.");
        }

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            long written;
            await using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            {
                await content.CopyToAsync(file, ct);
                written = file.Length;
            }

            File.Move(temp, path, overwrite: false); // atomic within one volume
            return written;
        }
        catch
        {
            File.Delete(temp); // no partial objects on a failed or oversized upload
            throw;
        }
    }

    public Task<Stream> OpenReadAsync(string key, CancellationToken ct)
    {
        var path = Resolve(key);
        Stream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
        return Task.FromResult(stream);
    }

    public Task<bool> ExistsAsync(string key, CancellationToken ct) => Task.FromResult(File.Exists(Resolve(key)));

    private string Resolve(string key)
    {
        if (string.IsNullOrWhiteSpace(key) || key.Contains("..", StringComparison.Ordinal) || Path.IsPathRooted(key))
        {
            throw new ArgumentException($"Invalid blob key '{key}'.", nameof(key));
        }

        var path = Path.GetFullPath(Path.Combine(_root, key.Replace('/', Path.DirectorySeparatorChar)));
        if (!path.StartsWith(_root, StringComparison.Ordinal))
        {
            throw new ArgumentException($"Blob key '{key}' escapes the store root.", nameof(key));
        }

        return path;
    }
}
