using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using TrksCore.Internal;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Vintagestory.API.Server;

namespace TrksCore.Api;

/// <summary>For a setting that only counts after a restart of the server. A reload tells the admin so.</summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class NeedsRestartAttribute : Attribute;

/// <summary>One value in a settings file.</summary>
/// <param name="Path">The name in the file, with the sections in front, as in "Homes.MaxHomes".</param>
/// <param name="Type">The type of the value.</param>
/// <param name="Default">The value in a new file.</param>
/// <param name="NeedsRestart">True if a change only counts after a restart.</param>
public sealed record Setting(string Path, Type Type, object? Default, bool NeedsRestart)
{
    /// <summary>The text in the language files of the mod that describes it.</summary>
    public string TextKey => "setting-" + Path;
}

/// <summary>What Core needs to know about the settings of a mod. Use SettingsFile.</summary>
public interface ISettingsFile
{
    string FileName { get; }

    /// <summary>False if the file has a mistake.</summary>
    bool IsReadable { get; }

    /// <summary>All settings in the order of the file.</summary>
    IReadOnlyList<Setting> Settings { get; }

    /// <summary>The value that counts right now.</summary>
    object? Get(Setting setting);

    /// <summary>Reads the file again. The text is the answer for the admin.</summary>
    (bool Success, string Text) Reload(string language);
}

/// <summary>
/// The settings of a mod as a file in ModConfig. It is read when this object is created, and again with "/op-trks reload {mod}" after
/// ModCommands.UseSettings. A file with a mistake is never overwritten.
/// The class T holds the settings as properties. A property with a class of its own is a section.
/// </summary>
public sealed class SettingsFile<T> : ISettingsFile where T : class, new()
{
    private readonly ICoreServerAPI api;
    private readonly ILogger logger;
    private readonly Func<T>? createFirst;
    private readonly Action<T>? prepare;

    // What an admin wrote into the file for the next start, by path. Saving must not undo it.
    private readonly Dictionary<string, object?> waiting = new();

    /// <param name="fileName">Such as "mymod.json".</param>
    /// <param name="createFirst">Makes the settings if there is no file yet, for example from an older one.</param>
    /// <param name="prepare">Runs after each reading, before the values count.</param>
    public SettingsFile(ICoreServerAPI api, ILogger logger, string fileName, Func<T>? createFirst = null, Action<T>? prepare = null)
    {
        this.api = api;
        this.logger = logger;
        this.createFirst = createFirst;
        this.prepare = prepare;
        FileName = fileName;
        Settings = Find(typeof(T), new T(), "").ToList();
        Current = new T();
        try
        {
            Current = Read();
            Write();
            IsReadable = true;
        }
        catch (Exception e)
        {
            // Nothing is written from here on, so a file with a typo is not overwritten.
            logger.Error("Could not read {0}, using default settings.", FileName);
            logger.Error(e);
        }
    }

    public string FileName { get; }

    /// <summary>The settings that count. A reload changes this object and its sections instead of replacing them, so they can be handed on.</summary>
    public T Current { get; }

    /// <summary>False if the file has a mistake. Save does nothing then.</summary>
    public bool IsReadable { get; private set; }

    public IReadOnlyList<Setting> Settings { get; }

    /// <summary>
    /// Runs after every reload that could read the file. Gets the language and the paths of the changed settings.
    /// Can return one more line for the answer, or null.
    /// </summary>
    public System.Func<string, IReadOnlyList<string>, string?>? Reloaded { get; set; }

    public object? Get(Setting setting) => Value(Current, setting.Path);

    /// <summary>Writes the settings after a change in the game. Throws if the file cannot be written.</summary>
    /// <returns>False if the file has a mistake, which an admin has to repair first.</returns>
    public bool Save()
    {
        if (IsReadable) Write();
        return IsReadable;
    }

    /// <summary>Takes over what changed in the file. If it cannot be read, everything stays as it is.</summary>
    public (bool Success, string Text) Reload(string language)
    {
        T fresh;
        try
        {
            fresh = Read();
        }
        catch (Exception e)
        {
            // The next change in the game would overwrite what the admin is working on.
            IsReadable = false;
            logger.Warning("Could not read {0} again, the settings stay as they are: {1}", FileName, e.Message);

            // The game formats every answer once more, so braces in it would be an error.
            string reason = e.Message.Replace("<", "&lt;").Replace('{', '(').Replace('}', ')');
            return (false, CoreText.In(language, "reload-broken", FileName, reason));
        }
        IsReadable = true;

        var changed = new List<string>();
        var changedTexts = new List<string>();
        var waitingTexts = new List<string>();
        waiting.Clear();
        foreach (var setting in Settings)
        {
            object? value = Value(fresh, setting.Path);
            if (IsSame(value, Get(setting))) continue;
            if (setting.NeedsRestart)
            {
                waiting[setting.Path] = value;
                waitingTexts.Add(Describe(setting.Path, value));
                continue;
            }
            SetValue(setting.Path, value);
            changed.Add(setting.Path);
            changedTexts.Add(Describe(setting.Path, value));
        }
        logger.Notification("Settings read again. Changed: {0}. Need a restart: {1}.", ListOf(changedTexts), ListOf(waitingTexts));

        var lines = new List<string>();
        if (changedTexts.Count > 0) lines.Add(CoreText.In(language, "reload-changed", ListOf(changedTexts)));
        if (waitingTexts.Count > 0) lines.Add(CoreText.In(language, "reload-restart", ListOf(waitingTexts)));
        if (lines.Count == 0) lines.Add(CoreText.In(language, "reload-same"));
        if (Reloaded?.Invoke(language, changed) is { } more) lines.Add(more);
        return (true, string.Join('\n', lines));
    }

    private T Read()
    {
        var settings = api.LoadModConfig<T>(FileName) ?? createFirst?.Invoke() ?? new T();
        FillSections(settings);
        prepare?.Invoke(settings);
        return settings;
    }

    private void Write()
    {
        var json = JObject.FromObject(Current);
        foreach (var (path, value) in waiting) json.SelectToken(path)?.Replace(value == null ? JValue.CreateNull() : JToken.FromObject(value));
        api.StoreModConfig(new JsonObject(json), FileName);
    }

    private static IEnumerable<PropertyInfo> PropertiesOf(Type type)
        => type.GetProperties(BindingFlags.Instance | BindingFlags.Public)
            .Where(property => property is { CanRead: true, CanWrite: true } && property.GetIndexParameters().Length == 0
                && !typeof(JToken).IsAssignableFrom(property.PropertyType) && property.GetCustomAttribute<JsonIgnoreAttribute>() == null);

    private static bool IsSection(Type type) => type.IsClass && type != typeof(string) && !typeof(IEnumerable).IsAssignableFrom(type);

    /// <summary>All values below an object that is still in its default state.</summary>
    private static IEnumerable<Setting> Find(Type type, object defaults, string path)
    {
        foreach (var property in PropertiesOf(type))
        {
            string name = path + property.Name;
            object? value = property.GetValue(defaults);
            if (!IsSection(property.PropertyType)) yield return new Setting(name, property.PropertyType, value, property.GetCustomAttribute<NeedsRestartAttribute>() != null);
            else foreach (var setting in Find(property.PropertyType, value ?? Activator.CreateInstance(property.PropertyType)!, name + ".")) yield return setting;
        }
    }

    /// <summary>A section can be "null" in the file.</summary>
    private static void FillSections(object settings)
    {
        foreach (var property in PropertiesOf(settings.GetType()).Where(property => IsSection(property.PropertyType)))
        {
            if (property.GetValue(settings) is not { } section) property.SetValue(settings, section = Activator.CreateInstance(property.PropertyType)!);
            FillSections(section);
        }
    }

    private static (object Owner, PropertyInfo Property) Locate(object settings, string path)
    {
        string[] names = path.Split('.');
        foreach (string name in names[..^1]) settings = settings.GetType().GetProperty(name)!.GetValue(settings)!;
        return (settings, settings.GetType().GetProperty(names[^1])!);
    }

    private static object? Value(object settings, string path)
    {
        var (owner, property) = Locate(settings, path);
        return property.GetValue(owner);
    }

    private void SetValue(string path, object? value)
    {
        var (owner, property) = Locate(Current, path);
        property.SetValue(owner, value);
    }

    // Lists compare as text, so their order counts too.
    private static bool IsSame(object? one, object? other)
        => Equals(one, other) || one is IEnumerable && other is IEnumerable && JsonConvert.SerializeObject(one) == JsonConvert.SerializeObject(other);

    private static string Describe(string path, object? value) => value switch
    {
        string text => $"{path} = {text}",
        ICollection list => $"{path} ({list.Count})",
        bool state => $"{path} = {(state ? "true" : "false")}",
        null => $"{path} = null",
        _ => $"{path} = {Convert.ToString(value, CultureInfo.InvariantCulture)}"
    };

    private static string ListOf(List<string> settings) => settings.Count == 0 ? "-" : string.Join(", ", settings);
}
