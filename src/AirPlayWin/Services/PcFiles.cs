namespace AirPlayWin.Services;

public sealed record FsEntry(string Name, bool IsDir, long Size, DateTime Modified);
public sealed record FsPlace(string Name, string Path, string Kind);

/// <summary>Browsing the PC's disks from the phone (remote-control permission required).</summary>
public static class PcFiles
{
    /// <summary>Start page: user folders and drives.</summary>
    public static List<FsPlace> Places()
    {
        var list = new List<FsPlace>();
        void Add(string name, Environment.SpecialFolder f, string kind)
        {
            string p = Environment.GetFolderPath(f);
            if (!string.IsNullOrEmpty(p) && Directory.Exists(p)) list.Add(new FsPlace(name, p, kind));
        }
        Add("Escritorio", Environment.SpecialFolder.DesktopDirectory, "desktop");
        Add("Documentos", Environment.SpecialFolder.MyDocuments, "docs");
        string downloads = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        if (Directory.Exists(downloads)) list.Add(new FsPlace("Descargas", downloads, "downloads"));
        Add("Imágenes", Environment.SpecialFolder.MyPictures, "pictures");
        Add("Vídeos", Environment.SpecialFolder.MyVideos, "videos");
        Add("Música", Environment.SpecialFolder.MyMusic, "music");
        foreach (var d in DriveInfo.GetDrives().Where(d => d.IsReady && d.DriveType is DriveType.Fixed or DriveType.Removable or DriveType.Network))
        {
            string label = "";
            try { label = d.VolumeLabel; } catch (Exception) { }
            list.Add(new FsPlace(string.IsNullOrEmpty(label) ? $"Disco ({d.Name.TrimEnd('\\')})" : $"{label} ({d.Name.TrimEnd('\\')})", d.RootDirectory.FullName, "drive"));
        }
        return list;
    }

    /// <summary>Folder contents (folders first). Hidden and system entries are skipped.</summary>
    public static List<FsEntry> List(string path)
    {
        var dir = new DirectoryInfo(Normalize(path));
        var opts = new EnumerationOptions { IgnoreInaccessible = true, AttributesToSkip = FileAttributes.Hidden | FileAttributes.System, RecurseSubdirectories = false };
        var dirs = dir.EnumerateDirectories("*", opts).Select(d => new FsEntry(d.Name, true, 0, d.LastWriteTime));
        var files = dir.EnumerateFiles("*", opts).Select(f => new FsEntry(f.Name, false, f.Length, f.LastWriteTime));
        return dirs.OrderBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase)
            .Concat(files.OrderBy(f => f.Name, StringComparer.CurrentCultureIgnoreCase))
            .Take(2000).ToList();
    }

    /// <summary>Absolute, normalized path; throws on relative paths or device names.</summary>
    public static string Normalize(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !System.IO.Path.IsPathFullyQualified(path) || path.StartsWith(@"\\.\") || path.StartsWith(@"\\?\"))
            throw new ArgumentException("Ruta no válida.");
        return System.IO.Path.GetFullPath(path);
    }

    public static string? Parent(string path)
    {
        var parent = Directory.GetParent(Normalize(path));
        return parent?.FullName;
    }

    /// <summary>Unique destination for an upload into <paramref name="folder"/>.</summary>
    public static string UploadTarget(string folder, string fileName)
    {
        string dir = Normalize(folder);
        if (!Directory.Exists(dir)) throw new DirectoryNotFoundException();
        string name = string.Concat(System.IO.Path.GetFileName(fileName).Where(c => !System.IO.Path.GetInvalidFileNameChars().Contains(c))).Trim();
        if (name.Length == 0 || name is "." or "..") throw new ArgumentException("Nombre no válido.");
        string target = System.IO.Path.Combine(dir, name);
        string stem = System.IO.Path.GetFileNameWithoutExtension(name), ext = System.IO.Path.GetExtension(name);
        for (int i = 2; File.Exists(target) || Directory.Exists(target); i++)
            target = System.IO.Path.Combine(dir, $"{stem} ({i}){ext}");
        return target;
    }
}
