using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.BellsAndWhistles;
using StardewValley.Menus;
using Source = StardewValley.Menus.CharacterCustomization.Source;

namespace StarSigns;

class CreationPanel
{
    const int Width = 280;

    CharacterCustomization menu;
    Sign? picked;
    Sign? before;
    Rectangle bounds;
    Rectangle left;
    Rectangle right;

    bool Active
    {
        get
        {
            if (menu == null)
                return false;
            return menu.source == Source.NewGame
                || menu.source == Source.HostNewFarm
                || menu.source == Source.NewFarmhand
                || menu.source == Source.Wizard;
        }
    }

    bool AtShrine => menu != null && menu.source == Source.Wizard;

    public void Tick()
    {
        var current = Game1.activeClickableMenu as CharacterCustomization;
        if (current == null && Game1.activeClickableMenu is TitleMenu)
            current = TitleMenu.subMenu as CharacterCustomization;

        if (current == menu)
            return;

        if (AtShrine)
            Commit();

        menu = current;
        picked = Zodiac.Get(Game1.player);
        before = picked;
    }

    public void Reset()
    {
        menu = null;
        picked = null;
        before = null;
    }

    public bool Click(int x, int y)
    {
        if (!Active || !bounds.Contains(x, y))
            return false;

        if (left.Contains(x, y))
            Cycle(-1);
        else if (right.Contains(x, y))
            Cycle(1);
        return true;
    }

    public bool Cycle(int dir)
    {
        if (!Active)
            return false;

        if (picked == null)
            picked = dir > 0 ? Sign.Aries : Sign.Pisces;
        else
            picked = (Sign)(((int)picked.Value + dir + 12) % 12);

        Game1.playSound("shwip");
        if (!AtShrine)
            Zodiac.Set(Game1.player, picked.Value);
        return true;
    }

    public void Draw(SpriteBatch b)
    {
        if (!Active)
            return;

        var lines = BuildLines();
        int x = Math.Max(8, menu.xPositionOnScreen - Width - 8);
        bounds = new Rectangle(x, menu.yPositionOnScreen + 96, Width, 260 + lines.Count * 28);
        IClickableMenu.drawTextureBox(b, bounds.X, bounds.Y, bounds.Width, bounds.Height, Color.White);

        int y = bounds.Y + 24;
        Centered(b, ModEntry.T("panel.title"), Game1.dialogueFont, y, Game1.textColor);
        y += 52;

        var icon = new Rectangle(bounds.Center.X - 32, y, 64, 64);
        left = new Rectangle(icon.X - 72, y + 10, 48, 44);
        right = new Rectangle(icon.Right + 24, y + 10, 48, 44);
        b.Draw(Game1.mouseCursors, left, new Rectangle(352, 495, 12, 11), Color.White);
        b.Draw(Game1.mouseCursors, right, new Rectangle(365, 495, 12, 11), Color.White);
        y += 76;

        var faded = Game1.textColor * 0.7f;
        if (picked == null)
        {
            string hint = Game1.options.gamepadControls ? "panel.gamepad" : "panel.unset.hint";
            Centered(b, "?", Game1.dialogueFont, icon.Y + 12, Game1.textColor);
            Centered(b, ModEntry.T("panel.unset"), Game1.smallFont, y, faded);
            Centered(b, ModEntry.T(hint), Game1.smallFont, y + 32, faded);
        }
        else
        {
            var sign = picked.Value;
            b.Draw(Zodiac.Texture(sign), icon, Zodiac.IconSource(sign), Color.White);
            Centered(b, Zodiac.Name(sign), Game1.dialogueFont, y, Game1.textColor);
            Centered(b, Zodiac.Dates(sign), Game1.smallFont, y + 44, Game1.textColor * 0.8f);
            y += 80;

            foreach (var (text, color) in lines)
            {
                Centered(b, text, Game1.smallFont, y, color);
                y += 28;
            }
        }

        menu.drawMouse(b);
    }

    List<(string Text, Color Color)> BuildLines()
    {
        var lines = new List<(string Text, Color Color)>();
        if (picked == null)
            return lines;

        foreach (var (text, color) in SignBuffs.Lines(picked.Value))
        {
            string wrapped = Game1.parseText(text, Game1.smallFont, Width - 56);
            foreach (var line in wrapped.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                lines.Add((line, color));
        }

        if (Game1.options.gamepadControls)
            lines.Add((ModEntry.T("panel.gamepad"), Game1.textColor * 0.7f));

        if (AtShrine && before != null && picked != before)
            lines.Add((ModEntry.T("panel.realign", new { cost = ModEntry.Config.RealignCost }), Color.DarkGoldenrod));

        return lines;
    }

    void Commit()
    {
        if (picked == null || picked == before)
            return;

        int cost = ModEntry.Config.RealignCost;
        if (before != null)
        {
            if (Game1.player.Money < cost)
            {
                Game1.addHUDMessage(new HUDMessage(ModEntry.T("realign.broke", new { cost }), HUDMessage.error_type));
                return;
            }
            Game1.player.Money -= cost;
        }

        var sign = picked.Value;
        Zodiac.Set(Game1.player, sign);
        SignBuffs.Apply(Game1.player, sign, false);
        Game1.playSound("wand");
        Game1.addHUDMessage(new HUDMessage(ModEntry.T("realign.done", new { sign = Zodiac.Name(sign) }), HUDMessage.newQuest_type));
    }

    void Centered(SpriteBatch b, string text, SpriteFont font, int y, Color color)
    {
        float x = bounds.Center.X - font.MeasureString(text).X / 2;
        Utility.drawTextWithShadow(b, text, font, new Vector2(x, y), color);
    }
}

class SignPickerMenu : IClickableMenu
{
    const int Cell = 96;
    const int OkId = 100;

    readonly List<ClickableTextureComponent> icons = new();
    ClickableTextureComponent ok;
    Sign? selected;
    Sign? hovered;

    public SignPickerMenu()
    {
        Layout();
    }

    void Layout()
    {
        width = Cell * 4 + 64;
        height = Cell * 3 + 300;
        xPositionOnScreen = (Game1.uiViewport.Width - width) / 2;
        yPositionOnScreen = (Game1.uiViewport.Height - height) / 2 + 32;

        icons.Clear();
        for (int i = 0; i < 12; i++)
        {
            var sign = (Sign)i;
            int col = i % 4;
            int row = i / 4;
            var spot = new Rectangle(xPositionOnScreen + 48 + col * Cell, yPositionOnScreen + 56 + row * Cell, 64, 64);

            icons.Add(new ClickableTextureComponent(sign.ToString(), spot, null, null, Zodiac.Texture(sign), Zodiac.IconSource(sign), 4f)
            {
                myID = i,
                leftNeighborID = col > 0 ? i - 1 : -1,
                rightNeighborID = col < 3 ? i + 1 : -1,
                upNeighborID = row > 0 ? i - 4 : -1,
                downNeighborID = row < 2 ? i + 4 : OkId
            });
        }

        var okSpot = new Rectangle(xPositionOnScreen + width - 100, yPositionOnScreen + height - 100, 64, 64);
        ok = new ClickableTextureComponent("OK", okSpot, null, null, Game1.mouseCursors, Game1.getSourceRectForStandardTileSheet(Game1.mouseCursors, 46), 1f)
        {
            myID = OkId,
            upNeighborID = 11,
            leftNeighborID = 11
        };

        allClickableComponents = new List<ClickableComponent>(icons) { ok };
        if (Game1.options.SnappyMenus)
            snapToDefaultClickableComponent();
    }

    public override void snapToDefaultClickableComponent()
    {
        int id = selected == null ? 0 : (int)selected.Value;
        currentlySnappedComponent = getComponentWithID(id);
        snapCursorToCurrentSnappedComponent();
    }

    public override void gameWindowSizeChanged(Rectangle oldBounds, Rectangle newBounds)
    {
        Layout();
    }

    public override void performHoverAction(int x, int y)
    {
        hovered = null;
        foreach (var icon in icons)
        {
            icon.tryHover(x, y, 0.4f);
            if (icon.containsPoint(x, y))
                hovered = Enum.Parse<Sign>(icon.name);
        }

        if (selected != null)
            ok.tryHover(x, y);
    }

    public override void receiveLeftClick(int x, int y, bool playSound = true)
    {
        foreach (var icon in icons)
        {
            if (icon.containsPoint(x, y))
            {
                selected = Enum.Parse<Sign>(icon.name);
                Game1.playSound("smallSelect");
                return;
            }
        }

        if (selected == null || !ok.containsPoint(x, y))
            return;

        Game1.playSound("wand");
        Zodiac.Set(Game1.player, selected.Value);
        SignBuffs.Apply(Game1.player, selected.Value, true);
        exitThisMenu(false);
    }

    public override void receiveRightClick(int x, int y, bool playSound = true)
    {
    }

    public override void draw(SpriteBatch b)
    {
        b.Draw(Game1.fadeToBlackRect, new Rectangle(0, 0, Game1.uiViewport.Width, Game1.uiViewport.Height), Color.Black * 0.5f);
        drawTextureBox(b, xPositionOnScreen, yPositionOnScreen, width, height, Color.White);
        SpriteText.drawStringWithScrollCenteredAt(b, ModEntry.T("picker.title"), xPositionOnScreen + width / 2, yPositionOnScreen - 64);

        foreach (var icon in icons)
        {
            if (selected?.ToString() == icon.name)
            {
                var glow = new Rectangle(icon.bounds.X - 10, icon.bounds.Y - 10, 84, 84);
                b.Draw(Game1.staminaRect, glow, Color.Gold * 0.55f);
            }
            icon.draw(b);
        }

        DrawInfo(b);

        var okColor = selected != null ? Color.White : Color.White * 0.3f;
        ok.draw(b, okColor, 0.88f);
        drawMouse(b);
    }

    void DrawInfo(SpriteBatch b)
    {
        int x = xPositionOnScreen + 40;
        int y = yPositionOnScreen + Cell * 3 + 68;

        var shown = hovered ?? selected;
        if (shown == null)
        {
            string hint = Game1.parseText(ModEntry.T("picker.hint"), Game1.smallFont, width - 80);
            Utility.drawTextWithShadow(b, hint, Game1.smallFont, new Vector2(x, y), Game1.textColor);
            return;
        }

        var sign = shown.Value;
        Utility.drawTextWithShadow(b, Zodiac.Name(sign), Game1.dialogueFont, new Vector2(x, y), Game1.textColor);
        Utility.drawTextWithShadow(b, Zodiac.Dates(sign) + "  -  " + Zodiac.Element(sign), Game1.smallFont, new Vector2(x, y + 48), Game1.textColor * 0.8f);
        y += 84;

        foreach (var (text, color) in SignBuffs.Lines(sign))
        {
            Utility.drawTextWithShadow(b, text, Game1.smallFont, new Vector2(x, y), color);
            y += 30;
        }
    }
}
