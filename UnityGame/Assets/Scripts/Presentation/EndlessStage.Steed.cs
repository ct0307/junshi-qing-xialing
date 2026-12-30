using UnityEngine;
using UnityEngine.UI;

namespace YanyiSandpan.Presentation
{
    public sealed partial class EndlessStage
    {
        private Sprite steedSpirit;
        private Image steedImage;
        private float steedStart = -10, steedRate = 1;

        private void CreateSteed()
        {
            // 独立于人物和敌军，虚影始终垫在兵将、血条和预警之后。
            RectTransform layer = ui.Rect(army,"白马层",0,0,1920,1080);
            layer.SetAsFirstSibling();
            steedImage = ui.Box(layer,"白马虚影",0,0,0,0,Color.white,false);
            steedImage.sprite = steedSpirit;
            steedImage.preserveAspect = true;
            steedImage.enabled = false;
            steedStart = -10;
        }

        private void StartSteed()
        {
            steedStart = playTime;
            steedRate = Mathf.Sqrt(V2SpeedFactor);
        }

        private static void PlaceSteed(RectTransform rt, Rect frame, float dir, float swell, float lift)
        {
            float width = frame.width*(.68f+.078f*swell);
            float top = frame.yMin-frame.width*(.034f+.043f*swell)-lift;
            Vector2 center = new Vector2(frame.center.x+dir*frame.width*.086f,top+width/3);
            FitSpirit(rt,frame,center,new Vector2(width,width*2/3),dir);
        }

        private void UpdateSteed(Vector2 home, int route)
        {
            if (!steedImage) return;
            steedImage.enabled = route == 2 && !originalLook[1];
            if (!steedImage.enabled) return;

            // 马首从肩后升起，鬃毛沿披帛展开。整段连刺共用一个峰值，转火不重复闪烁。
            float age = (playTime-steedStart)*steedRate;
            float pulse = Mathf.SmoothStep(0,1,Mathf.Min(age/.15f,(.8f-age)/.36f));
            float lift = ReduceFlash ? 0 : Mathf.Sin(playTime*2.4f);
            float swell = ReduceFlash ? 0 : pulse;
            Rect frame = PoseFrame(officers[1].rectTransform,home);
            PlaceSteed(steedImage.rectTransform,frame,face[1] > 0 ? 1 : -1,swell,lift);
            steedImage.color = new Color(.85f+.15f*swell,.95f,1,
                ReduceFlash ? .4f+.15f*pulse : .5f+.34f*pulse);
        }
    }
}
