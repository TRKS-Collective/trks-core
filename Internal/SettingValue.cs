using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TrksCore.Api;
using Vintagestory.API.Server;

namespace TrksCore.Internal;

/// <summary>Turns what an admin types into the value of a setting, and back.</summary>
internal static class SettingValue
{
    private static readonly string[] Yes = ["true", "on", "1"], No = ["false", "off", "0"];

    /// <summary>True for a setting that fits into one word of a command. Lists only change in the file or with a command of the mod.</summary>
    public static bool CanBeTyped(Setting setting) => setting.Type == typeof(bool) || setting.Type == typeof(string) || IsNumber(setting);

    /// <returns>False if the setting does not allow this value.</returns>
    public static bool TryRead(ICoreServerAPI api, Setting setting, string text, out object? value)
    {
        value = null;
        if (setting.Type == typeof(bool))
        {
            bool isOn = Yes.Contains(text, StringComparer.OrdinalIgnoreCase);
            value = isOn;
            return isOn || No.Contains(text, StringComparer.OrdinalIgnoreCase);
        }
        if (setting.Type == typeof(string))
        {
            var choices = Choices(api, setting);
            value = choices.Count == 0 ? text : choices.FirstOrDefault(choice => choice.Equals(text, StringComparison.OrdinalIgnoreCase));
            return value != null;
        }

        // "2,5" is what many admins would type, but the comma means something else in .NET.
        if (!double.TryParse(text.Replace(',', '.'), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double number)) return false;
        if (number < setting.Min || number > setting.Max || IsWhole(setting) && number != Math.Floor(number)) return false;
        try
        {
            value = Convert.ChangeType(number, setting.Type, CultureInfo.InvariantCulture);
            return true;
        }
        catch (OverflowException)
        {
            return false;
        }
    }

    /// <summary>What the setting allows, for the answer to an admin.</summary>
    public static string Allowed(ICoreServerAPI api, string language, Setting setting)
    {
        if (setting.Type == typeof(bool)) return CoreText.In(language, "setting-allows-bool");
        if (setting.Type == typeof(string))
        {
            var choices = Choices(api, setting);
            return choices.Count == 0 ? CoreText.In(language, "setting-allows-text") : CoreText.In(language, "setting-allows-choice", string.Join(", ", choices));
        }
        string kind = IsWhole(setting) ? "whole" : "number";
        return (double.IsFinite(setting.Min), double.IsFinite(setting.Max)) switch
        {
            (true, true) => CoreText.In(language, $"setting-allows-{kind}-range", Show(setting.Min), Show(setting.Max)),
            (true, false) => CoreText.In(language, $"setting-allows-{kind}-min", Show(setting.Min)),
            _ => CoreText.In(language, $"setting-allows-{kind}")
        };
    }

    /// <summary>Words for the completion in the chat.</summary>
    public static IEnumerable<string> Words(ICoreServerAPI api, Setting setting)
    {
        if (setting.Type == typeof(bool)) return ["true", "false"];
        return setting.Type == typeof(string) ? Choices(api, setting) : [Show(setting.Default)];
    }

    /// <summary>As it is in the file, for a field to type in.</summary>
    public static string Raw(object? value) => value switch
    {
        bool state => state ? "true" : "false",
        _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? ""
    };

    /// <summary>As it is in the file. The game formats answers once more and reads tags, so neither braces nor tags stay in it.</summary>
    public static string Show(object? value) => value switch
    {
        string text => text.Replace("<", "&lt;").Replace('{', '(').Replace('}', ')'),
        ICollection list => $"({list.Count})",
        bool state => state ? "true" : "false",
        null => "null",
        _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? ""
    };

    /// <summary>All words that the setting allows, empty if it is no list of words.</summary>
    public static IReadOnlyList<string> Choices(ICoreServerAPI api, Setting setting)
        => setting.IsPrivilege ? Privileges(api) : setting.Choices;

    // A privilege that nobody knows would lock out everyone, also the admins.
    private static List<string> Privileges(ICoreServerAPI api)
        => Vintagestory.API.Server.Privilege.AllCodes().Concat(api.Server.Config.Roles.SelectMany(role => role.Privileges)).Distinct().Order().ToList();

    private static bool IsWhole(Setting setting) => setting.Type == typeof(int) || setting.Type == typeof(long);

    private static bool IsNumber(Setting setting) => IsWhole(setting) || setting.Type == typeof(double) || setting.Type == typeof(float);
}
