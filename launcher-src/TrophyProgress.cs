using System.Text.Json;
using System.Text.RegularExpressions;

namespace RockBandLauncher;

internal sealed record Trophy(uint Id, string Name, string Description, int Gamerscore, string? IconPath,
    bool Unlocked);

internal sealed class TrophyProgress(string gameDir, TomlConfig config)
{
    private const string TitleId = "45410829";
    private static readonly string[] Languages =
        ["", "en", "ja", "de", "fr", "es", "it", "ko", "zh-Hant", "pt", "zh-Hans", "pl", "ru"];

    public Trophy[] Read()
    {
        // ReXGlue resolves user data before reading rockband1.toml, using the inherited environment.
        string? userRoot = Environment.GetEnvironmentVariable("REX_USER_DATA_ROOT");
        userRoot = string.IsNullOrEmpty(userRoot)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "rockband1")
            : Path.GetFullPath(userRoot, gameDir);
        string? profileRoot = Environment.GetEnvironmentVariable("REX_PROFILE_ROOT") ?? config.GetString("profile_root");
        profileRoot = string.IsNullOrEmpty(profileRoot) ? userRoot : Path.GetFullPath(profileRoot, gameDir);
        string cacheDir = Path.Combine(userRoot, "achievements");
        string? metadata = ReadRuntimeFile(Path.Combine(cacheDir, TitleId + ".info.toml"));
        if (metadata is null)
            return [];

        var unlocked = ReadUnlocks(Path.Combine(profileRoot, "achievements", TitleId + ".toml"));
        int languageId = int.TryParse(Environment.GetEnvironmentVariable("REX_USER_LANGUAGE"), out int overrideLanguage)
            ? overrideLanguage : config.GetInt("user_language", 1);
        string language = languageId > 0 && languageId < Languages.Length ? Languages[languageId] : "en";
        return ReadCatalog(metadata, cacheDir, language, unlocked);
    }

    private static Trophy[] ReadCatalog(string metadata, string cacheDir, string language, HashSet<uint> unlocked)
    {
        // ReXGlue emits one array table per achievement, with a subtable for each localized field.
        string[] entries = Regex.Split(metadata, @"(?m)^\[\[achievements\]\]\s*$");
        string defaultLanguage = ReadString(entries[0], "default_language") ?? "en";
        var trophies = new List<Trophy>();
        foreach (string entry in entries.Skip(1))
        {
            string[] sections = Regex.Split(entry, @"(?m)^\[achievements\.([a-z_]+)\]\s*$");
            if (!uint.TryParse(ReadValue(sections[0], "id"), out uint id))
                continue;

            int.TryParse(ReadValue(sections[0], "gamerscore"), out int score);
            uint.TryParse(ReadValue(sections[0], "flags"), out uint flags);
            uint.TryParse(ReadValue(sections[0], "image_id"), out uint imageId);
            bool isUnlocked = unlocked.Contains(id);
            // The XDBF show-unachieved flag controls visibility before unlock.
            bool secret = !isUnlocked && (flags & 0x8) == 0;

            string Localized(string key)
            {
                for (int i = 1; i < sections.Length; i += 2)
                {
                    if (sections[i] == key)
                        return ReadString(sections[i + 1], language) ??
                               ReadString(sections[i + 1], defaultLanguage) ?? "";
                }
                return "";
            }

            string name = secret ? "Secret trophy" : Localized("label");
            string description = secret ? "Revealed when unlocked." :
                Localized(isUnlocked ? "description" : "unachieved_description");
            if (description.Length == 0)
                description = Localized("description");

            string? iconPath = !secret && imageId != 0 && ReadValue(sections[0], "icon") is not null
                ? Path.Combine(cacheDir, TitleId, $"{imageId}.png") : null;
            trophies.Add(new Trophy(id, name.Length == 0 ? $"Trophy {id}" : name, description,
                score, iconPath, isUnlocked));
        }
        return [.. trophies];
    }

    private static HashSet<uint> ReadUnlocks(string path)
    {
        string? text = ReadRuntimeFile(path);
        if (text is null)
            return [];

        var ids = new HashSet<uint>();
        foreach (Match match in Regex.Matches(text, "(?m)^\\s*\\[unlocked\\.(\"?[0-9]+\"?)\\]"))
        {
            if (uint.TryParse(match.Groups[1].Value.Trim('"'), out uint id))
                ids.Add(id);
        }

        // Older saves have an array of IDs instead of the timed unlock tables.
        var legacy = Regex.Match(text, @"(?m)^\s*unlocked\s*=\s*\[([^\]]*)\]");
        if (legacy.Success)
        {
            string values = Regex.Replace(legacy.Groups[1].Value, @"(?m)#.*$", "");
            foreach (string value in values.Split(','))
            {
                if (uint.TryParse(value, out uint id) && id != 0)
                    ids.Add(id);
            }
        }
        return ids;
    }

    private static string? ReadValue(string section, string key)
    {
        var match = Regex.Match(section, $@"(?m)^[ \t]*{Regex.Escape(key)}[ \t]*=[ \t]*([^\r\n]*)");
        return match.Success ? match.Groups[1].Value.Trim() : null;
    }

    private static string? ReadString(string section, string key)
    {
        string? value = ReadValue(section, key);
        // The cache writer uses double-quoted strings with JSON-compatible escapes.
        return value is null ? null : JsonSerializer.Deserialize<string>(value);
    }

    private static string? ReadRuntimeFile(string path)
    {
        try
        {
            using var stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd();
        }
        catch (FileNotFoundException) when (!File.Exists(path + ".tmp"))
        {
            return null;
        }
        catch (DirectoryNotFoundException)
        {
            return null;
        }
    }
}
