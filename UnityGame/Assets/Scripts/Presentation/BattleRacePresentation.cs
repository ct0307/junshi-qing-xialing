using System;
using UnityEngine;
using UnityEngine.UI;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    public sealed partial class BattleView
    {
        // 模态由流程统一管理，刷新只同步真实会话，不再切换倍率。
        public void RefreshRaceHud() { RefreshHud(); }
        public bool HasDetailsOpen { get { return detailOverlay != null; } }
        public void ShowMarchSpeedNotice()
        { SetNotice("进军 " + Session.Speed.ToString("0") + "× · 来敌与军饷加快，我方攻速不变。"); }
        public void ShowMarchSpeedSaveFailure()
        { SetNotice("倍率说明未能保存，本局选择仍有效；下次可重新确认。", true); }

        private void ChangeMarchSpeed(int targetSpeed)
        {
            if (game != null) { game.ChangeMarchSpeed(targetSpeed); return; }
            if (detailOverlay != null || targetSpeed < 1 || targetSpeed > 3 || Session.Speed == targetSpeed ||
                (Session.State != BattleState.Preparation && Session.State != BattleState.Running && Session.State != BattleState.Paused)) return;
            Session.SetSpeed(targetSpeed); ShowMarchSpeedNotice(); RefreshHud();
        }
    }

    // 顶栏与暂停菜单共用同一组目标控件，显示只读取会话值。
    internal sealed class MarchSpeedControls
    {
        private readonly UiFactory ui;
        private readonly UiButton[] buttons = new UiButton[3];
        private readonly bool dark;
        private readonly GameObject[] markers = new GameObject[3];
        public MarchSpeedControls(UiFactory ui, Transform parent, float x, float y, string prefix, Action<int> select, bool compact = false)
        {
            this.ui = ui;
            dark = compact;
            float height = prefix == "进军倍率" ? 66 : 80;
            float btnW = compact ? 64 : 72;
            float step = compact ? 68 : 76;
            for (int index = 0; index < 3; index++)
            {
                int targetSpeed = index + 1;
                UiButton button = ui.Button(parent, targetSpeed + "×", x + index * step, y, btnW, height,
                    () => select(targetSpeed), BattlePalette.Mist, compact ? 23 : 25, false);
                button.Rect.name = prefix + targetSpeed;
                BattleTypography.Flat(button.Background);
                if (!compact) UiSkin.ButtonRim(ui, button, false);
                // 垂直扩展热区，水平留小边距防相邻倍速格抢点。
                UiFactory.ExpandHitArea(button.Background, 2, 12, 2, 12);
                buttons[index] = button;
                markers[index] = ui.Box(button.Rect, "倍率选中标记", (btnW - 20f) * .5f, height - 11, 20, 4, BattlePalette.Copper, false).gameObject;
            }
        }
        public void Refresh(int speed, bool interactable)
        {
            for (int index = 0; index < buttons.Length; index++)
            {
                UiButton button = buttons[index]; if (button.Rect == null) continue;
                bool selected = speed == index + 1;
                button.Background.color = selected ? BattlePalette.Jade : BattlePalette.Mist;
                button.Label.color = selected ? BattlePalette.Silk : BattlePalette.Ink;
                button.Button.interactable = interactable;
                if (dark)
                {
                    button.Background.color = Color.clear;
                    button.Label.color = selected ? InkWash.Gold : new Color(InkWash.Silk.r, InkWash.Silk.g, InkWash.Silk.b, .78f);
                }
                else ui.Border(button.Background, selected ? BattlePalette.Ink : BattlePalette.Line, selected ? 1.5f : 1);
                Image markerImg = markers[index].GetComponent<Image>();
                if (dark && markerImg != null) markerImg.color = InkWash.Gold;
                markers[index].SetActive(selected);
            }
        }
    }
}
