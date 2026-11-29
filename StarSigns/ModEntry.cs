using System.Linq;
using HarmonyLib;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewModdingAPI.Utilities;
using StardewValley;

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
