namespace WindowsBar.Native;

/// <summary>Windows пишет путь программы с кодом папки в начале: {6D80...}\7-Zip\7zFM.exe.</summary>
static class KnownFolders
{
    static readonly (string Path, string Code)[] All = new[]
    {
        (Environment.SpecialFolder.ProgramFiles, "{6D809377-6AF0-444B-8957-A3773F02200E}"),
        (Environment.SpecialFolder.ProgramFilesX86, "{7C5A40EF-A0FB-4BFC-874A-C0F2E0B9FA8E}"),
        (Environment.SpecialFolder.System, "{1AC14E77-02E7-4E5D-B744-2EB1AE5198B7}"),
        (Environment.SpecialFolder.SystemX86, "{D65231B0-B2F1-4857-A4CE-A8E7C6EA7D27}"),
        (Environment.SpecialFolder.Windows, "{F38BF404-1D43-42F2-9305-67DE0B28FC23}"),
    }.Select(f => (Environment.GetFolderPath(f.Item1), f.Item2)).ToArray();

    public static string Encode(string path)
    {
        foreach (var (folder, code) in All)
            if (path.StartsWith(folder + "\\", StringComparison.OrdinalIgnoreCase)) return code + path[folder.Length..];
        return path;
    }

    /// <summary>null - это не путь, а ид программы.</summary>
    public static string? Decode(string id)
    {
        foreach (var (folder, code) in All)
            if (id.StartsWith(code, StringComparison.OrdinalIgnoreCase)) return folder + id[code.Length..];
        return id.Length > 2 && id[1] == ':' ? id : null;
    }
}
