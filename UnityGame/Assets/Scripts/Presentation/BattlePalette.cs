using UnityEngine;

namespace YanyiSandpan.Presentation
{
    // 明快手绘国风塔防色板（温润象牙宣纸 + 翡翠松青 + 鎏金古铜 + 朱砂点睛）。
    public static class BattlePalette
    {
        public static readonly Color Ink = UiFactory.Hex("1D2B22");
        public static readonly Color Jade = UiFactory.Hex("235744");
        public static readonly Color Leaf = UiFactory.Hex("7DA668");
        public static readonly Color Silk = UiFactory.Hex("FAF5E8");
        public static readonly Color Card = UiFactory.Hex("FFFDF7");
        public static readonly Color CardShadow = UiFactory.Hex("DFD2B8");
        public static readonly Color Copper = UiFactory.Hex("C4965A");
        public static readonly Color CopperInner = UiFactory.Hex("E6D0A7");
        public static readonly Color CopperRim = UiFactory.Hex("8A6238");
        public static readonly Color Mist = UiFactory.Hex("F2E9D6");
        public static readonly Color Muted = UiFactory.Hex("4F5F53");
        public static readonly Color Line = UiFactory.Hex("C9B28C");
        public static readonly Color Danger = UiFactory.Hex("B83B2A");

        // 四大阵营专属色（蜀翠 / 魏青 / 吴红 / 群金）
        public static readonly Color FactionShu = UiFactory.Hex("2F7A57");
        public static readonly Color FactionWei = UiFactory.Hex("36648B");
        public static readonly Color FactionWu = UiFactory.Hex("B83B2A");
        public static readonly Color FactionQun = UiFactory.Hex("C88B14");

        public static Color FactionColor(string faction)
        {
            switch (faction)
            {
                case "shu": return FactionShu;
                case "wei": return FactionWei;
                case "wu": return FactionWu;
                case "qun": return FactionQun;
                default: return Jade;
            }
        }
    }
}
