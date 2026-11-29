using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Buffs;
using StardewValley.Characters;

namespace StarSigns;

public enum Sign { Aries, Taurus, Gemini, Cancer, Leo, Virgo, Libra, Scorpio, Sagittarius, Capricorn, Aquarius, Pisces }

public enum Match { Neutral, Good, Clash }

public enum EffectType { Bonus, Perk, Drawback }

public enum Stat
{
    Farming, Fishing, Foraging, Mining, Luck, Attack, Defense, Speed, MaxEnergy, Magnetism,
    FarmingXp, FishingXp, ForagingXp, MiningXp, CombatXp,
    CropPrice, ArtisanPrice, GemPrice, FishPrice,
    Charm
}

public class SignEffect
{
    public string Id;
    public EffectType Type;
    public Stat Stat;
    public float Amount;
}

public class SignData
{
    public string DisplayName;
    public string Element;
    public Season Season;
    public int StartDay;
    public int EndDay;
    public string Texture = ModEntry.IconAsset;
    public int SpriteIndex;
    public List<SignEffect> Effects = new();
}

public static class Zodiac
{
    public const string Key = "Huskyn1nja.StarSigns/Sign";
    public const string DataAsset = "Huskyn1nja.StarSigns/Signs";

    static readonly string[] elements = { "Fire", "Earth", "Air", "Water" };
    static Dictionary<string, SignData> data;

    public static Dictionary<string, SignData> Data
    {
        get
        {
            data ??= Game1.content.Load<Dictionary<string, SignData>>(DataAsset);
            return data;
        }
    }

    public static void Invalidate() => data = null;

    public static SignData Info(Sign sign)
    {
        if (Data.TryGetValue(sign.ToString(), out var info) && info != null)
            return info;
        return Defaults()[sign.ToString()];
    }

    public static Dictionary<string, SignData> Defaults()
    {
        var signs = new Dictionary<string, SignData>();

        void Add(Sign sign, int sprite, Stat bonus, float bonusAmount, Stat perk, float perkAmount, Stat drawback, float drawbackAmount)
        {
            int i = (int)sign;
            int[] starts = { 1, 10, 19 };
            int[] ends = { 9, 18, 28 };

            signs[sign.ToString()] = new SignData
            {
                Season = (Season)(i / 3),
                StartDay = starts[i % 3],
                EndDay = ends[i % 3],
                SpriteIndex = sprite,
                Effects = new()
                {
                    new() { Id = "Bonus", Type = EffectType.Bonus, Stat = bonus, Amount = bonusAmount },
                    new() { Id = "Perk", Type = EffectType.Perk, Stat = perk, Amount = perkAmount },
                    new() { Id = "Drawback", Type = EffectType.Drawback, Stat = drawback, Amount = drawbackAmount }
                }
            };
        }

        Add(Sign.Aries, 4, Stat.Attack, 2, Stat.CombatXp, 0.25f, Stat.Defense, -2);
        Add(Sign.Taurus, 5, Stat.Farming, 1, Stat.CropPrice, 0.1f, Stat.Speed, -0.5f);
        Add(Sign.Gemini, 6, Stat.Speed, 0.5f, Stat.Foraging, 1, Stat.MaxEnergy, -15);
        Add(Sign.Cancer, 7, Stat.Fishing, 1, Stat.FishingXp, 0.25f, Stat.Mining, -1);
        Add(Sign.Leo, 3, Stat.Luck, 1, Stat.GemPrice, 0.1f, Stat.Fishing, -1);
        Add(Sign.Virgo, 2, Stat.Farming, 1, Stat.ArtisanPrice, 0.1f, Stat.Luck, -1);
        Add(Sign.Libra, 0, Stat.Luck, 1, Stat.Charm, 0, Stat.Attack, -2);
        Add(Sign.Scorpio, 1, Stat.Mining, 1, Stat.MiningXp, 0.25f, Stat.Foraging, -1);
        Add(Sign.Sagittarius, 8, Stat.Foraging, 1, Stat.ForagingXp, 0.25f, Stat.Farming, -1);
        Add(Sign.Capricorn, 9, Stat.Mining, 1, Stat.MaxEnergy, 30, Stat.Luck, -1);
        Add(Sign.Aquarius, 10, Stat.Magnetism, 64, Stat.FarmingXp, 0.25f, Stat.Fishing, -1);
        Add(Sign.Pisces, 11, Stat.Fishing, 1, Stat.FishPrice, 0.1f, Stat.Defense, -2);

        return signs;
    }

    public static Texture2D Texture(Sign sign) => Game1.content.Load<Texture2D>(Info(sign).Texture ?? ModEntry.IconAsset);

    public static Rectangle IconSource(Sign sign) => Game1.getSourceRectForStandardTileSheet(Texture(sign), Info(sign).SpriteIndex, 16, 16);

    public static Sign? FromDate(Season season, int day)
    {
        foreach (var sign in Enum.GetValues<Sign>())
        {
            var info = Info(sign);
            if (info.Season == season && day >= info.StartDay && day <= info.EndDay)
                return sign;
        }
        return null;
    }

    public static Sign? Today() => FromDate(Game1.season, Game1.dayOfMonth);

    public static Match Compare(Sign a, Sign b)
    {
        int gap = Math.Abs(a - b);
        if (gap > 6)
            gap = 12 - gap;

        if (gap == 0 || gap == 2 || gap == 4)
            return Match.Good;
        if (gap == 3 || gap == 6)
            return Match.Clash;
        return Match.Neutral;
    }

    public static Match MatchFor(Farmer who, Sign theirs)
    {
        var mine = Get(who);
        if (mine == null)
            return Match.Neutral;

        var match = Compare(mine.Value, theirs);
        if (match == Match.Neutral && SignBuffs.Has(who, Stat.Charm))
            return Match.Good;
        return match;
    }

    public static Sign? Parse(string raw)
    {
        if (Enum.TryParse(raw, true, out Sign sign) && Enum.IsDefined(sign))
            return sign;
        return null;
    }

    public static Sign? Get(Farmer who)
    {
        if (who == null || !who.modData.TryGetValue(Key, out var raw))
            return null;
        return Parse(raw);
    }

    public static void Set(Farmer who, Sign sign) => who.modData[Key] = sign.ToString();

    public static Sign? Get(NPC npc)
    {
        if (npc == null || npc is Child)
            return null;
        return Get(npc.Name);
    }

    public static Sign? Get(string name)
    {
        if (name == null || !Game1.characterData.TryGetValue(name, out var npc))
            return null;

        if (npc.CustomFields != null && npc.CustomFields.TryGetValue(Key, out var forced))
            return Parse(forced);

        if (npc.BirthSeason == null || npc.BirthDay < 1 || npc.BirthDay > 28)
            return null;

        return FromDate(npc.BirthSeason.Value, npc.BirthDay);
    }

    public static string Name(Sign sign) => Info(sign).DisplayName ?? ModEntry.T("sign." + sign);

    public static string Element(Sign sign) => Info(sign).Element ?? ModEntry.T("element." + elements[(int)sign % 4]);

    public static string Dates(Sign sign)
    {
        var info = Info(sign);
        return ModEntry.T("dates", new { season = ModEntry.T("season." + info.Season), start = info.StartDay, end = info.EndDay });
    }
}

public static class SignBuffs
{
    const string MainId = "Huskyn1nja.StarSigns_Sign";
    const string SurgeId = "Huskyn1nja.StarSigns_Surge";

    static readonly Color goodColor = new(40, 110, 40);
    static readonly Color badColor = new(150, 40, 40);
    static readonly Color seasonColor = new(70, 60, 140);

    static bool IsBuff(SignEffect effect) => effect.Stat <= Stat.Magnetism;

    public static bool InSeason(Sign sign) => Zodiac.Today() == sign;

    public static bool Has(Farmer who, Stat stat)
    {
        var sign = Zodiac.Get(who);
        return sign != null && Zodiac.Info(sign.Value).Effects.Any(e => e.Stat == stat);
    }

    public static float Amount(Farmer who, Stat stat)
    {
        var sign = Zodiac.Get(who);
        if (sign == null)
            return 0;

        bool doubled = InSeason(sign.Value);
        float total = 0;
        foreach (var effect in Zodiac.Info(sign.Value).Effects)
        {
            if (effect.Stat != stat)
                continue;
            bool boost = doubled && effect.Type != EffectType.Drawback;
            total += boost ? effect.Amount * 2 : effect.Amount;
        }
        return total;
    }

    public static void Apply(Farmer who, Sign sign, bool announce)
    {
        var effects = Zodiac.Info(sign).Effects;
        string name = Zodiac.Name(sign);

        string desc = BuffText(ModEntry.T("buff.desc"), effects, 1);
        who.applyBuff(Make(MainId, sign, name, desc, effects));

        who.buffs.Remove(SurgeId);
        if (!InSeason(sign))
            return;

        var boosts = effects.Where(e => e.Type != EffectType.Drawback).ToList();
        string surgeName = ModEntry.T("surge.name", new { sign = name });
        string surgeDesc = BuffText(ModEntry.T("surge.desc", new { sign = name }), boosts.Where(e => e.Stat != Stat.Charm), 2);
        who.applyBuff(Make(SurgeId, sign, surgeName, surgeDesc, boosts));

        if (announce && Game1.dayOfMonth == Zodiac.Info(sign).StartDay)
            Game1.addHUDMessage(new HUDMessage(ModEntry.T("surge.hud", new { sign = name }), HUDMessage.newQuest_type));
    }

    public static void Clear(Farmer who)
    {
        who.buffs.Remove(MainId);
        who.buffs.Remove(SurgeId);
    }

    public static List<(string Text, Color Color)> Lines(Sign sign)
    {
        var lines = new List<(string Text, Color Color)>();
        foreach (var effect in Zodiac.Info(sign).Effects)
            lines.Add((Describe(effect, 1), effect.Type == EffectType.Drawback ? badColor : goodColor));

        lines.Add((ModEntry.T("surge.line"), seasonColor));
        return lines;
    }

    static string BuffText(string desc, IEnumerable<SignEffect> effects, float mult)
    {
        var lines = new List<string> { desc };
        foreach (var effect in effects)
        {
            if (!IsBuff(effect))
                lines.Add(Describe(effect, mult));
        }
        return string.Join("\n", lines);
    }

    static string Describe(SignEffect effect, float mult)
    {
        if (effect.Stat == Stat.Charm)
            return ModEntry.T("stat.Charm");

        float value = effect.Amount * mult;
        string amount = IsBuff(effect) ? value.ToString() : (value * 100).ToString("0") + "%";
        if (value > 0)
            amount = "+" + amount;

        return ModEntry.T("stat.line", new { amount, stat = ModEntry.T("stat." + effect.Stat) });
    }

    static Buff Make(string id, Sign sign, string name, string desc, IEnumerable<SignEffect> effects)
    {
        var fx = new BuffEffects();
        foreach (var effect in effects)
        {
            if (!IsBuff(effect))
                continue;

            var field = effect.Stat switch
            {
                Stat.Farming => fx.FarmingLevel,
                Stat.Fishing => fx.FishingLevel,
                Stat.Foraging => fx.ForagingLevel,
                Stat.Mining => fx.MiningLevel,
                Stat.Luck => fx.LuckLevel,
                Stat.Attack => fx.Attack,
                Stat.Defense => fx.Defense,
                Stat.Speed => fx.Speed,
                Stat.MaxEnergy => fx.MaxStamina,
                _ => fx.MagneticRadius
            };
            field.Value += effect.Amount;
        }

        return new Buff(id, "Huskyn1nja.StarSigns", ModEntry.T("panel.title"), Buff.ENDLESS,
            Zodiac.Texture(sign), Zodiac.Info(sign).SpriteIndex, fx, false, name, desc);
    }
}
