using System;
using UnityEngine;
using UnityEngine.UI;

namespace YanyiSandpan.Presentation
{
    // 非战斗页面共用新中式宣纸与松墨古铜器物风格，保持按钮无旧圆角sprite与颜色语义不变。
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

        public static UiButton Button(UiFactory ui, Transform parent, string value, float x, float y,
            float width, float height, Action action, Color? color = null, int fontSize = 28, bool playSound = true)
        {
            Color background = color ?? BattlePalette.Jade;
            UiButton button = ui.Button(parent, value, x, y, width, height, action, background, fontSize, playSound);
            BattleTypography.Flat(button.Background);
            bool primary = background == BattlePalette.Jade || background == BattlePalette.Danger;
            UiSkin.ButtonRim(ui, button, primary);
            if (button.Rect.gameObject.GetComponent<UiButtonJuice>() == null)
                button.Rect.gameObject.AddComponent<UiButtonJuice>();
            button.Label.color = primary ? BattlePalette.Silk : BattlePalette.Ink;
            return button;
        }
    }
}
