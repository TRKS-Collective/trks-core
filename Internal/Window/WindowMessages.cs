using System.Collections.Generic;
using ProtoBuf;

namespace TrksCore.Internal.Window;

/// <summary>Client to server: the player opened the TRKS window.</summary>
[ProtoContract]
public class WindowRequest
{
}

/// <summary>Client to server: an admin changed a setting.</summary>
[ProtoContract]
public class WindowChange
{
    [ProtoMember(1)] public string ModId { get; set; } = "";
    [ProtoMember(2)] public string Path { get; set; } = "";
    [ProtoMember(3)] public string Value { get; set; } = "";
}

/// <summary>Server to client: everything the window shows, in the language of the player.</summary>
[ProtoContract]
public class WindowContent
{
    [ProtoMember(1)] public List<WindowMod> Mods { get; set; } = new();

    /// <summary>The answer to a change, or "".</summary>
    [ProtoMember(2)] public string Answer { get; set; } = "";

    [ProtoMember(3)] public bool IsError { get; set; }

    /// <summary>True if the window has to open, because the player typed the command for it.</summary>
    [ProtoMember(4)] public bool Open { get; set; }
}

/// <summary>A TRKS mod on the server.</summary>
[ProtoContract]
public class WindowMod
{
    [ProtoMember(1)] public string Id { get; set; } = "";
    [ProtoMember(2)] public string Name { get; set; } = "";
    [ProtoMember(3)] public string Version { get; set; } = "";

    /// <summary>A newer version, or "". Only admins get it.</summary>
    [ProtoMember(4)] public string Update { get; set; } = "";

    /// <summary>Only admins get them.</summary>
    [ProtoMember(5)] public List<WindowSetting> Settings { get; set; } = new();

    /// <summary>What the mod is for, in one or two sentences.</summary>
    [ProtoMember(6)] public string About { get; set; } = "";

    /// <summary>What a player can do with the mod, and how.</summary>
    [ProtoMember(7)] public List<WindowLine> Tips { get; set; } = new();

    /// <summary>The commands that this player may use.</summary>
    [ProtoMember(8)] public List<WindowLine> Commands { get; set; } = new();

    /// <summary>All commands with all their parts and who may use them. Only admins get them.</summary>
    [ProtoMember(9)] public List<WindowLine> Rights { get; set; } = new();
}

/// <summary>A name with an explanation.</summary>
[ProtoContract]
public class WindowLine
{
    [ProtoMember(1)] public string Name { get; set; } = "";
    [ProtoMember(2)] public string Text { get; set; } = "";

    /// <summary>What a player types behind a command, or "".</summary>
    [ProtoMember(3)] public string Syntax { get; set; } = "";

    [ProtoMember(4)] public bool IsForAdmins { get; set; }

    /// <summary>The code of a hotkey that belongs to it, or "". The window shows the key that the player has set.</summary>
    [ProtoMember(5)] public string Hotkey { get; set; } = "";

    /// <summary>Who may use a command, in the list of rights.</summary>
    [ProtoMember(6)] public string Who { get; set; } = "";
}

public enum WindowSettingKind
{
    Text,
    Switch,
    Number,
    Choice
}

/// <summary>One setting of a mod.</summary>
[ProtoContract]
public class WindowSetting
{
    /// <summary>The name in the file, such as "Homes.MaxHomes".</summary>
    [ProtoMember(1)] public string Path { get; set; } = "";
    [ProtoMember(2)] public string Text { get; set; } = "";
    [ProtoMember(3)] public WindowSettingKind Kind { get; set; }
    [ProtoMember(4)] public string Value { get; set; } = "";
    [ProtoMember(5)] public List<string> Choices { get; set; } = new();

    /// <summary>What is allowed and what the default is, for the explanation at the bottom.</summary>
    [ProtoMember(6)] public string Hint { get; set; } = "";

    /// <summary>Something the admin has to know about a restart, or "".</summary>
    [ProtoMember(7)] public string Restart { get; set; } = "";

    /// <summary>The heading above it, or "" if it is in no section.</summary>
    [ProtoMember(8)] public string Section { get; set; } = "";

    /// <summary>A short name. The text explains it.</summary>
    [ProtoMember(9)] public string Name { get; set; } = "";

    /// <summary>The page it is on, or "" for the general one.</summary>
    [ProtoMember(10)] public string Group { get; set; } = "";

    /// <summary>What the player reads for each of the choices.</summary>
    [ProtoMember(11)] public List<string> ChoiceNames { get; set; } = new();

    /// <summary>What a number counts, such as "seconds", or "".</summary>
    [ProtoMember(12)] public string Unit { get; set; } = "";

    /// <summary>True if it was changed and only counts after a restart.</summary>
    [ProtoMember(13)] public bool IsWaiting { get; set; }

    /// <summary>True if it decides who may use something.</summary>
    [ProtoMember(14)] public bool IsPrivilege { get; set; }
}
