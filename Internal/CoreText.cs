using TrksCore.Api;
using Vintagestory.API.Common;

namespace TrksCore.Internal;

/// <summary>The texts of Core itself, from assets/trkscore/lang.</summary>
internal static class CoreText
{
    public static readonly ModTexts Texts = new(TrksCoreModSystem.ModId);

    public static string LanguageOf(Caller caller) => ModTexts.LanguageOf(caller);

    public static string In(string language, string key, params object[] args) => Texts.In(language, key, args);
}
