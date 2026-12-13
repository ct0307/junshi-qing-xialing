using System;
using UnityEngine;

namespace YanyiSandpan.Presentation
{
    public static class SafeAreaLayout
    {
        private const float LogicalWidth = 1920;
        private const float LogicalHeight = 1080;

        // 以1920×1080逻辑画布左上角为原点（y向下）的屏幕与安全区边界，宽屏时 ScreenLeft<0、ScreenRight>1920。
        public static float ScreenLeft { get; private set; }
        public static float ScreenRight { get; private set; }
        public static float ScreenTop { get; private set; }
        public static float ScreenBottom { get; private set; }
        public static float SafeLeft { get; private set; }
        public static float SafeRight { get; private set; }
        public static float SafeTop { get; private set; }
        public static float SafeBottom { get; private set; }
        // 边界变化时递增，供舞台组件按需刷新。
        public static int Version { get; private set; }

        static SafeAreaLayout()
        {
            ScreenLeft = SafeLeft = 0; ScreenRight = SafeRight = LogicalWidth;
            ScreenTop = SafeTop = 0; ScreenBottom = SafeBottom = LogicalHeight;
        }

        public static void Apply(RectTransform logicalRoot, int screenWidth, int screenHeight, Rect safeArea)
        {
            if (logicalRoot == null) throw new ArgumentNullException("logicalRoot");
            int width = Math.Max(1, screenWidth), height = Math.Max(1, screenHeight);
            Rect fullScreen = new Rect(0, 0, width, height);
            Rect safe = ValidIntersection(safeArea, fullScreen);
            float scale = Mathf.Min(safe.width / LogicalWidth, safe.height / LogicalHeight);
            // 极小的正面积也可能在浮点除法后下溢为0，此时采用完整屏幕。
            if (!Finite(scale) || scale <= 0)
            {
                safe = fullScreen;
                scale = Mathf.Min(safe.width / LogicalWidth, safe.height / LogicalHeight);
            }
            Vector2 center = new Vector2(.5f, .5f);
            logicalRoot.anchorMin = logicalRoot.anchorMax = center;
            logicalRoot.pivot = center;
            logicalRoot.sizeDelta = new Vector2(LogicalWidth, LogicalHeight);
            logicalRoot.localScale = new Vector3(scale, scale, 1);
            logicalRoot.anchoredPosition3D = new Vector3(safe.center.x - width * .5f,
                safe.center.y - height * .5f, 0);
            PublishBounds(width, height, safe, scale);
        }

        private static void PublishBounds(int width, int height, Rect safe, float scale)
        {
            float originX = safe.center.x - LogicalWidth * .5f * scale;
            float originYUp = safe.center.y - LogicalHeight * .5f * scale;
            float left = (0 - originX) / scale, right = (width - originX) / scale;
            float safeLeft = (safe.xMin - originX) / scale, safeRight = (safe.xMax - originX) / scale;
            float top = LogicalHeight - (height - originYUp) / scale, bottom = LogicalHeight - (0 - originYUp) / scale;
            float safeTop = LogicalHeight - (safe.yMax - originYUp) / scale, safeBottom = LogicalHeight - (safe.yMin - originYUp) / scale;
            if (!Finite(left) || !Finite(right) || !Finite(top) || !Finite(bottom)) return;
            bool changed = !Mathf.Approximately(left, ScreenLeft) || !Mathf.Approximately(right, ScreenRight) ||
                !Mathf.Approximately(top, ScreenTop) || !Mathf.Approximately(bottom, ScreenBottom) ||
                !Mathf.Approximately(safeLeft, SafeLeft) || !Mathf.Approximately(safeRight, SafeRight) ||
                !Mathf.Approximately(safeTop, SafeTop) || !Mathf.Approximately(safeBottom, SafeBottom);
            ScreenLeft = left; ScreenRight = right; ScreenTop = top; ScreenBottom = bottom;
            SafeLeft = safeLeft; SafeRight = safeRight; SafeTop = safeTop; SafeBottom = safeBottom;
            if (changed) Version++;
        }

        private static Rect ValidIntersection(Rect candidate, Rect fullScreen)
        {
            if (!Finite(candidate.x) || !Finite(candidate.y) || !Finite(candidate.width) || !Finite(candidate.height) ||
                candidate.width <= 0 || candidate.height <= 0 || !Finite(candidate.xMax) || !Finite(candidate.yMax))
                return fullScreen;
            float left = Mathf.Max(fullScreen.xMin, candidate.xMin);
            float bottom = Mathf.Max(fullScreen.yMin, candidate.yMin);
            float right = Mathf.Min(fullScreen.xMax, candidate.xMax);
            float top = Mathf.Min(fullScreen.yMax, candidate.yMax);
            return right > left && top > bottom ? Rect.MinMaxRect(left, bottom, right, top) : fullScreen;
        }

        private static bool Finite(float value)
        { return !float.IsNaN(value) && !float.IsInfinity(value); }
    }
}
