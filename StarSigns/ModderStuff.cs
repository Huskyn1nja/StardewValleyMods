using System;
using System.Collections.Generic;
using System.Linq;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Delegates;
using StardewValley.Triggers;

namespace StarSigns;

public interface IContentPatcherApi
{
    void RegisterToken(IManifest mod, string name, Func<IEnumerable<string>> getValue);
}

static class Hooks
{
    const string Prefix = "Huskyn1nja.StarSigns_";

    public static void Register()
    {
        GameStateQuery.Register(Prefix + "PLAYER_SIGN", PlayerSign);
        GameStateQuery.Register(Prefix + "PLAYER_IN_SEASON", PlayerInSeason);
        GameStateQuery.Register(Prefix + "NPC_SIGN", NpcSign);
        GameStateQuery.Register(Prefix + "MATCH", NpcMatch);
        GameStateQuery.Register(Prefix + "CURRENT_SIGN", CurrentSign);

        TriggerActionManager.RegisterAction(Prefix + "SetSign", SetSign);
        TriggerActionManager.RegisterAction(Prefix + "OpenPicker", OpenPicker);
    }

    public static void RegisterTokens(IContentPatcherApi cp, IManifest manifest)
    {
        cp.RegisterToken(manifest, "PlayerSign", () => Token(SignId(Zodiac.Get(Game1.player))));
        cp.RegisterToken(manifest, "PlayerSignName", () => Token(SignName(Zodiac.Get(Game1.player))));
        cp.RegisterToken(manifest, "CurrentSign", () => Token(SignId(Zodiac.Today())));
        cp.RegisterToken(manifest, "CurrentSignName", () => Token(SignName(Zodiac.Today())));
    }

    static string SignId(Sign? sign) => sign?.ToString() ?? "None";

    static string SignName(Sign? sign) => sign == null ? "" : Zodiac.Name(sign.Value);

    static IEnumerable<string> Token(string value)
    {
        if (!Context.IsWorldReady)
            return null;
        if (value == "")
            return Array.Empty<string>();
        return new[] { value };
    }

    static bool AnyOf(string[] query, int start, string value)
    {
        return query.Skip(start).Any(arg => arg.Equals(value, StringComparison.OrdinalIgnoreCase));
    }

    static bool PlayerSign(string[] query, GameStateQueryContext context)
    {
        if (!ArgUtility.TryGet(query, 1, out var player, out var error))
            return GameStateQuery.Helpers.ErrorResult(query, error);

        return GameStateQuery.Helpers.WithPlayer(context.Player, player, who => AnyOf(query, 2, SignId(Zodiac.Get(who))));
    }

    static bool PlayerInSeason(string[] query, GameStateQueryContext context)
    {
        if (!ArgUtility.TryGet(query, 1, out var player, out var error))
            return GameStateQuery.Helpers.ErrorResult(query, error);

        return GameStateQuery.Helpers.WithPlayer(context.Player, player, who =>
        {
            var sign = Zodiac.Get(who);
            return sign != null && SignBuffs.InSeason(sign.Value);
        });
    }

    static bool NpcSign(string[] query, GameStateQueryContext context)
    {
        if (!ArgUtility.TryGet(query, 1, out var npc, out var error))
            return GameStateQuery.Helpers.ErrorResult(query, error);

        return AnyOf(query, 2, SignId(Zodiac.Get(npc)));
    }

    static bool NpcMatch(string[] query, GameStateQueryContext context)
    {
        if (!ArgUtility.TryGet(query, 1, out var player, out var error) || !ArgUtility.TryGet(query, 2, out var npc, out error))
            return GameStateQuery.Helpers.ErrorResult(query, error);

        return GameStateQuery.Helpers.WithPlayer(context.Player, player, who =>
        {
            var theirs = Zodiac.Get(npc);
            var match = theirs == null ? Match.Neutral : Zodiac.MatchFor(who, theirs.Value);
            return AnyOf(query, 3, match.ToString());
        });
    }

    static bool CurrentSign(string[] query, GameStateQueryContext context)
    {
        return AnyOf(query, 1, SignId(Zodiac.Today()));
    }

    static bool SetSign(string[] args, TriggerActionContext context, out string error)
    {
        if (!ArgUtility.TryGet(args, 1, out var raw, out error))
            return false;

        var sign = Zodiac.Parse(raw);
        if (sign == null)
        {
            error = $"'{raw}' isn't a star sign";
            return false;
        }

        Zodiac.Set(Game1.player, sign.Value);
        SignBuffs.Apply(Game1.player, sign.Value, false);
        return true;
    }

    static bool OpenPicker(string[] args, TriggerActionContext context, out string error)
    {
        error = null;
        Game1.activeClickableMenu = new SignPickerMenu();
        return true;
    }
}
