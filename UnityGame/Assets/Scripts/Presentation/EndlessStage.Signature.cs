using System;
using UnityEngine;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    public sealed partial class EndlessStage
    {
        // 每将三格按名册顺序排布。旧局或缺图仍走原来的墨迹和打击表现。
        private Texture2D signature;
        private readonly float[] nextTrail = new float[15], nextSpark = new float[15],
            nextFinish = new float[15], nextCue = new float[15];
        private float nextKill;
        private bool HasSignature { get { return signature != null && Session.AutoEndless && !LegacyTrioFeel; } }

        private void ResetSignature()
        {
            if (Session.AutoEndless && !signature) signature = Resources.Load<Texture2D>("Game/Endless/Vfx/Signature");
            Array.Clear(nextTrail, 0, 15); Array.Clear(nextSpark, 0, 15);
            Array.Clear(nextFinish, 0, 15); Array.Clear(nextCue, 0, 15);
            nextKill = 0;
        }

        private static Rect SignatureCell(int hero, int glyph)
        {
            int n = hero * 3 + glyph;
            return new Rect(n % 8 / 8f, (5 - n / 8) / 6f, 1f / 8f, 1f / 6f);
        }

        private bool AllowSignatureCue(EndlessFeedbackRequest request)
        {
            int h = request.HeroIndex;
            if (!HasSignature || h < 0 || h >= 15 || request.Type != "hit") return true;
            if (playTime < nextCue[h]) return false;
            nextCue[h] = playTime + (effectFactor > 1 ? .12f : .075f);
            return true;
        }

        private void SignatureKill(EndlessFeedbackRequest r)
        {
            if (ReduceFlash || playTime < nextKill || r.HeroIndex < 0 || r.HeroIndex >= 15) return;
            nextKill = playTime + .11f;
            Vector2 at = Spot(r.Position) + Vector2.down * 23f;
            StrokeAt(r.HeroIndex, -1, at, at + Vector2.down * 26f, 62, 62, .19f, 0, 12, .48f, 2, glyph: 1);
        }

        private bool SignatureHit(EndlessFeedbackRequest r)
        {
            int h = r.HeroIndex;
            if (!HasSignature || h < 0 || h >= 15) return false;
            // 限制同屏火花，不影响真实受击、印记与击破计数。
            if (playTime < nextSpark[h] || strokes.Count >= 64) return true;
            bool tick = r.ActionKey == "zhou.fire.tick" || r.ActionKey == "zhou.wildfire";
            nextSpark[h] = playTime + (tick ? .16f : effectFactor > 1 ? .067f : .035f);
            float size = tick ? 46 : Mathf.Clamp(62 + r.Strength * .08f, 62, 104);
            Vector2 at = Spot(r.Position) + Vector2.down * 29f;
            float angle = h == 5 ? Angle(Vector2.zero, new Vector2(r.ImpactDirX, r.ImpactDirY)) : 0;
            StrokeAt(h, -1, at, at, size, size, tick ? .08f : .13f, angle,
                opacity: ReduceFlash ? .40f : tick ? .50f : .9f, glyph: 1);
            return true;
        }

        private bool SignatureAction(BattleEvent e, int h, Vector2 a, Vector2 b, float radius, int stage)
        {
            if (!HasSignature) return false;
            string kind = e.Kind, key = e.ActionKey;
            bool preview = kind == "endless_bomb" && (e.Phase == "preview" || e.Phase == "launch");
            bool confirmed = kind == "endless_bomb" && !preview;
            bool burst = kind == "endless_blast" || kind == "endless_shadowburst" ||
                kind == "endless_shatter" || kind == "endless_shatter_ring" || kind == "endless_thunder" ||
                kind == "endless_overlord_land" || kind == "endless_tremor" || confirmed;
            // 对齐真实招式。贯穿、续跳和灼烧不会逐段重放大招。
            bool finish = !preview && draft.Awaken[h] > 0 && (stage > 0 ||
                (h == 9 && kind == "endless_shadowburst") || (h == 13 && kind == "endless_blast") ||
                (h == 14 && confirmed && radius >= 140));
            if (key == "guan.cut" || key == "zhou.fire.second" || key == "zhao.dash") finish = false;
            // 赵云乙路只在最后一枪收招，甲路留给返刺与碎印。
            if (h == 1 && draft.Awaken[h] == 2) finish = key == "zhao.final";
            finish = finish && playTime >= nextFinish[h];
            if (!finish && !confirmed && playTime < nextTrail[h]) return true;
            if (!finish && !confirmed && strokes.Count >= 52) return true;
            if (finish) nextFinish[h] = playTime + (effectFactor > 1 ? .65f : .48f);
            nextTrail[h] = playTime + (effectFactor > 1 ? .075f : .045f);

            float power = ReduceFlash ? .48f : effectFactor > 1 ? .78f : .94f;
            bool side = e.Segment > 1 || kind == "endless_bleed" || key == "zhao.echo";
            if (side && !finish) power *= .62f;
            float impact = e.ImpactAt;
            if (preview || h == 12 && kind == "endless_seed")
            {
                int seat = draft.Roster.IndexOf(h);
                if (seat >= 0 && seat < Session.Heroes.Count) a = Spot(Session.Heroes[seat].Position);
            }
            Vector2 delta = b - a;
            float length = delta.magnitude;
            float angle = Angle(a, b);
            if (finish)
            {
                // 保持船帆、棋盘、战旗直立。白龙和骑影沿突刺方向移动。
                bool moving = length > 35 && (h == 1 || h == 4 || h == 11 || h == 13);
                Vector2 start = moving ? Vector2.Lerp(a, b, .36f) : b;
                float width = Mathf.Clamp(radius * 1.75f, 192, 292);
                StrokeAt(h, -1, start, b, width, width * (moving ? .72f : .92f), .32f,
                    moving ? angle : 0, h == 7 ? 26 : 0, power, startSim: impact, glyph: 2);
                return true;
            }
            if (burst || kind == "endless_bleed")
            {
                float size = Mathf.Clamp(radius * 1.55f, 76, 204);
                StrokeAt(h, -1, b, b, size, size, .19f, 0, opacity: power * .81f, startSim: impact, glyph: 1);
                return true;
            }
            if (h == 7 || kind == "endless_fan" || h == 3 || length < 16f)
            {
                // 旋戟绕自身扫动，震吼向两侧扩展，火与冰落在真实区域中心。
                bool spin = h == 7;
                float width = Mathf.Clamp(radius * (spin ? 2 : 1.7f), 110, 320);
                Vector2 at = spin || kind == "endless_fan" ? a : b;
                StrokeAt(h, -1, at, at, width, width * (spin ? .90f : .70f),
                    spin ? .23f : .26f, spin ? -65 : 0, spin ? 136 : h == 10 ? 24 : 0,
                    power, startSim: impact, glyph: 0);
                return true;
            }
            bool missile = h == 5 || preview || h == 4 || h == 11 || h == 9 || h == 12 || kind == "endless_flag";
            if (missile)
            {
                float size = h == 5 || preview ? 148 : h == 4 || h == 11 ? 192 : 114;
                // 挂旗和传火是即时通知，只有真实投射物才进入飞行段。
                if (impact <= Session.Time)
                {
                    StrokeAt(h, -1, b - delta.normalized * 32, b, size, size * .74f, .14f, angle, opacity: power, glyph: 0);
                    return true;
                }
                StrokeAt(h, -1, a, b, size, size * .62f, .055f, angle, opacity: power,
                    kind: 1, startSim: Session.Time, glyph: 0, endSim: impact);
                return true;
            }
            // 刀锋、枪线、逆浪分别按弧扫、直刺、反推处理。中心固定在线段内。
            Vector2 mid = (a + b) * .5f;
            bool cut = h == 0 || h == 13;
            float span = Mathf.Clamp(length * 1.12f, 124, 820);
            float height = h == 1 ? 92 : Mathf.Clamp(radius * 1.7f, 104, 215);
            StrokeAt(h, -1, mid - delta * .09f, mid + delta * .08f, span, height,
                cut ? .22f : .16f, angle - (cut ? 22 : 0), cut ? 29 : 0, power, startSim: impact, glyph: 0);
            return true;
        }
    }
}
