using UnityEngine;

namespace YanyiSandpan.Presentation
{
    // 新中式兵棋沙盘色板（宣纸暖米 + 松烟墨青 + 哑光古铜 + 朱砂点睛）。
    public static class BattlePalette
    {
        public static readonly Color Ink = UiFactory.Hex("1C2A1E");
        public static readonly Color Jade = UiFactory.Hex("2A3D2F");
        public static readonly Color Leaf = UiFactory.Hex("8BA779");
        public static readonly Color Silk = UiFactory.Hex("F5F2EA");
        public static readonly Color Card = UiFactory.Hex("F8F6F0");
        public static readonly Color CardShadow = UiFactory.Hex("E2DAC6");
        public static readonly Color Copper = UiFactory.Hex("BFA080");
        public static readonly Color CopperInner = UiFactory.Hex("E0D1B5");
        public static readonly Color CopperRim = UiFactory.Hex("846E56");
        public static readonly Color Mist = UiFactory.Hex("EFEADE");
        public static readonly Color Muted = UiFactory.Hex("525E53");
        public static readonly Color Line = UiFactory.Hex("C8B598");
        public static readonly Color Danger = UiFactory.Hex("9E3E2F");

        // 四大阵营专属色（蜀翠 / 魏青 / 吴红 / 群金）
        public static readonly Color FactionShu = UiFactory.Hex("3B6B54");
        public static readonly Color FactionWei = UiFactory.Hex("455A64");
        public static readonly Color FactionWu = UiFactory.Hex("8D3627");
        public static readonly Color FactionQun = UiFactory.Hex("B58900");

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
