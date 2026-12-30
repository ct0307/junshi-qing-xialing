using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    public sealed partial class PvpStage
    {
        private sealed class DrillClash
        {
            public CampaignSquadDto Unit;
            public readonly RectTransform[] Ranks = new RectTransform[6];
            public readonly Vector2[] Rest = new Vector2[6];
            public PvpGuijinArt.Gesture Gesture;
            public Image Bolt, Spark;
            public Text Call;
            public float Health, HitAt = -1, CallAt = -1, LastStrike;
            public bool Cut, Flanked;
            public int TalentCount;
            public CanvasGroup Fade;
            public float RoutedAt;
            public Point2 RoutedFrom;
            public int RetreatDir;
        }

        private readonly List<DrillClash> routs = new List<DrillClash>();

        private CampaignSquadRuntime DrillActor(int id)
        {
            foreach (var unit in Match.Session.InternalState.Squads)
                if (unit.RuntimeId == id) return unit;
            return null;
        }

        private bool DrillWaiting(CampaignSquadDto sq)
        {
            if (!DrillActive || sq.Side != LocalSide || sq.State != SquadState.AmbushHidden || sq.ScoutAlertNearby) return false;
            var actor = DrillActor(sq.RuntimeId);
            return actor != null && actor.DrillScoutApproaching;
        }

        private void BuildClash(EntityViewRefs rv, CampaignSquadDto sq)
        {
            var c = rv.Clash = new DrillClash { Health = sq.Health };
            c.Fade = rv.Escort.gameObject.AddComponent<CanvasGroup>();
            c.Fade.blocksRaycasts = false;
            if (guijinArt != null)
            {
                c.Gesture = guijinArt.GetGesture(guijinArt.GetHeroBody(sq.HeroId));
                if (sq.Class == SquadClass.Archer || sq.Class == SquadClass.Strategist)
                    c.Bolt = ClashImage(rv.Rect, "阵前弹道", guijinArt.GetBolt(sq.HeroId), 48);
                c.Spark = ClashImage(rv.Rect, "交锋刀光", guijinArt.GetSpark(sq.HeroId), 62);
            }
            c.Call = AppTheme.Title(ui, rv.Rect, "", 0, 0, 110, 32, 21, InkWash.Gold, TextAnchor.MiddleCenter);
            c.Call.name = "战况";
            c.Call.raycastTarget = false;
            c.Call.gameObject.AddComponent<Shadow>().effectColor = Color.black;
        }

        private Image ClashImage(RectTransform parent, string label, Sprite sprite, int size)
        {
            if (sprite == null) return null;
            Image fx = ui.Box(parent, label, 0, 0, size, size, Color.white, false);
            fx.sprite = sprite;
            fx.preserveAspect = true;
            fx.rectTransform.pivot = new Vector2(.5f, .5f);
            fx.enabled = false;
            return fx;
        }

        // 只对已在本方快照中可见的目标播放定向攻击，使用避让后的屏幕落点。
        private bool StrikePoint(DrillClash c, CampaignSnapshot snap, BowangStrike strike, out Point2 point)
        {
            point = strike.Target;
            if (strike.TargetSquad < 0)
                return PvpCampaignVision.IsPointInClearVision(LocalSide, point, Match.Session.InternalState);
            var enemies = c.Unit.Side == LocalSide ? snap.VisibleEnemySquads : snap.OwnSquads;
            foreach (var other in enemies)
            {
                if (other.RuntimeId != strike.TargetSquad) continue;
                float x;
                if (lastRenderedSquadX.TryGetValue(other.RuntimeId, out x))
                    point = new Point2(x, other.Position.Y);
                return true;
            }
            return false;
        }

        private void AnimateClash(EntityViewRefs rv, CampaignSnapshot snap, float scale)
        {
            var c = rv.Clash;
            var sq = c.Unit;
            var actor = DrillActor(sq.RuntimeId);
            if (actor == null) return;
            float now = snap.MatchTimeSeconds;
            BowangStrike strike = actor.DrillStrike;
            float age = now - strike.At;
            Point2 target = strike.Target;
            bool firing = strike.At > 0 && age >= 0 && age < .58f &&
                sq.State != SquadState.AmbushHidden && StrikePoint(c, snap, strike, out target);
            float dx = firing ? (target.X - lastRenderedSquadX[sq.RuntimeId]) * drillZoom / scale : 0;
            float dy = firing ? (target.Y - sq.Position.Y) * drillZoom / scale : 0;
            if (firing && Mathf.Abs(dx) > 1) rv.Heading = dx > 0 ? 1 : -1;
            int face = rv.Heading;
            bool walking = sq.State == SquadState.Marching || sq.State == SquadState.Retreating;
            bool retreat = sq.State == SquadState.Retreating;
            bool reduced = PvpFeelDirector.ReducedFlash;
            if (c.Health > sq.Health + .01f) c.HitAt = now;
            c.Health = sq.Health;
            string call = sq.Flanked && !c.Flanked ? "夹击！" : sq.OutOfSupply && !c.Cut ? "断粮！" :
                firing && strike.At != c.LastStrike && strike.Charge ? "冲锋！" : "";
            var talent = actor.DrillTalent;
            if (talent != null && talent.Count > c.TalentCount)
            {
                c.TalentCount = talent.Count;
                if (now - talent.LastAt < .95f) call = talent.Talent.Name;
            }
            c.Cut = sq.OutOfSupply;
            c.Flanked = sq.Flanked;
            c.LastStrike = strike.At;
            if (call != "")
            {
                c.Call.text = call;
                c.CallAt = now;
            }
            float lift = now - c.CallAt;
            c.Call.enabled = lift < .95f && drillLevel != 0;
            if (c.Call.enabled)
            {
                UiFactory.Move(c.Call.rectTransform, -21, -71 - 20 * lift);
                c.Call.color = new Color(1, .82f, .38f, Mathf.Clamp01((.95f - lift) * 4));
            }

            float impact = Mathf.Clamp01(1 - (now - c.HitAt) / .21f);
            float pulse = firing ? Mathf.Sin(Mathf.PI * Mathf.Clamp01((age - .08f) / .38f)) : 0;
            float thrust = pulse * (strike.Charge ? 28 : c.Bolt != null ? 5 : 14) - impact * 5;
            float step = Mathf.Sin(now * (retreat ? 18 : 12) + sq.RuntimeId);
            float bounce = walking ? Mathf.Abs(step) * 4 : pulse * 4;
            if (reduced) { thrust *= .4f; bounce *= .35f; }
            if (impact > 0 && !reduced && sq.State != SquadState.AmbushHidden)
                rv.Portrait.color = new Color(1, 1 - impact * .45f, 1 - impact * .55f);
            var rt = rv.Portrait.rectTransform;
            if (c.Gesture != null)
            {
                int frame = !firing ? 0 : age < .12f ? 1 : age < .36f ? 2 : 3;
                Sprite pose = c.Gesture.Frames[frame];
                rv.Portrait.sprite = pose;
                rv.Portrait.preserveAspect = false;
                rt.pivot = new Vector2(c.Gesture.Feet[frame], .025f);
                rt.sizeDelta = pose.rect.size * (88 / c.Gesture.Frames[0].rect.height);
            }
            else rt.pivot = new Vector2(.5f, .025f);
            rt.localScale = new Vector3(face, 1, 1);
            UiFactory.Move(rt, 34 + face * thrust, 54 - bounce);
            rv.Escort.localScale = new Vector3(face, 1, 1);
            float hp = sq.Health / Mathf.Max(1, sq.MaxHealth);
            int count = hp >= .85f ? 6 : hp >= .7f ? 5 : hp >= .55f ? 4 : hp >= .4f ? 3 : hp >= .2f ? 2 : 1;
            for (int i = 0; i < c.Ranks.Length && c.Ranks[i] != null; i++)
            {
                var man = c.Ranks[i];
                if (man.gameObject.activeSelf != (i < count)) man.gameObject.SetActive(i < count);
                if (i >= count || drillLevel == 0) continue;
                float stride = Mathf.Sin(now * (retreat ? 18 : 12) + i * 2);
                float spread = retreat ? 14 * stride : 0;
                UiFactory.Move(man, c.Rest[i].x + thrust * (.95f - i * .08f) + spread,
                    c.Rest[i].y - (walking ? Mathf.Abs(stride) * 5 : pulse * (i % 3 + 1)) + spread * .7f);
            }
            float travel = Mathf.Clamp01((age - .10f) / .24f);
            if (c.Bolt != null)
            {
                c.Bolt.enabled = firing && travel > 0 && travel < 1 && drillLevel != 0;
                if (c.Bolt.enabled)
                {
                    UiFactory.Move(c.Bolt.rectTransform, 34 + dx * travel, 10 + dy * travel - 25 * Mathf.Sin(travel * Mathf.PI));
                    c.Bolt.rectTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(-dy, dx) * Mathf.Rad2Deg);
                }
            }
            if (c.Spark == null) return;
            float burst = (age - (c.Bolt == null ? .14f : .34f)) / .23f;
            c.Spark.enabled = firing && burst >= 0 && burst < 1 && drillLevel != 0;
            if (c.Spark.enabled)
            {
                UiFactory.Move(c.Spark.rectTransform, 34 + dx * (c.Bolt == null ? .72f : 1), 12 + dy);
                c.Spark.rectTransform.localScale = Vector3.one * ((strike.Skill ? 1.25f : .85f) + .35f * burst);
                c.Spark.color = new Color(1, 1, 1, (reduced ? .35f : .94f) * (1 - burst));
            }
        }

        // 复用上一帧玩家可见的残兵。主将和点击区照常随快照移除。
        private void StartRout(CampaignEventDto ev)
        {
            if (drillLevel == 0) return;
            foreach (var rv in squadViews.Values)
            {
                var c = rv.Clash;
                if (c == null || c.Unit.Side != ev.Side || c.Unit.HeroId != ev.HeroId || !rv.Escort.gameObject.activeSelf) continue;
                c.RoutedAt = ev.OccurredAt;
                c.RoutedFrom = c.Unit.Position;
                c.RetreatDir = ev.Side == CampaignSide.West ? -1 : 1;
                rv.Escort.SetParent(vfxLayer, false);
                rv.Escort.name = "败退残兵";
                routs.Add(c);
                return;
            }
        }

        private void UpdateRouts(float now, bool clear)
        {
            for (int j = routs.Count - 1; j >= 0; j--)
            {
                var c = routs[j];
                float t = Mathf.Clamp01((now - c.RoutedAt) / .95f);
                if (clear || t >= 1 || c.Fade == null)
                {
                    if (c.Fade != null) SafeDestroy(c.Fade.gameObject);
                    routs.RemoveAt(j);
                    continue;
                }
                var root = (RectTransform)c.Fade.transform;
                c.Fade.alpha = drillLevel == 0 ? 0 : 1 - t * t;
                UiFactory.Move(root, c.RoutedFrom.X, c.RoutedFrom.Y);
                root.localScale = new Vector3(c.RetreatDir / drillZoom, 1 / drillZoom, 1);
                for (int i = 0; i < c.Ranks.Length && c.Ranks[i] != null; i++)
                    UiFactory.Move(c.Ranks[i], -c.Rest[i].x + (88 + i * 13) * t,
                        c.Rest[i].y + (i % 2 == 0 ? -40 : 40) * t + 5 * Mathf.Sin(t * 24 + i));
            }
        }
    }
}