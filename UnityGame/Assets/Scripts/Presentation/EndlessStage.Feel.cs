using System;
using System.Collections.Generic;
using UnityEngine;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    // F1 三将战斗爽感：只改画面与声音的时序，不触碰规则。
    public sealed partial class EndlessStage
    {
        // 仅用于修前/修后对照：关闭三将专用表现，回到技能收尾版的通用演出分支。
        public bool LegacyTrioFeel;
        private readonly int[] rootAction = new int[15];
        private readonly float[] castEndAt = new float[15], segmentAt = new float[15], segmentEndAt = new float[15];
        private readonly float[] motionPull = new float[15], motionPush = new float[15], motionSettle = new float[15];
        private readonly bool[] poseActive = new bool[15];
        private int effectFactor = 1;
        private float playbackRate = 1f;

        // 切速只换算未结束的动作，不把冷启前累计的模拟时间加到表现时间。
        private void SetPoseRate(float rate)
        {
            if (Mathf.Approximately(rate, playbackRate)) return;
            float scale = playbackRate / rate;
            for (int h = 0; h < 3; h++)
            {
                if (castEndAt[h] > playTime)
                {
                    castAt[h] = playTime + (castAt[h] - playTime) * scale;
                    castEndAt[h] = playTime + (castEndAt[h] - playTime) * scale;
                }
                if (segmentEndAt[h] > playTime)
                {
                    segmentAt[h] = playTime + (segmentAt[h] - playTime) * scale;
                    segmentEndAt[h] = playTime + (segmentEndAt[h] - playTime) * scale;
                }
            }
            playbackRate = rate;
        }

        private void ResetFeelPose()
        {
            Array.Clear(rootAction, 0, rootAction.Length);
            Array.Clear(castEndAt, 0, castEndAt.Length);
            Array.Clear(segmentAt, 0, segmentAt.Length);
            Array.Clear(segmentEndAt, 0, segmentEndAt.Length);
            Array.Clear(motionPull, 0, motionPull.Length);
            Array.Clear(motionPush, 0, motionPush.Length);
            Array.Clear(motionSettle, 0, motionSettle.Length);
            Array.Clear(poseActive, 0, poseActive.Length);
            effectFactor = 1;
        }

        // 修前对照：区域刚生成即显示，不区分落地时刻、连营暗带与双层炭纹。
        private void LegacyZones(float now)
        {
            Session.GetEndlessZones(zoneBuffer); int n = 0;
            for (int z = 0; z < zoneBuffer.Count; z++)
            {
                var f = zoneBuffer[z]; float a = Mathf.Clamp01((f.End - now) * 2); Vector2 p = Spot(f.At); float pulse = Mathf.Sin(now * 13 + p.x * .1f);
                int h = f.Hero; Color hue = h == 2 ? Color.white : HeroHue(h);
                Ground(n++, 4, p + Vector2.down * 14, f.Radius * 2.38f, 205 + 10 * pulse, a, 0, hue, h);
                for (int j = -1; j <= 1; j++)
                {
                    float flick = Mathf.Sin(17 * now + 1.3f * j + p.x) + Mathf.Cos(11 * now + 4 * j);
                    float ht = 126 + 18 * flick;
                    Ground(n++, 5, p + new Vector2(f.Radius * .5f * j + flick * 5, -ht * .35f), ht * .93f, ht, a * .9f, flick * 4, hue, h);
                }
            }
            for (; n < ground.Count; n++) ground[n].gameObject.SetActive(false);
        }

        private void ResetHeroPose(int h)
        {
            rootAction[h] = 0; castAt[h] = -10f; castEndAt[h] = -10f;
            segmentAt[h] = -10f; segmentEndAt[h] = -10f;
            motionPull[h] = motionPush[h] = motionSettle[h] = 0f; poseActive[h] = false;
        }

        private static bool IsTrioHero(int h) { return h >= 0 && h <= 2; }

        private static float ActionRemain(BattleEvent e, float now)
        {
            return e.ImpactAt > 0f ? Mathf.Max(0f, e.ImpactAt - now) : 0f;
        }

        private void SetTrioPose(BattleEvent e, int h, Vector2 a, Vector2 b, float remain)
        {
            int root = e.ActionRoot != 0 ? e.ActionRoot : (e.RootSequence != 0 ? e.RootSequence : e.AttackSequenceId);
            string key = e.ActionKey ?? "";
            bool derivedReturn = key == "guan.back" || key == "zhao.return" || key == "zhou.surge" || key == "zhou.fire.second";
            if (root != 0 && root != rootAction[h])
            {
                rootAction[h] = root; castAt[h] = playTime; castEndAt[h] = playTime + remain / playbackRate;
                if (!derivedReturn && Vector2.Distance(a, b) > 4f) face[h] = b.x < a.x ? -1f : 1f;
            }
            // 每段都从当前显示时刻起算剩余时间，已经过去的 delay 不再重播。
            segmentAt[h] = playTime; segmentEndAt[h] = playTime + remain / playbackRate;
            motionPull[h] = 4f; motionPush[h] = 8f; motionSettle[h] = .12f;
            if (key == "guan.cut" || key == "guan.chain") { motionPull[h] = 7f; motionPush[h] = 14f; motionSettle[h] = .16f; }
            else if (key == "guan.duel") { motionPull[h] = 6f; motionPush[h] = 13f; motionSettle[h] = .16f; }
            else if (key == "guan.qi" || key == "guan.dragon_shock") { motionPull[h] = 8f; motionPush[h] = 16f; motionSettle[h] = .18f; }
            else if (key == "guan.back") { motionPull[h] = 4f; motionPush[h] = 8f; motionSettle[h] = .12f; }
            else if (key == "zhao.pierce" || key == "zhao.return" || key == "zhao.echo" || key == "zhao.probe") { motionPull[h] = 4f; motionPush[h] = 8f; motionSettle[h] = .12f; }
            else if (key == "zhao.dash") { motionPull[h] = 4f; motionPush[h] = 10f; motionSettle[h] = .12f; }
            else if (key == "zhao.final") { motionPull[h] = 8f; motionPush[h] = 15f; motionSettle[h] = .18f; }
            else if (key == "zhou.fire" || key == "zhou.fire.second") { motionPull[h] = 3f; motionPush[h] = 7f; motionSettle[h] = .12f; }
            else if (key == "zhou.surge") { motionPull[h] = 0f; motionPush[h] = 4f; motionSettle[h] = .1f; }
            else if (key == "zhou.chibi" || key == "zhou.burnout") { motionPull[h] = 6f; motionPush[h] = 11f; motionSettle[h] = .15f; }
            else if (key.StartsWith("zhou.", StringComparison.Ordinal)) { motionPull[h] = 0f; motionPush[h] = 2f; motionSettle[h] = .1f; }
            else if (key == "guan.aftershock") { motionPull[h] = 5f; motionPush[h] = 10f; motionSettle[h] = .14f; }
        }

        private static float TrioAngle(Vector2 a, Vector2 b)
        {
            return Vector2.Distance(a, b) > .1f ? Angle(a, b) : 0f;
        }

        private void TrioAction(BattleEvent e, int h, Vector2 a, Vector2 b, float ang, float r, int stage)
        {
            string key = e.ActionKey ?? "";
            float impact = e.ImpactAt;
            Color hue = HeroHue(h);
            float length = Vector2.Distance(a, b);
            bool circle = e.Kind == "endless_blast" || e.Kind == "endless_fire" || e.Kind == "endless_blast";
            if (key == "guan.cut" || key == "guan.chain")
            {
                // 深墨刃背先留，白金刃锋沿真实横斩线压下，青光贴刃内收；主亮只落在真实命中帧。
                StrokeAt(h, -1, a - (b - a).normalized * 38f, b + (b - a).normalized * 38f, Mathf.Max(190f, length + 150f), 112f, .30f, ang, 8f, .72f, 0, 0, new Color(.16f, .16f, .15f), stage, impact + .012f);
                StrokeAt(h, -1, a, b, Mathf.Max(150f, length + 90f), 44f, .065f, ang, 0f, .98f, 0, 0, new Color(1f, .96f, .84f), stage, impact);
                StrokeAt(h, -1, a + (b - a).normalized * 24f, b - (b - a).normalized * 20f, Mathf.Max(150f, length + 70f), 82f, .22f, ang, 4f, .62f, 0, 0, new Color(.42f, .83f, .76f), stage, impact);
            }
            else if (key == "guan.back")
            {
                // 回刃取正斩终点反向反扫，长度更短、重量更轻，不重播起手的完整蓄力。
                StrokeAt(h, -1, a, b, Mathf.Max(120f, length + 60f), 68f, .16f, ang, -8f, .78f, 0, 0, new Color(.56f, .88f, .80f), stage, impact);
                StrokeAt(h, -1, a, b, Mathf.Max(90f, length + 20f), 28f, .13f, ang, 6f, .72f, 0, 0, new Color(1f, .95f, .78f), stage, impact);
                for (int i = 0; i < 3; i++)
                    StrokeAt(h, -1, Vector2.Lerp(a, b, .18f + i * .24f), Vector2.Lerp(a, b, .28f + i * .24f), 32f, 10f, .10f + i * .015f, ang + i * 14f, 0f, .55f, 2, 0, new Color(.18f, .20f, .18f), stage, impact + .02f);
            }
            else if (key == "guan.duel")
            {
                Vector2 d = (b - a).normalized;
                StrokeAt(h, -1, a - d * 30f, b + d * 30f, Mathf.Max(180f, length + 120f), 92f, .20f, ang, 14f, .92f, 0, 0, hue, stage, impact);
                StrokeAt(h, -1, a, b, Mathf.Max(130f, length + 40f), 34f, .07f, ang, 0f, .98f, 0, 0, new Color(1f, .96f, .82f), stage, impact);
            }
            else if (key == "guan.qi")
            {
                // 锁敌双斩后的刀气从真实终点外放；孤立敌将未死也有重感。
                StrokeAt(h, -1, b, b, r * 2.4f, r * 1.75f, .28f, ang, 80f, .90f, 0, 0, new Color(1f, .88f, .58f), stage, impact);
                Vector2 d = (b - a).normalized;
                StrokeAt(h, -1, b, b + d * (r + 58f), 34f, r * 1.3f, .20f, ang, 0f, .72f, 0, 0, new Color(1f, .96f, .80f), stage, impact);
            }
            else if (key == "guan.dragon_shock")
            {
                // 同根六破只推一圈，真实龙震中心由事件 Target 决定。
                StrokeAt(h, -1, b, b, r * 2.15f, r * 1.62f, .26f, ang, 76f, .96f, 0, 0, new Color(1f, .91f, .62f), stage, impact);
                StrokeAt(h, -1, b, b, r * 1.25f, r * 1.05f, .16f, -ang, -24f, .72f, 0, 0, new Color(1f, .98f, .88f), stage, impact);
            }
            else if (key == "guan.aftershock")
            {
                // 余威与龙震使用不同终段视觉，只保留较轻的刀尾扩散。
                StrokeAt(h, -1, b, b, r * 1.75f, r * 1.25f, .20f, -ang, 38f, .62f, 0, 0, new Color(.68f, .88f, .78f), stage, impact);
            }
            else if (key == "zhao.pierce")
            {
                // 银蓝枪尖先行，窄尾随后；尾迹只在真实枪线内延伸。
                Vector2 d = (b - a).normalized; Vector2 tip = Vector2.Lerp(a, b, .88f);
                StrokeAt(h, -1, a, b, Mathf.Max(150f, length + 76f), 46f, .17f, ang, 0f, .84f, 0, 0, new Color(.68f, .88f, 1f), stage, impact);
                StrokeAt(h, -1, tip - d * 44f, tip + d * 36f, 44f, 28f, .055f, ang, 0f, .98f, 0, 0, new Color(.94f, .99f, 1f), stage, impact);
                for (int i = 0; i < 2; i++)
                    StrokeAt(h, -1, Vector2.Lerp(a, b, .28f + i * .24f), Vector2.Lerp(a, b, .34f + i * .24f), 22f, 8f, .08f, ang, 0f, .62f, 2, 0, new Color(.80f, .94f, 1f), stage, impact + .015f);
            }
            else if (key == "zhao.return")
            {
                // 回马枪从原线反向勾回，枪尖和尾线更细，不给出整人翻面。
                Vector2 d = (b - a).normalized;
                StrokeAt(h, -1, a, b, Mathf.Max(120f, length + 56f), 36f, .15f, ang, 0f, .78f, 0, 0, new Color(.70f, .90f, 1f), stage, impact);
                StrokeAt(h, -1, b - d * 28f, b + d * 30f, 30f, 22f, .05f, ang, 0f, .98f, 0, 0, new Color(.95f, .99f, 1f), stage, impact);
            }
            else if (key == "zhao.echo" || key == "zhao.probe" || key == "zhao.turn")
            {
                StrokeAt(h, -1, a, b, Mathf.Max(96f, length + 45f), 34f, .14f, ang, 0f, .58f, 0, 0, new Color(.66f, .88f, 1f), stage, impact);
            }
            else if (key == "zhao.dash")
            {
                float tail = Mathf.Lerp(1.0f, .52f, Mathf.Clamp01(e.Segment / 7f));
                Vector2 d = (b - a).normalized;
                StrokeAt(h, -1, a, b, Mathf.Max(92f, (length + 42f) * tail), 34f, .12f, ang, 0f, .80f, 0, 0, new Color(.68f, .90f, 1f), stage, impact);
                StrokeAt(h, -1, b - d * 26f, b + d * 20f, 26f, 20f, .045f, ang, 0f, .95f, 0, 0, new Color(.94f, .99f, 1f), stage, impact);
            }
            else if (key == "zhao.mark_splash")
            {
                StrokeAt(h, -1, b, b, r * 2.05f, r * 1.55f, .18f, ang, 38f, .76f, 0, 0, new Color(.72f, .90f, 1f), stage, impact);
            }
            else if (key == "zhao.final")
            {
                // 真实第七段才交叉收束；两条交叉线只在这一段出现。
                Vector2 d1 = new Vector2(1, 1).normalized, d2 = new Vector2(1, -1).normalized;
                StrokeAt(h, -1, b, b, r * 2.15f, r * 1.55f, .26f, 35f, 70f, .88f, 0, 0, new Color(.72f, .91f, 1f), stage, impact);
                StrokeAt(h, -1, b - d1 * (r + 26f), b + d1 * (r + 26f), 30f, r * 1.1f, .14f, 45f, 0f, .80f, 0, 0, new Color(.97f, 1f, 1f), stage, impact);
                StrokeAt(h, -1, b - d2 * (r + 26f), b + d2 * (r + 26f), 30f, r * 1.1f, .14f, -45f, 0f, .80f, 0, 0, new Color(.97f, 1f, 1f), stage, impact);
            }
            else if (key == "zhou.fire" || key == "zhou.fire.second")
            {
                // 投落前短亮，落地压暗；主亮落在真实落点时刻，火区由 Zones 按真实 Start 出现。
                Color warm = key == "zhou.fire.second" ? new Color(1f, .70f, .32f) : new Color(1f, .80f, .46f);
                StrokeAt(h, -1, b, b, r * 1.7f, r * 1.35f, .18f, ang, 28f, .74f, 0, 0, new Color(.32f, .12f, .06f), stage, impact);
                StrokeAt(h, -1, b + new Vector2(0, -18f), b + new Vector2(0, -18f), r * .62f, r * .50f, .055f, 0f, 0f, .96f, 0, 0, warm, stage, impact);
            }
            else if (key == "zhou.surge")
            {
                // 亮锋沿真实 surge 起止方向回卷，不越过实际作用线去盖住队首。
                StrokeAt(h, -1, a, b, Mathf.Max(122f, length + 96f), 94f, .24f, ang, 54f, .78f, 0, 0, new Color(1f, .66f, .28f), stage, impact);
                StrokeAt(h, -1, a, b, Mathf.Max(100f, length + 54f), 58f, .16f, ang, 24f, .82f, 0, 0, new Color(1f, .93f, .70f), 0, impact);
            }
            else if (key == "zhou.chibi")
            {
                StrokeAt(h, -1, b, b, r * 2.0f, r * 1.55f, .22f, ang, 66f, .92f, 0, 0, new Color(1f, .68f, .30f), stage, impact);
                StrokeAt(h, -1, b, b, r * 1.15f, r * .92f, .12f, -ang, -22f, .64f, 0, 0, new Color(1f, .95f, .73f), stage, impact);
            }
            else if (key == "zhou.burnout")
            {
                // 只有真实火伤致死才播爆燃；底火由 Zones 继续保留。
                StrokeAt(h, -1, b, b, r * 2.25f, r * 1.75f, .24f, ang, 82f, .96f, 0, 0, new Color(1f, .62f, .24f), stage, impact);
                StrokeAt(h, -1, b, b, r * 1.25f, r * 1.0f, .15f, -ang, -30f, .80f, 0, 0, new Color(1f, .96f, .76f), stage, impact);
                for (int i = 0; i < 2; i++)
                {
                    float dirAngle = i * 2.1f + b.x * .03f; Vector2 v = new Vector2(Mathf.Cos(dirAngle), Mathf.Sin(dirAngle)) * (r * .55f);
                    StrokeAt(h, -1, b, b + v, 26f, 12f, .16f, TrioAngle(b, b + v), 0f, .72f, 2, 0, new Color(.22f, .07f, .04f), stage, impact + .02f);
                }
            }
            else if (key == "zhou.wildfire")
            {
                StrokeAt(h, -1, b, b, r * 1.8f, r * 1.35f, .16f, ang, 30f, .48f, 0, 0, new Color(.42f, .16f, .08f), stage, impact);
            }
            else if (circle && key == "")
            {
                StrokeAt(h, -1, b, b, r * 1.9f, r * 1.5f, .18f, ang, 30f, .70f, 0, 0, hue, stage, impact);
            }
            else
            {
                Vector2 d = (b - a).normalized;
                StrokeAt(h, -1, a, b, Mathf.Max(120f, length + 100f), 56f, .18f, ang, 0f, .82f, 0, 0, hue, stage, impact);
                if (length > 8f) StrokeAt(h, -1, b - d * 24f, b + d * 24f, 28f, 20f, .05f, ang, 0f, .92f, 0, 0, new Color(1f, .96f, .82f), stage, impact);
            }
        }

        private void TrioHit(EndlessFeedbackRequest r, Troop s, int h, Vector2 at, Vector2 dir)
        {
            string key = r.ActionKey ?? "";
            float push = 3f, duration = .05f, pause = 0f, shakeValue = 0f;
            bool fireEdge = key == "zhou.fire.tick" || key == "zhou.wildfire";
            bool fireImpact = key == "zhou.fire" || key == "zhou.fire.second" || key == "zhou.surge" || key == "zhou.chibi" || key == "zhou.burnout";
            if (key == "guan.cut" || key == "guan.chain") { push = 7f; duration = .08f; pause = .03f; shakeValue = .08f; }
            else if (key == "guan.duel") { push = 7f; duration = .075f; pause = .03f; shakeValue = .10f; }
            else if (key == "guan.qi" || key == "guan.dragon_shock" || key == "guan.aftershock") { push = 8f; duration = .09f; pause = .04f; shakeValue = .14f; }
            else if (key == "guan.back") { push = 5f; duration = .06f; pause = .018f; shakeValue = .04f; }
            else if (key == "zhao.pierce" || key == "zhao.echo" || key == "zhao.probe" || key == "zhao.turn") { push = 3f; duration = .045f; shakeValue = 0f; }
            else if (key == "zhao.return" || key == "zhao.dash") { push = 4f; duration = .05f; pause = .01f; }
            else if (key == "zhao.mark_splash") { push = 5f; duration = .06f; pause = .012f; }
            else if (key == "zhao.final") { push = 8f; duration = .09f; pause = .04f; shakeValue = .14f; }
            else if (fireEdge) { push = 0f; duration = .05f; }
            else if (key == "zhou.surge") { push = 2f; duration = .06f; }
            else if (key == "zhou.chibi" || key == "zhou.burnout") { push = 6f; duration = .07f; pause = .015f; shakeValue = .04f; }
            else if (key.StartsWith("zhou.", StringComparison.Ordinal)) { push = 2f; duration = .05f; }
            // 每次有效命中都重设时长、强度、颜色开关与方向；持续火伤不推人、不震不闪白。
            s.Red = playTime + duration; s.HitDuration = duration; s.HitPush = fireEdge ? 0f : push;
            s.HitFire = fireEdge; s.HitDir = fireEdge ? Vector2.zero : dir;
            if (pause > 0f && r.Decoration) s.PauseUntil = Mathf.Max(s.PauseUntil, playTime + pause);
            if (r.PlayCue && shakeValue > 0f && !ReduceFlash) shake = Mathf.Max(shake, shakeValue);
            if (!r.Decoration || HasSignature) return;
            if (fireEdge)
            {
                StrokeAt(h, -1, at, at, 92f, 64f, .045f, 0f, 0f, .62f, 0, 0, new Color(.58f, .12f, .08f), 0, r.ImpactAt);
                for (int i = 0; i < 2; i++)
                    StrokeAt(h, -1, at + new Vector2((i == 0 ? -1 : 1) * 12f, 6f), at + new Vector2((i == 0 ? -1 : 1) * 18f, -22f), 16f, 8f, .07f, 20f + i * 25f, 0f, .52f, 2, 0, new Color(1f, .44f, .16f), 0, r.ImpactAt);
            }
            else if (fireImpact)
            {
                StrokeAt(h, -1, at, at, 82f, 58f, .055f, 0f, 0f, .92f, 0, 0, new Color(1f, .76f, .42f), 0, r.ImpactAt);
            }
            else if (h == 1)
            {
                StrokeAt(h, -1, at, at, 24f, 78f, .06f, 0f, 0f, .96f, 0, 0, new Color(.90f, .97f, 1f), 0, r.ImpactAt);
            }
            else
            {
                StrokeAt(h, -1, at, at, 88f, 66f, .065f, 0f, 0f, .94f, 0, 0, HeroHue(h), 0, r.ImpactAt);
            }
        }

        private void TrioHeroPose(float now, int h, Vector2 p, RectTransform rt)
        {
            float f = face[h];
            float offset = 0f, rot = 0f;
            float push = motionPush[h], pull = motionPull[h], settle = Mathf.Max(.08f, motionSettle[h]);
            float rootStart = castAt[h], rootEnd = castEndAt[h];
            bool rootMoving = rootEnd > rootStart && now >= rootStart && now < rootEnd;
            bool segmentMoving = now >= segmentAt[h] && now <= segmentEndAt[h];
            bool settling = now > segmentEndAt[h] && now < segmentEndAt[h] + settle;
            if (!rootMoving && !segmentMoving && !settling)
            {
                if (poseActive[h])
                {
                    Position(rt, p); rt.localRotation = Quaternion.identity; rt.localScale = new Vector3(f, 1f, 1f);
                    poseActive[h] = false;
                }
                return;
            }
            poseActive[h] = true;
            if (rootEnd > rootStart && now >= rootStart && now < rootEnd)
            {
                float u = Mathf.Clamp01((now - rootStart) / (rootEnd - rootStart));
                float back = Mathf.Sin(Mathf.PI * Mathf.Clamp01(u / .35f));
                float forward = Mathf.Sin(Mathf.PI * .5f * Mathf.Clamp01((u - .28f) / .72f));
                offset = -pull * back + push * forward;
                rot = f * (back * 6f - forward * (push > 10f ? 9f : 6f));
            }
            else
            {
                float start = segmentAt[h], end = segmentEndAt[h];
                if (now >= start && now <= end && end > start)
                {
                    float u = Mathf.Clamp01((now - start) / (end - start));
                    float eased = 1f - (1f - u) * (1f - u);
                    offset = push * eased;
                    rot = f * (push > 10f ? 8f : 5f) * eased;
                }
                else if (now > end)
                {
                    float ret = Mathf.Clamp01(1f - (now - end) / settle);
                    offset = push * ret;
                    rot = f * (push > 10f ? 8f : 5f) * ret;
                }
            }
            Position(rt, p + new Vector2(offset * f, 0f));
            rt.localScale = new Vector3(f, 1f, 1f);
            rt.localRotation = Quaternion.Euler(0f, 0f, rot);
        }
    }
}
