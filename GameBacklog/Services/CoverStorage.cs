namespace GameBacklog.Services;

public static class CoverStorage
{
    public static string CoversDirectory { get; } = Path.Combine(FileSystem.AppDataDirectory, "covers");

    public static async Task<string> SaveAsync(Stream source, string extension)
    {
        Directory.CreateDirectory(CoversDirectory);

        var targetPath = Path.Combine(CoversDirectory, $"{Guid.NewGuid()}{extension}");
        await using var target = File.Create(targetPath);
        await source.CopyToAsync(target);
        return targetPath;
    }

    public static void Delete(string? path)
    {
        if (string.IsNullOrEmpty(path) || !IsStoredCover(path) || !File.Exists(path))
            return;

        try
        {
            File.Delete(path);
        }
        catch (IOException)
        {
        }
    }

    private static bool IsStoredCover(string path) =>
        Path.GetFullPath(path).StartsWith(Path.GetFullPath(CoversDirectory), StringComparison.OrdinalIgnoreCase);
}
