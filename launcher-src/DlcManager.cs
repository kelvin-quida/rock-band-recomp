using System.Buffers.Binary;
using System.Text;

namespace RockBandLauncher;

internal sealed class DlcPackageItem
{
    public required string FilePath { get; init; }
    public required string DisplayName { get; init; }
    public required string PackageType { get; init; }
    public required uint ContentType { get; init; }
    public required uint TitleId { get; init; }
    public required long SizeBytes { get; init; }
    public required bool Exists { get; init; }
    public bool Enabled { get; set; }

    public string ContentTypeLabel => ContentType switch
    {
        0x00000002 => "Marketplace DLC",
        0x00000001 => "CON (SavedGame type)",
        _ => $"0x{ContentType:X8}",
    };

    public string SizeLabel
    {
        get
        {
            if (!Exists)
                return "Missing";
            double mb = SizeBytes / (1024.0 * 1024.0);
            return mb >= 1024.0 ? $"{mb / 1024.0:F2} GB" : $"{mb:F1} MB";
        }
    }
}

internal sealed class DlcManager
{
    public const uint RockBandTitleId = 0x45410829;
    private const string DisabledPrefix = "# disabled: ";

    private readonly string _gameDir;
    private readonly TomlConfig _config;

    public List<DlcPackageItem> Packages { get; } = [];

    public DlcManager(string gameDir, TomlConfig config)
    {
        _gameDir = gameDir;
        _config = config;
    }

    public string GetContentPackagesPath()
    {
        string userDataRoot = _config.GetString("user_data_root", "userdata");
        if (string.IsNullOrWhiteSpace(userDataRoot))
            userDataRoot = "userdata";

        string resolvedRoot = Path.IsPathRooted(userDataRoot)
            ? userDataRoot
            : Path.GetFullPath(Path.Combine(_gameDir, userDataRoot));

        return Path.Combine(resolvedRoot, "0000000000000000", "45410829", "content_packages.txt");
    }

    public void Load()
    {
        Packages.Clear();
        string listPath = GetContentPackagesPath();
        if (!File.Exists(listPath))
            return;

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string rawLine in File.ReadAllLines(listPath, Encoding.UTF8))
        {
            string line = rawLine.Trim();
            if (string.IsNullOrEmpty(line))
                continue;

            bool enabled = true;
            if (line.StartsWith(DisabledPrefix, StringComparison.OrdinalIgnoreCase))
            {
                enabled = false;
                line = line[DisabledPrefix.Length..].Trim();
            }
            else if (line.StartsWith('#'))
            {
                continue;
            }

            if (string.IsNullOrEmpty(line) || !seen.Add(line))
                continue;

            var item = InspectPackage(line, enabled) ?? new DlcPackageItem
            {
                FilePath = line,
                DisplayName = Path.GetFileName(line),
                PackageType = "Missing",
                ContentType = 0,
                TitleId = 0,
                SizeBytes = 0,
                Exists = File.Exists(line),
                Enabled = enabled,
            };
            Packages.Add(item);
        }
    }

    public void Save()
    {
        var lines = new List<string>
        {
            "# Rock Band (45410829) DLC packages — managed by RockBandLauncher",
            "# One absolute STFS package path per line (UTF-8).",
        };

        foreach (var pkg in Packages)
        {
            lines.Add(pkg.Enabled ? pkg.FilePath : $"{DisabledPrefix}{pkg.FilePath}");
        }

        var utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
        string listPath = GetContentPackagesPath();
        WriteListFile(listPath, lines, utf8NoBom);

        // rex_app defaults user_data_root to Documents/rockband1 when --user_data_root is not passed on CLI.
        string defaultUserDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "rockband1", "0000000000000000", "45410829", "content_packages.txt");
        if (!string.Equals(Path.GetFullPath(listPath), Path.GetFullPath(defaultUserDir), StringComparison.OrdinalIgnoreCase))
        {
            WriteListFile(defaultUserDir, lines, utf8NoBom);
        }
    }

    private static void WriteListFile(string path, List<string> lines, Encoding encoding)
    {
        string? dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);
        File.WriteAllLines(path, lines, encoding);
    }

    public (int Added, int SkippedExisting, int SkippedOther) AddFolder(string folderPath)
    {
        int added = 0, skippedExisting = 0, skippedOther = 0;
        var existing = new HashSet<string>(Packages.Select(p => p.FilePath), StringComparer.OrdinalIgnoreCase);

        foreach (string file in EnumerateFilesSafe(folderPath))
        {
            if (existing.Contains(file))
            {
                skippedExisting++;
                continue;
            }

            var item = InspectPackage(file, enabled: true);
            if (item is null || item.TitleId != RockBandTitleId)
            {
                skippedOther++;
                continue;
            }

            Packages.Add(item);
            existing.Add(file);
            added++;
        }

        if (added > 0)
            Save();

        return (added, skippedExisting, skippedOther);
    }

    public (int Added, int SkippedExisting, int SkippedOther) AddFiles(IEnumerable<string> filePaths)
    {
        int added = 0, skippedExisting = 0, skippedOther = 0;
        var existing = new HashSet<string>(Packages.Select(p => p.FilePath), StringComparer.OrdinalIgnoreCase);

        foreach (string file in filePaths)
        {
            if (existing.Contains(file))
            {
                skippedExisting++;
                continue;
            }

            var item = InspectPackage(file, enabled: true);
            if (item is null || item.TitleId != RockBandTitleId)
            {
                skippedOther++;
                continue;
            }

            Packages.Add(item);
            existing.Add(file);
            added++;
        }

        if (added > 0)
            Save();

        return (added, skippedExisting, skippedOther);
    }

    public static DlcPackageItem? InspectPackage(string filePath, bool enabled)
    {
        try
        {
            var info = new FileInfo(filePath);
            if (!info.Exists || info.Length < 0x520)
                return null;

            Span<byte> header = stackalloc byte[0x520];
            using (var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                int read = 0;
                while (read < header.Length)
                {
                    int n = fs.Read(header[read..]);
                    if (n == 0)
                        return null;
                    read += n;
                }
            }

            string magic = Encoding.ASCII.GetString(header[..4]);
            string? packageType = magic switch
            {
                "CON " => "CON",
                "LIVE" => "LIVE",
                "PIRS" => "PIRS",
                _ => null,
            };
            if (packageType is null)
                return null;

            uint contentType = BinaryPrimitives.ReadUInt32BigEndian(header.Slice(0x344, 4));
            uint titleId = BinaryPrimitives.ReadUInt32BigEndian(header.Slice(0x360, 4));

            string displayName = Encoding.BigEndianUnicode.GetString(header.Slice(0x411, 256));
            int nul = displayName.IndexOf('\0');
            if (nul >= 0)
                displayName = displayName[..nul];
            displayName = displayName.Trim();
            if (string.IsNullOrEmpty(displayName))
                displayName = info.Name;

            return new DlcPackageItem
            {
                FilePath = info.FullName,
                DisplayName = displayName,
                PackageType = packageType,
                ContentType = contentType,
                TitleId = titleId,
                SizeBytes = info.Length,
                Exists = true,
                Enabled = enabled,
            };
        }
        catch
        {
            return null;
        }
    }

    private static IEnumerable<string> EnumerateFilesSafe(string root)
    {
        var stack = new Stack<string>();
        stack.Push(root);
        while (stack.Count > 0)
        {
            string dir = stack.Pop();
            string[] files;
            try
            {
                files = Directory.GetFiles(dir);
            }
            catch
            {
                continue;
            }

            foreach (string f in files)
                yield return f;

            try
            {
                foreach (string sub in Directory.GetDirectories(dir))
                    stack.Push(sub);
            }
            catch
            {
                // Skip inaccessible subdirectories
            }
        }
    }
}
