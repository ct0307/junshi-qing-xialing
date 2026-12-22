using UnityEngine;
using UnityEngine.UI;

namespace YanyiSandpan.Presentation
{
    // 战斗页用宋体承载标题和姓名，操作说明继续使用现有黑体。
    public static class BattleTypography
    {
        private static Font displayFont;

        public static Font DisplayFont
        {
            get
            {
                if (displayFont == null) displayFont = Resources.Load<Font>("Game/Fonts/ChineseDisplay");
                return displayFont;
            }
        }

        public static Font CalligraphyFont
        {
            get
            {
                // 全站标题统一采用端庄清雅的宋体 DisplayFont，避免粗圆手写体破坏水墨绘卷气质。
                return DisplayFont;
            }
        }

        public static void Display(Text label, int size)
        {
            if (DisplayFont != null) label.font = DisplayFont;
            label.fontSize = size;
            label.fontStyle = FontStyle.Normal;
            // 更换字体后重新按字形行高留白，不能沿用黑体的行框估计。
            float width = label.rectTransform.rect.width;
            var settings = label.GetGenerationSettings(new Vector2(width, 0));
            settings.horizontalOverflow = HorizontalWrapMode.Overflow;
            float height = label.cachedTextGeneratorForLayout.GetPreferredHeight("守关", settings) / label.pixelsPerUnit;
            label.rectTransform.sizeDelta = new Vector2(width, Mathf.Max(label.rectTransform.rect.height, Mathf.Ceil(height) + 2));
        }

        public static void HeroTitle(Text label, int size, bool withOutline = true)
        {
            if (DisplayFont != null) label.font = DisplayFont;
            label.fontSize = size;
            label.fontStyle = FontStyle.Normal;
            float width = label.rectTransform.rect.width;
            var settings = label.GetGenerationSettings(new Vector2(width, 0));
            settings.horizontalOverflow = HorizontalWrapMode.Overflow;
            float height = label.cachedTextGeneratorForLayout.GetPreferredHeight("守关", settings) / label.pixelsPerUnit;
            label.rectTransform.sizeDelta = new Vector2(width, Mathf.Max(label.rectTransform.rect.height, Mathf.Ceil(height) + 2));
            Shadow shadow = label.GetComponent<Shadow>() ?? label.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(.03f, .02f, .01f, .72f);
            shadow.effectDistance = new Vector2(1.5f, -2f);
        }

        public static void Numeric(Text label, int size, Color color, bool withOutline = false)
        {
            label.fontSize = size;
            label.fontStyle = FontStyle.Bold;
            label.color = color;
            Shadow shadow = label.GetComponent<Shadow>() ?? label.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, .85f);
            shadow.effectDistance = new Vector2(1.5f, -1.5f);
            if (withOutline)
            {
                Outline outline = label.GetComponent<Outline>() ?? label.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color(.04f, .03f, .02f, .85f);
                outline.effectDistance = new Vector2(1.5f, -1.5f);
            }
        }

        public static void Flat(Image surface)
        {
            surface.sprite = null;
            surface.type = Image.Type.Simple;
        }
    }
}
