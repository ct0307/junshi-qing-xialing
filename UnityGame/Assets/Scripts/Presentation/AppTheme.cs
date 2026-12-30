using System;
using UnityEngine;
using UnityEngine.UI;

namespace YanyiSandpan.Presentation
{
    // 公共控件保留透明热区，按钮的视觉状态统一交给可见漆面。
    public static class AppTheme
    {
        public static Image Box(UiFactory ui, Transform parent, string name, float x, float y,
            float width, float height, Color color, bool round = false)
        {
            return ui.Box(parent, name, x, y, width, height, color, false);
        }

        public static Text Label(UiFactory ui, Transform parent, string value, float x, float y,
            float width, float height, int size = 26, Color? color = null,
            TextAnchor align = TextAnchor.MiddleLeft)
        {
            return ui.Label(parent, value, x, y, width, height, size, color ?? BattlePalette.Ink, align);
        }

        public static Text Title(UiFactory ui, Transform parent, string value, float x, float y,
            float width, float height, int size, Color? color = null, TextAnchor align = TextAnchor.MiddleLeft)
        {
            Text title = Label(ui, parent, value, x, y, width, height, size, color, align);
            BattleTypography.Display(title, size);
            return title;
        }

        // 供频繁刷新的页签和战斗控件使用，不反复查找子节点。
        public static void SetFinish(UiButton button, GuijinTheme.Finish finish)
        {
            var image = button.Button.image;
            if (image != null && image != button.Background)
                image.sprite = GuijinTheme.Face(finish);
        }

        public static UiButton FactionTab(UiFactory ui, RectTransform parent, string value,
            float x, float y, float width, float height, Action action)
        {
            UiButton tab = ui.Button(parent, value, x, y, width, height, action, Color.clear);
            BattleTypography.Flat(tab.Background);
            Image line = ui.Box(tab.Rect, "阵营金线", 0, 0, width, height, Color.white, false);
            line.transform.SetAsFirstSibling();
            tab.Button.targetGraphic = line;
            tab.Rect.gameObject.AddComponent<UiButtonJuice>();
            BattleTypography.Display(tab.Label, 30);
            UiFactory.Move(tab.Label.rectTransform, 8, -3);
            var shadow = tab.Label.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(.04f, .03f, .015f, .92f);
            shadow.effectDistance = new Vector2(1, -1.5f);
            return tab;
        }

        public static void MarkFaction(UiButton tab, bool selected)
        {
            SetFinish(tab, selected ? GuijinTheme.Finish.SelectedTab : GuijinTheme.Finish.Tab);
            tab.Label.color = selected ? InkWash.Gold : InkWash.Silk;
        }

        public static void SelectTab(UiButton button, bool selected)
        {
            SetFinish(button, selected ? GuijinTheme.Finish.Jade : GuijinTheme.Finish.Ink);
        }

        public static UiButton Button(UiFactory ui, Transform parent, string value, float x, float y,
            float width, float height, Action action, Color? color = null, int fontSize = 28, bool playSound = true)
        {
            Color background = color ?? BattlePalette.Jade;
            UiButton button = ui.Button(parent, value, x, y, width, height, action, background, fontSize, playSound);
            BattleTypography.Flat(button.Background);
            bool isDanger = background == BattlePalette.Danger;
            bool isJade = background == BattlePalette.Jade;
            bool isInk = background == InkWash.Ink || background == InkWash.Glass;
            bool isMist = background == BattlePalette.Copper || background == BattlePalette.Mist || background == BattlePalette.Silk || background == BattlePalette.Card;
            bool darkSurface = isDanger || isJade || isInk;
            bool primary = isJade || isDanger;
            if (background.a > .05f && width >= 64f && height >= 32f && button.Rect.Find("器物漆金面") == null)
            {
                string skinPath = isDanger ? UiSkin.BtnCrimson9Slice
                    : isJade ? UiSkin.BtnJade9Slice
                    : isInk ? UiSkin.BtnInk9Slice
                    : isMist ? UiSkin.BtnMist9Slice
                    : null;
                if (skinPath != null)
                {
                    Image skin = UiSkin.ApplyButtonSkin(ui, button, skinPath, 1.15f);
                    if (skin != null) button.Background.color = new Color(background.r, background.g, background.b, .01f);
                }
                else
                {
                    UiSkin.ButtonRim(ui, button, primary);
                }
            }
            else
            {
                UiSkin.ButtonRim(ui, button, primary);
            }
            if (button.Rect.gameObject.GetComponent<UiButtonJuice>() == null)
                button.Rect.gameObject.AddComponent<UiButtonJuice>();
            button.Label.color = isInk ? InkWash.Gold : primary ? InkWash.Silk : BattlePalette.Ink;
            if (fontSize >= 26) BattleTypography.Display(button.Label, fontSize);
            if (darkSurface && button.Label.GetComponent<Shadow>() == null)
            {
                Shadow sh = button.Label.gameObject.AddComponent<Shadow>();
                sh.effectColor = new Color(.06f, .03f, .02f, .76f);
                sh.effectDistance = new Vector2(1.5f, -1.5f);
            }
            return button;
        }
    }
}
