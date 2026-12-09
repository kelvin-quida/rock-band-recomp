using System.Globalization;
using System.Text.RegularExpressions;

namespace RockBandLauncher;

internal sealed class TomlConfig
{
    private readonly List<string> _lines;

    private TomlConfig(List<string> lines)
    {
        _lines = lines;
    }

    public static TomlConfig Load(string path)
    {
        if (!File.Exists(path))
            return new TomlConfig([]);

        return new TomlConfig([.. File.ReadAllLines(path)]);
    }

    public void Save(string path)
    {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        File.WriteAllLines(path, _lines);
    }

    public string GetString(string key, string defaultValue = "")
    {
        var raw = GetRawValue(key);
        if (raw is null)
            return defaultValue;

        if (raw.Length >= 2 && raw.StartsWith('"') && raw.EndsWith('"'))
            return raw[1..^1].Replace("\\\"", "\"").Replace("\\\\", "\\");

        return raw;
    }

    public bool GetBool(string key, bool defaultValue = false)
    {
        var raw = GetRawValue(key);
        if (raw is null)
            return defaultValue;

        if (bool.TryParse(raw, out var result))
            return result;

        return defaultValue;
    }

    public int GetInt(string key, int defaultValue = 0)
    {
        var raw = GetRawValue(key);
        if (raw is null)
            return defaultValue;

        if (int.TryParse(raw, out var result))
            return result;

        return defaultValue;
    }

    public double GetDouble(string key, double defaultValue = 0.0)
    {
        var raw = GetRawValue(key);
        if (raw is null)
            return defaultValue;

        if (double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var result))
            return result;

        return defaultValue;
    }

    public void SetString(string key, string value)
    {
        var escaped = value.Replace("\\", "/").Replace("\"", "\\\"");
        SetRawValue(key, $"\"{escaped}\"");
    }

    public void SetBool(string key, bool value)
    {
        SetRawValue(key, value ? "true" : "false");
    }

    public void SetInt(string key, int value)
    {
        SetRawValue(key, value.ToString(CultureInfo.InvariantCulture));
    }

    public void SetDouble(string key, double value)
    {
        SetRawValue(key, value.ToString("0.0###", CultureInfo.InvariantCulture));
    }

    private string? GetRawValue(string key)
    {
        var index = FindTopLevelKeyLine(key);
        if (index < 0)
            return null;

        var line = _lines[index];
        var eq = line.IndexOf('=');
        if (eq < 0)
            return null;

        var rhs = line[(eq + 1)..].Trim();
        return StripInlineComment(rhs).Trim();
    }

    private void SetRawValue(string key, string formattedValue)
    {
        var newLine = $"{key} = {formattedValue}";
        var index = FindTopLevelKeyLine(key);
        if (index >= 0)
        {
            _lines[index] = newLine;
            return;
        }

        // Insert before the first [section] header so it stays at top-level.
        var insertAt = _lines.FindIndex(l => l.TrimStart().StartsWith('['));
        if (insertAt >= 0)
        {
            _lines.Insert(insertAt, newLine);
        }
        else
        {
            _lines.Add(newLine);
        }
    }

    private int FindTopLevelKeyLine(string key)
    {
        var pattern = new Regex($"^\\s*{Regex.Escape(key)}\\s*=");
        for (int i = 0; i < _lines.Count; i++)
        {
            var trimmed = _lines[i].TrimStart();
            if (trimmed.StartsWith('['))
                break; // Reached a [section]; stop searching top-level keys.

            if (trimmed.StartsWith('#') || string.IsNullOrWhiteSpace(trimmed))
                continue;

            if (pattern.IsMatch(_lines[i]))
                return i;
        }

        return -1;
    }

    private static string StripInlineComment(string value)
    {
        bool inQuotes = false;
        for (int i = 0; i < value.Length; i++)
        {
            char c = value[i];
            if (c == '"' && (i == 0 || value[i - 1] != '\\'))
            {
                inQuotes = !inQuotes;
            }
            else if (c == '#' && !inQuotes)
            {
                return value[..i];
            }
        }

        return value;
    }
}
