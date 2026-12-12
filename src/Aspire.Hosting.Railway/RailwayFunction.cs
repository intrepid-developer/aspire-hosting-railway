using System.Text;

namespace Aspire.Hosting.Railway;

internal static class RailwayFunction
{
    // The Railway CLI checks the final command, including prefix and Base64 padding.
    private const int CommandLimit = 96 * 1024;
    private const string Prefix = "./run.sh ";

    public static void ValidatePath(string path)
    {
        if (!path.EndsWith(".ts", StringComparison.OrdinalIgnoreCase) ||
            path.Contains('\\') || path.Contains(':') || path.Any(char.IsControl) ||
            path.Split('/').Any(part => part is "" or "." or ".." || string.IsNullOrWhiteSpace(part)))
        {
            throw new InvalidOperationException("FunctionSourcePath must name a .ts file relative to the AppHost directory.");
        }
    }

    public static async Task<string> ReadCommandAsync(string? directory, string path, CancellationToken cancellationToken)
    {
        ValidatePath(path);
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        var file = directory;
        foreach (var part in path.Split('/'))
        {
            file = Path.Combine(file, part);
            if (File.GetAttributes(file).HasFlag(FileAttributes.ReparsePoint))
            {
                throw new InvalidOperationException("Railway Function source cannot be a symbolic link.");
            }
        }

        await using var stream = File.OpenRead(file);
        if (stream.Length == 0 || stream.Length > CommandLimit ||
            Prefix.Length + 4 * ((stream.Length + 2) / 3) >= CommandLimit)
        {
            throw new InvalidOperationException("Railway Function source must be nonempty and its encoded command smaller than 96 KiB.");
        }

        var bytes = new byte[stream.Length];
        await stream.ReadExactlyAsync(bytes, cancellationToken).ConfigureAwait(false);
        if (bytes.Contains((byte)0) || string.IsNullOrWhiteSpace(new UTF8Encoding(false, true).GetString(bytes)))
        {
            throw new InvalidOperationException("Expected a UTF-8 TypeScript source file.");
        }

        return Prefix + Convert.ToBase64String(bytes);
    }
}
