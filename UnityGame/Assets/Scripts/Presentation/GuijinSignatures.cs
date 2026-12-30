namespace YanyiSandpan.Presentation
{
    // 补绘三张透明图集逐格同序，末格星芒预留。图案边缘不完全等距，沿透明间隙取样。
    internal static class GuijinSignatures
    {
        internal static readonly string[] Heroes = {
            "xu_chu", "taishi_ci", "lv_bu", "yuan_shao", "zhuge_liang",
            "zhang_jiao", "lv_meng", "cao_cao", "diao_chan", "pang_tong",
            "xun_yu", "jiang_wei", "hua_tuo", "lu_su", "liu_bei",
            "wei_yan", "fa_zheng", "xu_huang", "yu_jin", "zhang_he",
            "sun_quan", "zhou_tai", "lu_kang", "gao_shun", "chen_gong",
            "jia_xu", "ju_yi", "yan_liang", "gongsun_zan"
        };

        internal static readonly int[,] Columns = {
            { 0, 240, 458, 683, 901, 1145 },
            { 0, 232, 458, 683, 911, 1145 },
            { 0, 232, 456, 683, 911, 1145 }
        };

        internal static readonly int[,] Rows = {
            { 0, 240, 467, 695, 893, 1127, 1374 },
            { 0, 224, 451, 675, 903, 1127, 1374 },
            { 0, 232, 459, 683, 911, 1125, 1374 }
        };
    }
}
