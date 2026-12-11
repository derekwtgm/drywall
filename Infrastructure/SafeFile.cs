namespace Drywall;

// Writes a file so an existing file at that name is either fully replaced or
// left untouched. Content goes to a hidden temporary file in the same folder
// first, then takes the target's place in one rename. A failure while writing
// never damages the previous file.
public static class SafeFile
{
    public static void Write(string path, Action<string> writeTemp, params string[] protect)
    {
        Rules.Require(!string.IsNullOrWhiteSpace(path), "Choose a file name.");
        var target = Path.GetFullPath(path);
        foreach (var p in protect.Where(p => !string.IsNullOrEmpty(p)))
        {
            var full = Path.GetFullPath(p);
            foreach (var suffix in new[] { "", "-wal", "-shm", "-journal" })
                Rules.Require(!target.Equals(full + suffix, StringComparison.OrdinalIgnoreCase),
                    "That is the app's own project database. Choose a different file name or folder.");
        }
        Rules.Require(!Directory.Exists(target), "A folder already has that name. Choose a file name.");
        var folder = Path.GetDirectoryName(target)!;
        Rules.Require(Directory.Exists(folder), "The chosen folder no longer exists.");
        var temp = Path.Combine(folder, "." + Path.GetFileName(target) + "." + Guid.NewGuid().ToString("N")[..12] + ".tmp");
        try
        {
            writeTemp(temp);
            Rules.Require(File.Exists(temp) && new FileInfo(temp).Length > 0, "Nothing was written. The previous file is unchanged.");
            try { File.Move(temp, target, overwrite: true); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                throw new ArgumentException($"Could not replace {Path.GetFileName(target)}. If it is open in another program, such as a PDF viewer, close it and try again, or choose a different name. The existing file is unchanged.", ex);
            }
        }
        finally
        {
            try { File.Delete(temp); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }
}
