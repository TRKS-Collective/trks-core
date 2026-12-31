using System;
using System.Collections.Generic;
using TrksCore.Api;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Server;

namespace TrksCore.Internal;

/// <summary>"/op-trks updates on|off" switches the update check while the server runs, and saves it.</summary>
internal sealed class UpdateSwitch : IDisposable
{
    private const string Area = "updates", On = "on", Off = "off";

    private readonly SettingsFile<CoreConfig> settings;
    private readonly ModList mods;
    private readonly UpdateCheck check;
    private readonly ILogger logger;

    public UpdateSwitch(ICoreServerAPI api, SettingsFile<CoreConfig> settings, ModList mods, ILogger logger)
    {
        this.settings = settings;
        this.mods = mods;
        this.logger = logger;
        check = new UpdateCheck(api, logger, mods.SetPublishedMods);
        Apply();
    }

    /// <summary>Starts or stops the check, as the settings say.</summary>
    public void Apply()
    {
        if (settings.Current.UpdateCheck) check.Start();
        else if (check.Stop()) mods.ForgetPublishedMods();
    }

    public void Register(ModCommands commands)
    {
        var command = commands.AddAdmin(Area, (_, arguments) => arguments.Length > 0 ? [] : [KeyValuePair.Create(On, ""), KeyValuePair.Create(Off, "")]);
        command?.WithDescription(CoreText.In(Lang.CurrentLocale, "help-op-" + Area))
            .RequiresPrivilege(Privilege.controlserver)
            .WithArgs(commands.Api.ChatCommands.Parsers.OptionalWord($"{On}|{Off}"))
            .HandleWith(Handle);
    }

    public void Dispose() => check.Dispose();

    private TextCommandResult Handle(TextCommandCallingArgs args)
    {
        string Text(string key, params object[] values) => CoreText.In(CoreText.LanguageOf(args.Caller), key, values);

        string word = args.Parsers[0].IsMissing ? "" : (args[0] as string ?? "").Trim().ToLowerInvariant();
        if (word == "") return TextCommandResult.Success(Text(settings.Current.UpdateCheck ? "updates-is-on" : "updates-is-off"));
        if (word is not (On or Off)) return TextCommandResult.Error(Text("updates-which"));

        bool before = settings.Current.UpdateCheck;
        settings.Current.UpdateCheck = word == On;
        try
        {
            if (!settings.Save())
            {
                settings.Current.UpdateCheck = before;
                return TextCommandResult.Error(Text("console-config", settings.FileName));
            }
        }
        catch (Exception e)
        {
            settings.Current.UpdateCheck = before;
            logger.Error("Could not save {0}, the change was undone.", settings.FileName);
            logger.Error(e);
            return TextCommandResult.Error(Text("updates-not-saved", settings.FileName));
        }
        Apply();
        logger.Audit("{0} switched the update check {1}.", args.Caller.GetName(), word);
        return TextCommandResult.Success(Text(word == On ? "updates-on" : "updates-off"));
    }
}
