using System;
using System.Linq;
using HarmonyLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewModdingAPI.Utilities;
using StardewValley;
using StardewValley.Menus;
using SObject = StardewValley.Object;

namespace StarSigns;

public class ModConfig
{
    public float GoodMatchGain { get; set; } = 1.25f;
    public float GoodMatchLoss { get; set; } = 0.75f;
    public float ClashGain { get; set; } = 0.75f;
    public float ClashLoss { get; set; } = 1.25f;
    public int RealignCost { get; set; } = 2000;
    public bool ShowSignsOnSocialTab { get; set; } = true;
}

public class ModEntry : Mod
{
    public const string IconAsset = "Mods/Huskyn1nja.StarSigns/Icons";

    public static ModEntry Instance;
    public static ModConfig Config;

    readonly PerScreen<CreationPanel> panel = new(() => new CreationPanel());
    readonly PerScreen<bool> needsPick = new();

    public override void Entry(IModHelper helper)
    {
        Instance = this;
        Config = helper.ReadConfig<ModConfig>();

        helper.Events.Content.AssetRequested += OnAssetRequested;
        helper.Events.Content.AssetsInvalidated += OnAssetsInvalidated;
        helper.Events.GameLoop.GameLaunched += OnGameLaunched;
        helper.Events.GameLoop.DayStarted += OnDayStarted;
        helper.Events.GameLoop.UpdateTicked += OnUpdateTicked;
        helper.Events.GameLoop.ReturnedToTitle += OnReturnedToTitle;
        helper.Events.Display.RenderedActiveMenu += OnRenderedActiveMenu;
        helper.Events.Input.ButtonPressed += OnButtonPressed;

        Patches.Apply(new Harmony(ModManifest.UniqueID));
    }

    public static string T(string key, object tokens = null)
    {
        var i18n = Instance.Helper.Translation;
        if (tokens == null)
            return i18n.Get(key).ToString();
        return i18n.Get(key, tokens).ToString();
    }

    void OnAssetRequested(object sender, AssetRequestedEventArgs e)
    {
        if (e.NameWithoutLocale.IsEquivalentTo(IconAsset))
            e.LoadFromModFile<Texture2D>("assets/zodiac.png", AssetLoadPriority.Exclusive);
        else if (e.NameWithoutLocale.IsEquivalentTo(Zodiac.DataAsset))
            e.LoadFrom(Zodiac.Defaults, AssetLoadPriority.Exclusive);
    }

    void OnAssetsInvalidated(object sender, AssetsInvalidatedEventArgs e)
    {
        if (e.NamesWithoutLocale.Any(name => name.IsEquivalentTo(Zodiac.DataAsset)))
            Zodiac.Invalidate();
    }

    void OnGameLaunched(object sender, GameLaunchedEventArgs e)
    {
        Hooks.Register();

        var cp = Helper.ModRegistry.GetApi<IContentPatcherApi>("Pathoschild.ContentPatcher");
        if (cp != null)
            Hooks.RegisterTokens(cp, ModManifest);
    }

    void OnDayStarted(object sender, DayStartedEventArgs e)
    {
        var sign = Zodiac.Get(Game1.player);
        if (sign == null)
        {
            SignBuffs.Clear(Game1.player);
            needsPick.Value = true;
            return;
        }

        SignBuffs.Apply(Game1.player, sign.Value, true);
    }

    void OnUpdateTicked(object sender, UpdateTickedEventArgs e)
    {
        panel.Value.Tick();

        if (needsPick.Value && Context.IsPlayerFree)
        {
            needsPick.Value = false;
            Game1.activeClickableMenu = new SignPickerMenu();
        }
    }

    void OnReturnedToTitle(object sender, ReturnedToTitleEventArgs e)
    {
        needsPick.Value = false;
        panel.Value.Reset();
    }

    void OnRenderedActiveMenu(object sender, RenderedActiveMenuEventArgs e)
    {
        panel.Value.Draw(e.SpriteBatch);
    }

    void OnButtonPressed(object sender, ButtonPressedEventArgs e)
    {
        bool used = false;

        if (e.Button == SButton.MouseLeft)
        {
            var pos = e.Cursor.GetScaledScreenPixels();
            used = panel.Value.Click((int)pos.X, (int)pos.Y);
        }
        else if (e.Button == SButton.LeftShoulder)
            used = panel.Value.Cycle(-1);
        else if (e.Button == SButton.RightShoulder)
            used = panel.Value.Cycle(1);

        if (used)
            Helper.Input.Suppress(e.Button);
    }
}

static class Patches
{
    static string hover;

    public static void Apply(Harmony harmony)
    {
        harmony.Patch(
            AccessTools.Method(typeof(Farmer), nameof(Farmer.changeFriendship)),
            prefix: new HarmonyMethod(typeof(Patches), nameof(Friendship)));

        harmony.Patch(
            AccessTools.Method(typeof(Farmer), nameof(Farmer.gainExperience)),
            prefix: new HarmonyMethod(typeof(Patches), nameof(Experience)));

        harmony.Patch(
            AccessTools.Method(typeof(SObject), nameof(SObject.sellToStorePrice)),
            postfix: new HarmonyMethod(typeof(Patches), nameof(SellPrice)));

        harmony.Patch(
            AccessTools.Method(typeof(SocialPage), nameof(SocialPage.draw), new[] { typeof(SpriteBatch) }),
            prefix: new HarmonyMethod(typeof(Patches), nameof(BeforeSocial)),
            postfix: new HarmonyMethod(typeof(Patches), nameof(AfterSocial)));

        harmony.Patch(
            AccessTools.Method(typeof(SocialPage), nameof(SocialPage.drawNPCSlot)),
            postfix: new HarmonyMethod(typeof(Patches), nameof(SocialSlot)));
    }

    static void Friendship(Farmer __instance, ref int __0, NPC __1)
    {
        var theirs = Zodiac.Get(__1);
        if (__0 == 0 || theirs == null)
            return;

        var config = ModEntry.Config;
        float mult = 1f;
        switch (Zodiac.MatchFor(__instance, theirs.Value))
        {
            case Match.Good:
                mult = __0 > 0 ? config.GoodMatchGain : config.GoodMatchLoss;
                break;
            case Match.Clash:
                mult = __0 > 0 ? config.ClashGain : config.ClashLoss;
                break;
        }

        __0 = (int)Math.Round(__0 * mult, MidpointRounding.AwayFromZero);
    }

    static void Experience(Farmer __instance, int __0, ref int __1)
    {
        if (!__instance.IsLocalPlayer || __0 < 0 || __0 > 4 || __1 <= 0)
            return;

        float bonus = SignBuffs.Amount(__instance, Stat.FarmingXp + __0);
        if (bonus > 0)
            __1 = (int)Math.Round(__1 * (1 + bonus));
    }

    static void SellPrice(SObject __instance, long __0, ref int __result)
    {
        if (__result <= 0)
            return;

        Stat stat;
        switch (__instance.Category)
        {
            case -75:
            case -80:
                stat = Stat.CropPrice;
                break;
            case -79 when !__instance.isSpawnedObject.Value:
                stat = Stat.CropPrice;
                break;
            case -26:
                stat = Stat.ArtisanPrice;
                break;
            case -2:
            case -12:
                stat = Stat.GemPrice;
                break;
            case -4:
                stat = Stat.FishPrice;
                break;
            default:
                return;
        }

        long seller = __0 == -1 ? Game1.player.UniqueMultiplayerID : __0;
        float bonus = 0;
        foreach (var who in Game1.getAllFarmers())
        {
            bool counts = Game1.player.useSeparateWallets ? who.UniqueMultiplayerID == seller : who.isActive();
            if (counts)
                bonus = Math.Max(bonus, SignBuffs.Amount(who, stat));
        }

        if (bonus > 0)
            __result = (int)(__result * (1 + bonus));
    }

    static void BeforeSocial()
    {
        hover = null;
    }

    static void AfterSocial(SpriteBatch __0)
    {
        if (hover != null)
            IClickableMenu.drawHoverText(__0, hover, Game1.smallFont);
    }

    static void SocialSlot(SocialPage __instance, SpriteBatch __0, int __1)
    {
        if (!ModEntry.Config.ShowSignsOnSocialTab || __1 >= __instance.sprites.Count)
            return;

        var entry = __instance.GetSocialEntry(__1);
        if (entry == null || entry.IsPlayer || entry.IsChild)
            return;

        var sign = Zodiac.Get(entry.InternalName);
        if (sign == null)
            return;

        var portrait = __instance.sprites[__1].bounds;
        var badge = new Rectangle(portrait.X + 44, portrait.Y + 36, 32, 32);
        __0.Draw(Zodiac.Texture(sign.Value), badge, Zodiac.IconSource(sign.Value), Color.White);

        if (!badge.Contains(Game1.getMouseX(), Game1.getMouseY()))
            return;

        hover = ModEntry.T("social.tooltip", new
        {
            name = entry.DisplayName,
            sign = Zodiac.Name(sign.Value),
            element = Zodiac.Element(sign.Value)
        });

        if (Zodiac.Get(Game1.player) != null)
        {
            var match = Zodiac.MatchFor(Game1.player, sign.Value);
            hover += "\n" + ModEntry.T("match." + match) + ": " + ModEntry.T("match." + match + ".desc");
        }
    }
}
