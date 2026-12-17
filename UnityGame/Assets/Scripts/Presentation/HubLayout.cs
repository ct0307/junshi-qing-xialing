using UnityEngine;

namespace YanyiSandpan.Presentation
{
    // 帅帐原画始终铺满窗口，人物和地面共享缩放与裁切原点。
    public sealed class HubLayout : MonoBehaviour
    {
        private RectTransform top, bottom, plate, modes, dock;
        private int version;

        public void Configure(RectTransform header, RectTransform footer, RectTransform nameplate,
            RectTransform campaign, RectTransform shortcuts)
        {
            top = header;
            bottom = footer;
            plate = nameplate;
            modes = campaign;
            dock = shortcuts;
            Refresh();
        }

        private void LateUpdate()
        {
            if (version != SafeAreaLayout.Version) Refresh();
        }

        public void Refresh()
        {
            version = SafeAreaLayout.Version;
            float width = SafeAreaLayout.ScreenRight - SafeAreaLayout.ScreenLeft;
            float height = SafeAreaLayout.ScreenBottom - SafeAreaLayout.ScreenTop;
            float scale = Mathf.Max(width / 1920f, height / 1080f);
            float x = SafeAreaLayout.ScreenLeft + (width - 1920 * scale) / 2;
            float y = SafeAreaLayout.ScreenTop + (height - 1080 * scale) * .79f;
            UiFactory.Move((RectTransform)transform, x, y);
            transform.localScale = new Vector3(scale, scale, 1);

            float left = SafeAreaLayout.SafeLeft, right = SafeAreaLayout.SafeRight;
            float safeWidth = right - left;
            float safeHeight = SafeAreaLayout.SafeBottom - SafeAreaLayout.SafeTop;
            float floor = SafeAreaLayout.SafeBottom;
            UiFactory.Move(top, 0, SafeAreaLayout.SafeTop);
            UiFactory.Move(bottom, 0, floor - 1080);
            float dockX = right - 940 - safeWidth * .04f;
            UiFactory.Move(dock, dockX, floor - 208);
            float center = Mathf.Clamp(x + 543 * scale, left + 282, dockX - 282);
            UiFactory.Move(plate, center - 270, floor - 138);
            float relativeX = safeWidth / safeHeight >= 2 ? .74f : .72f;
            UiFactory.Move(modes, left + relativeX * safeWidth - 276, SafeAreaLayout.SafeTop + .27f * safeHeight);
        }
    }
}
