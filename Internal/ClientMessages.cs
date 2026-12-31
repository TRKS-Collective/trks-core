using System.Collections.Generic;
using ProtoBuf;

namespace TrksCore.Internal;

/// <summary>Client to server, once after joining: the mods in this game that use Core.</summary>
[ProtoContract]
public class ClientHello
{
    [ProtoMember(1)] public List<string> Mods { get; set; } = new();
}

/// <summary>Server to client as the answer: commands without the slash that also work with a dot.</summary>
[ProtoContract]
public class ServerCommands
{
    [ProtoMember(1)] public List<string> Names { get; set; } = new();
}
