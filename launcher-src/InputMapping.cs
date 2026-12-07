namespace RockBandLauncher;

internal sealed record KeyboardActionDef(
    string Group,
    string TomlKey,
    string Label,
    Color? DotColor,
    string DefaultValue);

internal sealed record ControllerActionDef(
    string Group,
    string ActionKey,
    string Label,
    Color? DotColor,
    bool AllowAxis,
    bool GuitarOnly = false);

internal static class InputMapping
{
    public static readonly KeyboardActionDef[] GuitarKeyboardActions =
    [
        new("Guitar · Frets", "keybind_a", "Green fret", Theme.FretGreen, "1,Space"),
        new("Guitar · Frets", "keybind_b", "Red fret", Theme.FretRed, "2,Backspace"),
        new("Guitar · Frets", "keybind_y", "Yellow fret", Theme.FretYellow, "3"),
        new("Guitar · Frets", "keybind_x", "Blue fret", Theme.FretBlue, "4"),
        new("Guitar · Frets", "keybind_left_shoulder", "Orange fret", Theme.FretOrange, "5"),

        new("Guitar · Strum and effects", "keybind_dpad_up", "Strum up", null, "Up"),
        new("Guitar · Strum and effects", "keybind_dpad_down", "Strum down", null, "Down"),
        new("Guitar · Strum and effects", "keybind_rstick_right", "Whammy", null, "W"),
        new("Guitar · Strum and effects", "keybind_back", "Overdrive / Star Power", null, "Tab"),
        new("Guitar · Strum and effects", "keybind_right_shoulder", "Solo fret", null, "S"),

        new("Menu & Navigation", "keybind_start", "Start / Pause", null, "Return"),
        new("Menu & Navigation", "keybind_back", "Back / Select", null, "Tab"),
        new("Menu & Navigation", "keybind_a", "Accept (A)", Theme.FretGreen, "1,Space"),
        new("Menu & Navigation", "keybind_b", "Cancel (B)", Theme.FretRed, "2,Backspace"),
        new("Menu & Navigation", "keybind_dpad_up", "Menu up", null, "Up"),
        new("Menu & Navigation", "keybind_dpad_down", "Menu down", null, "Down"),
        new("Menu & Navigation", "keybind_dpad_left", "Menu left", null, "Left"),
        new("Menu & Navigation", "keybind_dpad_right", "Menu right", null, "Right"),
    ];

    public static readonly KeyboardActionDef[] DrumsKeyboardActions =
    [
        new("Drums · Pads & Kick", "keybind_b", "Red pad (Snare)", Theme.FretRed, "2,Backspace"),
        new("Drums · Pads & Kick", "keybind_y", "Yellow pad (Hi-Hat)", Theme.FretYellow, "3"),
        new("Drums · Pads & Kick", "keybind_x", "Blue pad (Tom)", Theme.FretBlue, "4"),
        new("Drums · Pads & Kick", "keybind_a", "Green pad (Crash)", Theme.FretGreen, "1,Space"),
        new("Drums · Pads & Kick", "keybind_left_shoulder", "Kick pedal", Theme.FretOrange, "5"),

        new("Menu & Navigation", "keybind_start", "Start / Pause", null, "Return"),
        new("Menu & Navigation", "keybind_back", "Back / Overdrive", null, "Tab"),
        new("Menu & Navigation", "keybind_a", "Accept (A)", Theme.FretGreen, "1,Space"),
        new("Menu & Navigation", "keybind_b", "Cancel (B)", Theme.FretRed, "2,Backspace"),
        new("Menu & Navigation", "keybind_dpad_up", "Menu up", null, "Up"),
        new("Menu & Navigation", "keybind_dpad_down", "Menu down", null, "Down"),
        new("Menu & Navigation", "keybind_dpad_left", "Menu left", null, "Left"),
        new("Menu & Navigation", "keybind_dpad_right", "Menu right", null, "Right"),
    ];

    public static readonly ControllerActionDef[] PhysicalActions =
    [
        new("Frets / Pads", "green", "Green fret / pad", Theme.FretGreen, true),
        new("Frets / Pads", "red", "Red fret / pad", Theme.FretRed, true),
        new("Frets / Pads", "yellow", "Yellow fret / pad", Theme.FretYellow, true),
        new("Frets / Pads", "blue", "Blue fret / pad", Theme.FretBlue, true),
        new("Frets / Pads", "orange", "Orange fret / Kick", Theme.FretOrange, true),

        new("Strum & Effects", "strum_up", "Strum up", null, true),
        new("Strum & Effects", "strum_down", "Strum down", null, true),
        new("Strum & Effects", "whammy", "Whammy bar", null, true, GuitarOnly: true),
        new("Strum & Effects", "star_power", "Overdrive / Star Power", null, true),
        new("Strum & Effects", "solo", "Solo modifier", null, true, GuitarOnly: true),

        new("Menu & Navigation", "start", "Start / Pause", null, true),
        new("Menu & Navigation", "accept", "Accept (same as Green)", null, true),
        new("Menu & Navigation", "cancel", "Cancel (same as Red)", null, true),
        new("Menu & Navigation", "menu_left", "Menu left", null, true),
        new("Menu & Navigation", "menu_right", "Menu right", null, true),
    ];

    public static Dictionary<string, string> ParseControllerBindings(string raw)
    {
        var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(raw)) return dict;

        foreach (var pair in raw.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            int eq = pair.IndexOf('=');
            if (eq <= 0) continue;
            var key = pair[..eq].Trim();
            var val = pair[(eq + 1)..].Trim();
            if (!string.IsNullOrEmpty(key) && !string.IsNullOrEmpty(val))
                dict[key] = val;
        }

        return dict;
    }

    public static string SerializeControllerBindings(Dictionary<string, string> bindings)
    {
        var parts = new List<string>();
        foreach (var def in PhysicalActions)
        {
            if (bindings.TryGetValue(def.ActionKey, out var val) && !string.IsNullOrWhiteSpace(val))
                parts.Add($"{def.ActionKey}={val}");
        }
        return string.Join(';', parts);
    }

    public static Dictionary<string, string> GetDefaultControllerBindings() => new(StringComparer.OrdinalIgnoreCase)
    {
        ["green"] = "button:0",
        ["red"] = "button:1",
        ["yellow"] = "button:3",
        ["blue"] = "button:2",
        ["orange"] = "button:4",
        ["strum_up"] = "hat:0:1",
        ["strum_down"] = "hat:0:4",
        ["star_power"] = "button:6",
        ["start"] = "button:7",
        ["menu_left"] = "hat:0:8",
        ["menu_right"] = "hat:0:2",
    };

    public static (string Slot1, string Slot2) SplitKeybindSlots(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return ("", "");

        var parts = raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        string s1 = parts.Length > 0 ? parts[0] : "";
        string s2 = parts.Length > 1 ? parts[1] : "";
        return (s1, s2);
    }

    public static string JoinKeybindSlots(string slot1, string slot2)
    {
        var list = new List<string>(2);
        if (!string.IsNullOrWhiteSpace(slot1)) list.Add(slot1.Trim());
        if (!string.IsNullOrWhiteSpace(slot2) && !string.Equals(slot2.Trim(), slot1.Trim(), StringComparison.OrdinalIgnoreCase))
            list.Add(slot2.Trim());
        return string.Join(',', list);
    }

    public static string FormatKeyForDisplay(string? keyToken)
    {
        if (string.IsNullOrWhiteSpace(keyToken))
            return "Unassigned";

        return keyToken.Trim() switch
        {
            "Up" => "↑",
            "Down" => "↓",
            "Left" => "←",
            "Right" => "→",
            "Return" => "Enter",
            "Backtick" => "`",
            "Semicolon" => ";",
            "Quote" => "'",
            "Comma" => ",",
            "Period" => ".",
            "Slash" => "/",
            "Backslash" => "\\",
            "LBracket" => "[",
            "RBracket" => "]",
            "Minus" => "-",
            "Plus" => "=",
            _ => keyToken.Trim(),
        };
    }

    public static string? KeyEventToRexToken(Keys keyCode)
    {
        // Letters A-Z
        if (keyCode >= Keys.A && keyCode <= Keys.Z)
            return keyCode.ToString();

        // Top-row digits 0-9
        if (keyCode >= Keys.D0 && keyCode <= Keys.D9)
            return ((char)('0' + (keyCode - Keys.D0))).ToString();

        // Function keys F1-F24
        if (keyCode >= Keys.F1 && keyCode <= Keys.F24)
            return keyCode.ToString();

        // Numpad 0-9
        if (keyCode >= Keys.NumPad0 && keyCode <= Keys.NumPad9)
            return $"Numpad{keyCode - Keys.NumPad0}";

        return keyCode switch
        {
            Keys.Space => "Space",
            Keys.Return => "Return",
            Keys.Back => "Backspace",
            Keys.Tab => "Tab",
            Keys.Delete => "Delete",
            Keys.Insert => "Insert",
            Keys.Home => "Home",
            Keys.End => "End",
            Keys.PageUp => "PageUp",
            Keys.PageDown => "PageDown",
            Keys.Up => "Up",
            Keys.Down => "Down",
            Keys.Left => "Left",
            Keys.Right => "Right",
            Keys.LShiftKey => "LShift",
            Keys.RShiftKey => "RShift",
            Keys.ShiftKey => "Shift",
            Keys.LControlKey => "LCtrl",
            Keys.RControlKey => "RCtrl",
            Keys.ControlKey => "Ctrl",
            Keys.LMenu => "LAlt",
            Keys.RMenu => "RAlt",
            Keys.Menu => "Alt",
            Keys.Oemtilde => "Backtick",
            Keys.OemMinus => "Minus",
            Keys.Oemplus => "Plus",
            Keys.Oemcomma => "Comma",
            Keys.OemPeriod => "Period",
            Keys.Oem1 => "Semicolon",
            Keys.Oem2 => "Slash",
            Keys.Oem5 => "Backslash",
            Keys.Oem4 => "LBracket",
            Keys.Oem6 => "RBracket",
            Keys.Oem7 => "Quote",
            Keys.Add => "NumpadPlus",
            Keys.Subtract => "NumpadMinus",
            Keys.Multiply => "NumpadStar",
            Keys.Divide => "NumpadSlash",
            Keys.Capital => "CapsLock",
            _ => null,
        };
    }
}
