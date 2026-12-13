using System;
using UnityEngine;
using UnityEngine.UI;

namespace YanyiSandpan.Presentation
{
    // 主菜单与暂停页共用设置，配青玉音量可视化条与大热区步进触控。
    public static class AudioSettingsView
    {
        public static RectTransform Create(UiFactory ui, Transform parent, Action close)
        {
            RectTransform root = ui.Rect(parent, "声音设置面板", 0, 0, 1920, 1080);
            Image shade = AppTheme.Box(ui, root, "声音设置遮罩", 0, 0, 1920, 1080,
                new Color(.02f, .09f, .07f, .64f), false);
            shade.raycastTarget = true; StageBleed.Attach(shade, true);
            Image panel = AppTheme.Box(ui, root, "声音设置内容", 460, 200, 1000, 680, BattlePalette.Silk);
            UiSkin.DoubleFrame(ui, panel.rectTransform, BattlePalette.Copper, BattlePalette.CopperInner, false, 6);
            AppTheme.Box(ui, panel.transform, "设置顶玉条", 0, 0, 1000, 5, BattlePalette.Jade);
            UiSkin.Icon(ui, panel.transform, UiSkin.IconAudioPath, 54, 42, 42, BattlePalette.Jade, "设置标题图标");
            AppTheme.Title(ui, panel.transform, "声音设置", 110, 28, 820, 70, 44, BattlePalette.Ink);
            AppTheme.Box(ui, panel.transform, "设置分隔线", 54, 114, 892, 1.5f, BattlePalette.CopperInner);

            AddRow(ui, panel.transform, "音乐", 142,
                () => GameAudio.MusicEnabled, value => GameAudio.MusicEnabled = value,
                () => GameAudio.MusicVolume, value => GameAudio.MusicVolume = value);
            AddRow(ui, panel.transform, "音效", 312,
                () => GameAudio.SoundEnabled, value => GameAudio.SoundEnabled = value,
                () => GameAudio.SoundVolume, value => GameAudio.SoundVolume = value);

            AppTheme.Label(ui, panel.transform, "音乐与音效分别调节，设置将自动保存至本机。",
                58, 496, 884, 44, 24, BattlePalette.Muted);
            UiButton done = AppTheme.Button(ui, panel.transform, "完成", 58, 564, 884, 78, close, null, 30);
            UiFactory.ExpandHitArea(done.Background, 10);
            return root;
        }

        private static void AddRow(UiFactory ui, Transform parent, string title, float y,
            Func<bool> enabled, Action<bool> setEnabled, Func<float> volume, Action<float> setVolume)
        {
            Image card = AppTheme.Box(ui, parent, title + "设置", 54, y, 892, 146, BattlePalette.Card);
            UiSkin.DoubleFrame(ui, card.rectTransform, BattlePalette.Copper, BattlePalette.CopperInner, false, 4);
            RectTransform row = card.rectTransform;

            AppTheme.Title(ui, row, title, 28, 20, 160, 48, 34, BattlePalette.Ink);
            AppTheme.Label(ui, row, "音量", 28, 76, 120, 40, 22, BattlePalette.Muted);

            // 青玉可视化音量条
            const float trackW = 248f;
            AppTheme.Box(ui, row, "音量底槽", 280, 98, trackW, 12, BattlePalette.Mist);
            UiSkin.DrawRectBorder(ui, row, "音量槽边", 280, 98, trackW, 12, 1f, BattlePalette.CopperInner);
            Image barFill = AppTheme.Box(ui, row, "音量进度", 280, 98, trackW, 12, BattlePalette.Jade);

            Text amount = AppTheme.Label(ui, row, "", 280, 28, trackW, 56, 32, BattlePalette.Jade, TextAnchor.MiddleCenter);
            UiButton toggle = null;
            Action refresh = () =>
            {
                bool on = enabled();
                float v = Mathf.Clamp01(volume());
                amount.text = Mathf.RoundToInt(v * 100) + "%";
                amount.color = on ? BattlePalette.Jade : BattlePalette.Muted;
                barFill.color = on ? BattlePalette.Jade : BattlePalette.Line;
                UiFactory.FillWidth(barFill.rectTransform, trackW * v);
                if (toggle != null)
                {
                    toggle.Label.text = on ? "已开启" : "已关闭";
                    toggle.Background.color = on ? BattlePalette.Jade : BattlePalette.Mist;
                    toggle.Label.color = on ? BattlePalette.Silk : BattlePalette.Ink;
                }
            };
            UiButton minus = AppTheme.Button(ui, row, "−", 172, 36, 92, 74, () => { setVolume(volume() - .1f); refresh(); }, BattlePalette.Mist, 36);
            UiFactory.ExpandHitArea(minus.Background, 10);
            UiButton plus = AppTheme.Button(ui, row, "+", 544, 36, 92, 74, () => { setVolume(volume() + .1f); refresh(); }, BattlePalette.Mist, 36);
            UiFactory.ExpandHitArea(plus.Background, 10);
            toggle = AppTheme.Button(ui, row, "", 674, 36, 188, 74,
                () => { setEnabled(!enabled()); refresh(); }, BattlePalette.Mist, 26);
            UiFactory.ExpandHitArea(toggle.Background, 10);
            refresh();
        }
    }
}
