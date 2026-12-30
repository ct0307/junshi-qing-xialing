using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    public sealed partial class EndlessStage
    {
        private Texture2D triInk;
        private readonly Texture2D[] pairAtlas = new Texture2D[6];
        private Material ink, flash;
        private readonly Image[] officers = new Image[15], officerAura = new Image[15];
        private readonly float[] castAt = new float[15], face = new float[15];
        private readonly List<Stroke> strokes = new List<Stroke>();
        private readonly Stack<RawImage> spare = new Stack<RawImage>();
        private readonly List<RawImage> ground = new List<RawImage>();
        private readonly Dictionary<int, Troop> troops = new Dictionary<int, Troop>();
        private readonly Stack<Troop> freeTroops = new Stack<Troop>();
        private readonly List<int> retired = new List<int>();
        private readonly List<BattleSession.EndlessZoneInfo> zoneBuffer = new List<BattleSession.EndlessZoneInfo>();
        private readonly EndlessFeedbackState feedback = new EndlessFeedbackState();
        private readonly float[] heroPauseUntil = new float[15];
        private Image flashOverlay;
        private float shake, flashPower, quietUntil, wordEnd, refreshAt, playTime;
        private Vector2 viewShake;
        private int streak, streakTier;
        private RawImage focusMark;
        public bool ReduceFlash;
        public int ActiveStrokes { get { return strokes.Count; } }
        public string LastAction { get; private set; }
        public string LastActionText { get; private set; }
        public string FrameActionLabels { get; private set; }
        public int HitCount { get; private set; }
        public int KillCount { get; private set; }
        public string ComboText { get { return combo != null ? combo.text : ""; } }
        public int ActionEventCount { get; private set; }
        public int ArtEventCount { get { return ActionEventCount; } }
        public int PeakCombo { get; private set; }
        public int CurrentCombo { get { return feedback.Streak; } }
        public int BlastEvents { get; private set; }
        public bool AuditEnabled = true;
        public int RawEventCount { get; private set; }
        public int RequestCount { get; private set; }
        public int MainFlashCount { get; private set; }
        public int AudioSubmitted { get; private set; }
        public int AudioPlayed { get; private set; }
        public int AudioMuted { get; private set; }
        public int AudioBudgetSkipped { get; private set; }
        public int AudioBlocked { get; private set; }
        public int AlertSubmitted { get; private set; }
        public int AlertPlayed { get; private set; }
        public int AlertDropped { get; private set; }
        public int ComboCueRequests { get; private set; }
        private string audioTrace;
        public string AudioTrace { get { return audioTrace ?? ""; } }
        private void AppendAudioTrace(string text)
        {
            if (!AuditEnabled) return;
            if (string.IsNullOrEmpty(audioTrace)) audioTrace = text;
            else if (audioTrace.Length < 6000) audioTrace += "|" + text;
        }
        private static readonly string[] PairNames = { "zhang_fei__ma_chao", "huang_zhong__zhang_liao", "dian_wei__xiahou_dun", "sima_yi__guo_jia", "sun_ce__lu_xun", "gan_ning__sun_shangxiang" };
        private static readonly Color[] HeroHues = {
            UiFactory.Hex("F7DFAC"), UiFactory.Hex("BFE8FF"), UiFactory.Hex("FFB066"), UiFactory.Hex("FF8E6E"), UiFactory.Hex("C7F0FF"),
            UiFactory.Hex("FFD67A"), UiFactory.Hex("E1D6FF"), UiFactory.Hex("FFC56B"), UiFactory.Hex("FF7A66"), UiFactory.Hex("C79BFF"),
            UiFactory.Hex("8FE6FF"), UiFactory.Hex("6FE3D0"), UiFactory.Hex("FFC27A"), UiFactory.Hex("7FD9FF"), UiFactory.Hex("FF9FB8") };

        private sealed class Troop
        {
            public Image Pointer;
            public bool WarningAbove;
            public RectTransform Root, Layer; public Image Figure, Bar, Foot, BossTrack, LostHealth, Rc7Shield; public Text Warn, Health; public RawImage Mark;
            public float Travel, LastTravel, LastFrame, SlideUntil;
            public float ResistUntil, LockEnd;
            public Weight Impact;
            public float LastX, Dir, Red, Out, Scale, PauseUntil, HitPush, HitDuration, HitUntil; public bool HitFire; public EnemyUnit Unit;
            public Vector2 HitDir;
        }
        // F1 补修：只读取帧观测流。直接监听 AdvanceView 已 DrainEvents 的同一份事件，
        // 不追加 DrainEvents、不为截图重放历史事件，供验收夹具按动作标识定位具体显示帧。
        public sealed class EndlessFrameObservation
        {
            public int DisplayFrame, SimStep; public float SimTime; public BattleEvent Event;
        }
        private readonly List<EndlessFrameObservation> frameObservations = new List<EndlessFrameObservation>();
        // 长坂回龙枪印视觉：敌人 ID → 所属根施法集合，消费一枚不误删另一枚。
        private readonly Dictionary<int, HashSet<int>> zhaoVisualMarks = new Dictionary<int, HashSet<int>>();
        public bool ObserveFrames;
        public int DisplayFrame { get; private set; }
        public int SimStep { get; private set; }
        public IList<EndlessFrameObservation> FrameObservations { get { return frameObservations; } }
        private static bool ZhaoMarkNotice(BattleEvent e)
        {
            return e != null && (e.Kind == "endless_zhao_mark" || e.Kind == "endless_zhao_mark_break" || e.Kind == "endless_zhao_mark_expire");
        }
        private static void ClearWarn(Troop s)
        {
            if (s == null || s.Warn == null) return;
            if (s.Pointer != null) s.Pointer.enabled = false;
            s.Warn.text = ""; s.Warn.gameObject.SetActive(false);
        }
        private sealed class Stroke
        {
            public RawImage Pic; public Vector2 A, B; public float Start, StartSim, Life, W, H, Angle, Turn, Opacity, EndSim;
            public int Kind; public Color Hue;
        }
        private static Vector2 Spot(Point2 p) { return new Vector2(p.X, p.Y); }
        private static void Pivot(RectTransform rt, float x = .5f, float y = .5f) { rt.pivot = new Vector2(x, y); }
        private static void Position(RectTransform rt, Vector2 p) { rt.anchoredPosition = new Vector2(p.x, -p.y); }
        private static float Angle(Vector2 a, Vector2 b) { return -Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg; }
        private Color HeroHue(int h) { return h >= 0 && h < HeroHues.Length ? HeroHues[h] : Color.white; }
        private void InitInk()
        {
            triInk = Resources.Load<Texture2D>("Game/Trio/TrioInk");
            for (int i = 0; i < 6; i++) pairAtlas[i] = Resources.Load<Texture2D>("Game/Endless/" + PairNames[i]);
            ink = new Material(Resources.Load<Shader>("Game/Trio/InkEdge"));
            flash = new Material(Resources.Load<Shader>("Game/Trio/TrioFlash"));
            if (!triInk || !ink.shader.isSupported || !flash.shader.isSupported) throw new InvalidOperationException("无尽演武特效资源未能加载");
            for (int i = 0; i < 6; i++) if (!pairAtlas[i]) throw new InvalidOperationException("缺少无尽图集 " + PairNames[i]);
        }
        private void ReleaseInk()
        {
            if (Application.isPlaying) { UnityEngine.Object.Destroy(ink); UnityEngine.Object.Destroy(flash); }
            else { UnityEngine.Object.DestroyImmediate(ink); UnityEngine.Object.DestroyImmediate(flash); }
        }
        private void ResetEffects()
        {
            ResetStrikes();
            // 整局重置/页面销毁：先关掉挂在稳定层的独立预警与印记，再清字典，避免文字留在战场。
            foreach (var pair in troops) { ClearWarn(pair.Value); if (pair.Value.Mark != null) pair.Value.Mark.gameObject.SetActive(false); }
            zhaoVisualMarks.Clear(); frameObservations.Clear(); DisplayFrame = 0; SimStep = 0;
            ResetSignature();
            strokes.Clear(); spare.Clear(); ground.Clear(); troops.Clear(); freeTroops.Clear();
            bossLabels.Clear(); bossObstacles.Clear(); leftBossId = 0;
            Array.Clear(officers, 0, officers.Length); Array.Clear(officerAura, 0, officerAura.Length);
            steedImage = null;
            focusMark = null; flashOverlay = null;
            alertUntil = shake = flashPower = quietUntil = wordEnd = refreshAt = playTime = 0; streak = streakTier = 0;
            LastAction = null; LastActionText = null; FrameActionLabels = null; ActionEventCount = PeakCombo = BlastEvents = HitCount = KillCount = 0;
            RawEventCount = RequestCount = MainFlashCount = AudioSubmitted = AudioPlayed = AudioMuted = AudioBudgetSkipped = AudioBlocked = ComboCueRequests = 0;
            AlertSubmitted = AlertPlayed = AlertDropped = 0; audioTrace = null;
            Array.Clear(castAt, 0, castAt.Length); Array.Clear(face, 0, face.Length);
            Array.Clear(heroPauseUntil, 0, heroPauseUntil.Length);
            ResetFeelPose();
            ResetV2Feel();
            feedback.Reset(); viewShake = Vector2.zero;
            if (view) view.anchoredPosition = Vector2.zero;
        }
        // 暂停、军帐、城破与切换减闪时清掉短暂画面，不补播、不残留位移；连破、峰值与去重状态留在同局。
        private void ResetTransient()
        {
            ResetStrikes();
            shake = flashPower = wordEnd = 0;
            if (report) SetAnnouncementOpacity(0);
            Array.Clear(heroPauseUntil, 0, heroPauseUntil.Length);
            viewShake = Vector2.zero;
            if (view) view.anchoredPosition = Vector2.zero;
            if (flashOverlay) flashOverlay.color = new Color(1, .92f, .7f, 0);
            if (focusMark) focusMark.gameObject.SetActive(false);
            for (int i = strokes.Count - 1; i >= 0; i--) { strokes[i].Pic.gameObject.SetActive(false); spare.Push(strokes[i].Pic); }
            strokes.Clear();
            // 暂停/军帐只清短暂受击表现，合法预警与有效枪印保留；重开另由 ResetEffects 清空。
            foreach (var pair in troops)
            {
                Troop s = pair.Value;
                s.LockEnd = s.ResistUntil = 0; s.Impact = Weight.Brush;
                s.PauseUntil = 0f; s.Red = 0f; s.HitUntil = 0f; s.HitDuration = 0f; s.HitPush = 0f;
                s.HitFire = false; s.HitDir = Vector2.zero;
                if (s.Figure != null) { s.Figure.material = null; s.Figure.color = Color.white; }
            }
        }
        private static Rect Cell(int k) { return new Rect(k % 2 * .5f, (2 - k / 2) / 3f, .5f, 1 / 3f); }
        // 0..2 旧将沿用 B6 的黑底墨迹图集；3..14 按总纲双列图集取格：左列 0/2/4，右列 1/3/5。
        private RawImage NewInk(Transform parent, int hero)
        {
            var v = ui.Rect(parent, "墨迹", 0, 0, 1, 1).gameObject.AddComponent<RawImage>();
            Pivot(v.rectTransform); v.material = ink; v.raycastTarget = false;
            if (hero >= 3) v.texture = pairAtlas[(hero - 3) / 2]; else v.texture = triInk;
            return v;
        }
        private static int HeroCellIndex(int hero, int stage)
        {
            if (hero < 3)
            {
                return hero == 0 ? (stage == 0 ? 0 : stage == 1 ? 1 : 3)
                    : hero == 1 ? (stage == 0 ? 2 : stage == 1 ? 3 : 4)
                    : (stage == 0 ? 5 : stage == 1 ? 4 : 3);
            }
            int side = (hero - 3) % 2;
            return side + 2 * stage;
        }
        private Rect HeroCell(int hero, int stage)
        {
            return Cell(HeroCellIndex(hero, stage));
        }
        // 普通招保留基础格；只有对应觉醒真正提供的招式段才取觉醒格，避免所有招都变大招。
        private int ActionStage(int hero, BattleEvent e)
        {
            int awaken = draft.Awaken[hero];
            // 三将只读稳定动作键，不解析中文名称或按范围猜招。
            if (!LegacyTrioFeel && hero >= 0 && hero <= 2)
            {
                string key = e.ActionKey ?? "";
                if (hero == 0)
                {
                    if (key == "guan.duel" || key == "guan.qi") return awaken >= 2 ? 2 : 0;
                    if (key == "guan.chain" || key == "guan.dragon_shock") return awaken >= 1 ? 1 : 0;
                    if (key == "guan.cut") return awaken >= 1 ? 1 : 0;
                    return 0;
                }
                if (hero == 1)
                {
                    if (key == "zhao.dash" || key == "zhao.final") return awaken >= 2 ? 2 : 0;
                    if (key == "zhao.return" || key == "zhao.echo" || key == "zhao.mark_splash" || key == "zhao.turn") return awaken >= 1 ? 1 : 0;
                    return 0;
                }
                if (key == "zhou.surge") return awaken >= 1 ? 1 : 0;
                if (key == "zhou.fire.second") return 1;
                if (key == "zhou.chibi" || key == "zhou.burnout") return awaken >= 2 ? 2 : 1;
                if (key == "zhou.wildfire") return awaken >= 1 ? 1 : 0;
                return 0;
            }
            if (awaken <= 0) return 0;
            string tag = (e.Kind ?? "") + "|" + (e.Text ?? "");
            if (awaken == 1)
            {
                switch (hero)
                {
                    case 0: if (tag.Contains("龙震") || tag.Contains("续刀")) return 1; break;
                    case 1: if (tag.Contains("枪印溅射")) return 1; break;
                    case 2: if (tag.Contains("火浪")) return 1; break;
                    case 3: if (tag.Contains("当阳收拢")) return 1; break;
                    case 4: if (tag.Contains("铁骑")) return 1; break;
                    case 5: if (tag.Contains("百步")) return 1; break;
                    case 6: if (tag.Contains("逍遥伏兵")) return 1; break;
                    case 7: if (tag.Contains("古之恶来")) return 1; break;
                    case 8: if (tag.Contains("回潮")) return 1; break;
                    case 10: if (tag.Contains("千里冰封")) return 1; break;
                    case 11: if (tag.Contains("横江破阵")) return 1; break;
                    case 12: if (tag.Contains("连营")) return 1; break;
                    case 14: if (tag.Contains("枭姬连珠")) return 1; break;
                }
            }
            else if (awaken == 2)
            {
                switch (hero)
                {
                    case 0: if (tag.Contains("刀气") || tag.Contains("单刀")) return 2; break;
                    case 1: if (tag.Contains("七进") || tag.Contains("段连突")) return 2; break;
                    case 2: if (tag.Contains("爆燃")) return 2; break;
                    case 3: if (tag.Contains("传声")) return 2; break;
                    case 4: if (tag.Contains("回环")) return 2; break;
                    case 5: if (tag.Contains("归心")) return 2; break;
                    case 6: if (tag.Contains("破阵")) return 2; break;
                    case 7: if (tag.Contains("辕门")) return 2; break;
                    case 8: if (tag.Contains("独眼") || tag.Contains("余震")) return 2; break;
                    case 9: if (tag.Contains("埋伏")) return 2; break;
                    case 10: if (tag.Contains("碎玉惊雷")) return 2; break;
                    case 11: if (tag.Contains("江东小霸王")) return 2; break;
                    case 12: if (tag.Contains("夷陵伏火")) return 2; break;
                    case 13: if (tag.Contains("截江") || tag.Contains("锦帆")) return 2; break;
                    case 14: if (tag.Contains("一炮定音")) return 2; break;
                }
            }
            return 0;
        }
        private Rect HeroCellForCard(int hero, int awaken)
        {
            int stage = awaken == 0 ? 0 : awaken == 1 ? 1 : 2;
            return HeroCell(hero, stage);
        }
        private void StrokeAt(int hero, int cell, Vector2 a, Vector2 b, float width, float height, float life, float angle, float turn = 0, float opacity = 1, int kind = 0, float delay = 0, Color? hue = null, int stage = -1, float startSim = -1, int glyph = -1, float endSim = -1)
        {
            if (strokes.Count >= 96 && kind == 2) return;
            if (strokes.Count >= 140) return;
            var pic = spare.Count > 0 ? spare.Pop() : NewInk(air, hero);
            Rect uv;
            if (glyph >= 0)
            {
                pic.material = null;
                pic.texture = signature;
                uv = SignatureCell(hero, glyph);
            }
            else
            {
                // 专属图和旧墨迹共用对象池，出池时必须同时恢复材质与纹理。
                pic.material = ink;
                pic.texture = hero >= 3 ? pairAtlas[(Mathf.Clamp(hero, 3, 14) - 3) / 2] : triInk;
                int resolved = cell >= 0 ? cell : HeroCellIndex(hero, stage < 0 ? 0 : stage);
                uv = Cell(resolved);
                if (hero == 14 && resolved == 1) { uv.x += uv.width; uv.width = -uv.width; }
            }
            if (cell < 0 && Mathf.Abs(angle) > 90 && Mathf.Abs(angle) < 270) { uv.y += uv.height; uv.height = -uv.height; }
            pic.uvRect = uv; pic.gameObject.SetActive(true); pic.rectTransform.SetAsLastSibling();
            if (endSim <= 0f && startSim > 0f && startSim <= Session.Time + .0001f) startSim = -1f;
            strokes.Add(new Stroke { Pic = pic, A = a, B = b, Start = startSim > 0 ? -1f : playTime + delay, StartSim = startSim, EndSim = endSim, Life = life, W = width, H = height, Angle = angle, Turn = turn, Opacity = opacity, Kind = kind, Hue = hue ?? Color.white });
        }
        private void Paint(float now)
        {
            float simNow = Session.Time;
            for (int i = strokes.Count - 1; i >= 0; i--)
            {
                Stroke s = strokes[i]; var img = s.Pic;
                // 飞行段按模拟时钟到达目标，变速不会让箭矢晚于伤害。
                if (s.EndSim > 0f)
                {
                    float progress = Mathf.InverseLerp(s.StartSim, s.EndSim, simNow);
                    Position(img.rectTransform, Vector2.Lerp(s.A, s.B, progress));
                    img.rectTransform.sizeDelta = new Vector2(s.W, s.H);
                    img.rectTransform.localRotation = Quaternion.Euler(0, 0, s.Angle);
                    img.color = new Color(1, 1, 1, s.Opacity);
                    if (progress < 1f) continue;
                    s.Start = now; s.StartSim = s.EndSim = -1; s.A = s.B;
                }
                if (s.StartSim > 0f)
                {
                    if (simNow + .0001f < s.StartSim) { img.color = Color.clear; continue; }
                    if (s.Start < 0f) s.Start = now;
                }
                float t = (now - s.Start) / s.Life;
                if (t >= 1) { img.gameObject.SetActive(false); spare.Push(img); strokes.RemoveAt(i); continue; }
                if (t < 0) { img.color = Color.clear; continue; }
                float a = Mathf.Clamp01((1 - t) * (s.Kind == 1 ? 5 : 1.65f));
                float u = s.Kind == 1 ? t : 1 - (1 - t) * (1 - t);
                float k = s.Kind == 1 ? 1 : s.Kind == 2 ? 1 - .6f * t : .48f + .65f * Mathf.Sqrt(t);
                img.color = new Color(s.Hue.r, s.Hue.g, s.Hue.b, a * s.Opacity);
                var rt = img.rectTransform; Position(rt, Vector2.Lerp(s.A, s.B, u));
                rt.sizeDelta = new Vector2(s.W * k, s.H * k); rt.localRotation = Quaternion.Euler(0, 0, s.Angle + s.Turn * u);
            }
        }
        private void Ground(int i, int cell, Vector2 c, float w, float h, float a, float angle = 0, Color? hue = null, int hero = 3)
        {
            if (i == ground.Count) ground.Add(NewInk(field, hero));
            var pic = ground[i]; pic.gameObject.SetActive(true);
            Texture2D want = hero >= 3 ? pairAtlas[(Mathf.Clamp(hero, 3, 14) - 3) / 2] : triInk;
            if (pic.texture != want) pic.texture = want;
            pic.uvRect = Cell(cell);
            Color tint = hue ?? Color.white; pic.color = new Color(tint.r, tint.g, tint.b, a);
            Position(pic.rectTransform, c); pic.rectTransform.sizeDelta = new Vector2(w, h); pic.rectTransform.localRotation = Quaternion.Euler(0, 0, angle);
        }
        private void Zones(float now)
        {
            if (LegacyTrioFeel) { LegacyZones(now); return; }
            Session.GetEndlessZones(zoneBuffer); int n = 0;
            for (int z = 0; z < zoneBuffer.Count; z++)
            {
                var f = zoneBuffer[z];
                // 火区从真实落地时刻开始显示；到期或尚未落地都不画有效圈。
                if (now + .0001f < f.Start || now >= f.End) continue;
                float a = Mathf.Clamp01(Mathf.Min((f.End - now) * 2f, (now - f.Start) * 8f + .18f));
                // 有效范围仍按模拟时间。叠火时只收敛装饰火舌，避免倍速下盖过兵线。
                float motion = HasSignature ? playTime : now;
                if (HasSignature) a *= ReduceFlash ? .42f : zoneBuffer.Count > 2 ? .57f : .78f;
                Vector2 p = Spot(f.At); float pulse = Mathf.Sin(motion * 13 + p.x * .1f);
                int h = f.Hero; Color hue = h == 2 ? new Color(1f, .86f, .68f) : HeroHue(h);
                Ground(n++, 4, p + Vector2.down * 14, f.Radius * 2.38f, 205 + 10 * pulse, a, 0, hue, h);
                for (int j = -1; j <= 1; j++)
                {
                    if (HasSignature && j != 0 && (ReduceFlash || zoneBuffer.Count > 2)) continue;
                    float flick = Mathf.Sin(17 * motion + 1.3f * j + p.x) + Mathf.Cos(11 * motion + 4 * j);
                    float ht = 126 + 18 * flick;
                    Ground(n++, 5, p + new Vector2(f.Radius * .5f * j + flick * 5, -ht * .35f), ht * .93f, ht, a * .9f, flick * 4, hue, h);
                }
            }
            // 连营/烈火封江：相邻真实火区之间常驻暗火带；没有两处有效火区时不画。
            bool band = draft != null && (draft.Awaken[2] == 1 || draft.CardLevel(2, 3) > 0);
            if (band)
            {
                for (int i = 0; i + 1 < zoneBuffer.Count; i++)
                {
                    var a = zoneBuffer[i]; var b = zoneBuffer[i + 1];
                    if (now < a.Start || now < b.Start || now >= a.End || now >= b.End) continue;
                    Vector2 pa = Spot(a.At), pb = Spot(b.At); float dist = Vector2.Distance(pa, pb);
                    if (dist < 1f) continue;
                    Vector2 mid = (pa + pb) * .5f;
                    Ground(n++, 4, mid + Vector2.down * 8, dist + 92f, 78f, .26f, Angle(pa, pb), new Color(.38f, .13f, .06f), 2);
                }
            }
            // 赤壁鏖兵：仅真实双火相交时画两层炭纹，不把并排火区或单火区冒充重叠。
            if (draft != null && draft.Awaken[2] == 2)
            {
                for (int i = 0; i < zoneBuffer.Count; i++)
                {
                    var a = zoneBuffer[i]; if (now < a.Start || now >= a.End) continue;
                    for (int j = i + 1; j < zoneBuffer.Count; j++)
                    {
                        var b = zoneBuffer[j]; if (now < b.Start || now >= b.End) continue;
                        Vector2 pa = Spot(a.At), pb = Spot(b.At); float dist = Vector2.Distance(pa, pb);
                        if (dist >= a.Radius + b.Radius) continue;
                        Vector2 mid = Vector2.Lerp(pa, pb, .5f);
                        float overlap = Mathf.Max(24f, Mathf.Min(a.Radius, b.Radius) * .72f);
                        Ground(n++, 3, mid + Vector2.down * 6, overlap * 1.8f, overlap * 1.3f, .34f, 0, new Color(.16f, .05f, .03f), 2);
                        Ground(n++, 4, mid + Vector2.down * 4, overlap * 1.25f, overlap * .9f, .46f, 18, new Color(.28f, .09f, .04f), 2);
                    }
                }
            }
            for (; n < ground.Count; n++) ground[n].gameObject.SetActive(false);
        }
        private void SpawnHero(int h)
        {
            int idx = Session.Endless != null ? Session.Endless.Roster.IndexOf(h) : -1;
            if (idx < 0 || idx >= Session.Heroes.Count) return;
            var p = Spot(Session.Heroes[idx].Position);
            if (h == 1 && poses[h,8]) CreateSteed();
            RectTransform heroParent = heroLayer != null ? heroLayer : army;
            for (int i = 0; i < 4; i++) ui.Circle(heroParent, "脚下暗影", p.x - 63 + i * 6, p.y - 10 + i * 2, 126 - i * 12, 28 - i * 4, new Color(.09f, .059f, .02f, .16f));
            var aura = ui.Picture(heroParent, UiSkin.HeroAuraGlow, 0, 0, 320, 276);
            Pivot(aura.rectTransform, .5f, .5f); aura.color = new Color(1, 1, 1, 0); officerAura[h] = aura;
            if (IsGuijin) NightCrest(heroParent, h, draft.Awaken[h], p.x, p.y - 104, 190, true);
            var figure = IsGuijin ? ui.Box(heroParent, "守将_" + h, 0, 0, 226, 226, Color.white, false)
                : ui.Picture(heroParent, "Game/Characters/" + EndlessRoster.Get(h).Id, 0, 0, 226, 226);
            figure.preserveAspect = true;
            if (IsV2 || (Session.AutoEndless && draft.Awaken[h] > 0)) figure.sprite = Look(h, draft.Awaken[h]);
            bool painted = IsGuijin && GuijinHero(h) != null;
            if (painted) figure.rectTransform.sizeDelta = Vector2.one * (Session.IsDiexia ? 132 : h == 0 ? 176 : 188);
            Pivot(figure.rectTransform, .5f, painted ? .04f : .14f); Position(figure.rectTransform, p);
            if (h == 1 && poses[h,0]) figure.gameObject.AddComponent<GuijinPoseEdge>();
            officers[h] = figure; ResetHeroPose(h); face[h] = poses[h,0] ? -1 : 1;
            if (Session.AutoEndless)
            {
                // 独立热区不随攻击动作翻转或震动；节点名保留兼容旧检查，回调按 heroId 绑定。
                var area = ui.Box(stable, "查阅武将_" + idx, p.x - 105, p.y - 190, 210, 212, Color.clear, false);
                area.raycastTarget = true;
                BindInspectHero(area.rectTransform, h);
            }
        }
        private void HeroesView(float now)
        {
            var d = draft;
            for (int i = 0; i < Session.Heroes.Count && i < d.Roster.Count; i++)
            {
                int h = d.Roster[i]; if (officers[h] == null) continue;
                var rt = officers[h].rectTransform; float t = playTime - castAt[h]; var p = Spot(Session.Heroes[i].Position);
                if (IsV2)
                {
                    UpdateV2HeroStance(h, p, rt, officerAura[h], now);
                    if (Session.IsDiexia && (poses[h,0] || (h == 0 && originalLook[h]))) rt.localScale *= .72f;
                    continue;
                }
                if (!LegacyTrioFeel && IsTrioHero(h))
                {
                    if (playTime >= heroPauseUntil[h]) TrioHeroPose(playTime, h, p, rt);
                }
                else if (playTime >= heroPauseUntil[h])
                {
                    float wind = h == 0 ? .20f : .10f;
                    float pull = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / wind));
                    float press = Mathf.Sin(Mathf.PI * Mathf.Pow(Mathf.Clamp01((t - wind) / .35f), .58f));
                    float force = press * 20 - pull * 6;
                    rt.localScale = new Vector3(face[h], 1, 1);
                    rt.localRotation = Quaternion.Euler(0, 0, face[h] * (pull * 6 - press * 10));
                    Position(rt, p + new Vector2(force * face[h], 1.2f * Mathf.Sin(now * 2 + h) - press * 3));
                }
                var aura = officerAura[h];
                if (aura != null)
                {
                    int aw = d.Awaken[h]; Color tint = HeroHue(h);
                    float alpha = (aw > 0 ? .30f : i == selectedSeat ? .24f : .07f) + .07f * Mathf.Sin(now * 3.1f + h);
                    if (t >= 0f && t < .45f) alpha = Mathf.Max(alpha, Mathf.Clamp01(1f - t / .45f) * .42f);
                    aura.color = new Color(tint.r, tint.g, tint.b, alpha);
                    Position(aura.rectTransform, p + new Vector2(0, -86));
                    aura.rectTransform.localScale = Vector3.one * (1f + .05f * Mathf.Sin(now * 2.7f + h));
                }
            }
        }
        private Troop GetSoldier(EnemyUnit e)
        {
            Troop s;
            if (troops.TryGetValue(e.Id, out s)) return s;
            if (freeTroops.Count > 0) s = freeTroops.Pop();
            else
            {
                RectTransform troopParent = troopLayer != null ? troopLayer : army;
                s = new Troop(); s.Root = ui.Rect(troopParent, "敌军", 0, 0, 1, 1);
                s.Foot = ui.Circle(s.Root, "足影", -29, -7, 58, 16, new Color(.1f, .065f, .02f, .43f));
                s.Layer = ui.Rect(s.Root, "兵将图", 0, 0, 1, 1);
                s.Figure = ui.Box(s.Layer, "兵", 0, 0, 100, 100, Color.white, false);
                s.Figure.preserveAspect = true; Pivot(s.Figure.rectTransform, .5f, .09f);
                s.Bar = ui.Box(s.Root, "剩余", -21, -82, 42, 4, UiFactory.Hex("D44327"), false);
                s.Warn = Type(stable, "", 0, 0, BossNameWidth, 34, 22, silk);
                var outline = s.Warn.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color(.075f,.035f,.02f,.94f);
                outline.effectDistance = new Vector2(1.5f, -1.5f);
                // 小型银蓝枪印复用现有图集，挂在兵身层跟随目标，不挡血条与预警。
                // 与其余墨迹共用 InkEdge 去黑底材质：直接贴黑底 JPG 会在敌群中露出黑方块。
                s.Mark = ui.Rect(s.Layer, "枪印", 0, 0, 1, 1).gameObject.AddComponent<RawImage>();
                Pivot(s.Mark.rectTransform, .5f, .5f); s.Mark.material = ink;
                s.Mark.texture = triInk; s.Mark.uvRect = Cell(2);
                s.Mark.raycastTarget = false; s.Mark.color = new Color(.72f, .90f, 1f, .96f);
            }
            s.LockEnd = s.ResistUntil = 0; s.Impact = Weight.Brush;
            if (s.Root.parent != troopLayer) s.Root.SetParent(troopLayer,false);
            s.PauseUntil = 0f; s.Layer.anchoredPosition = Vector2.zero; s.Root.gameObject.SetActive(true); s.Root.SetAsLastSibling(); s.Unit = e;
            s.Scale = e.Definition.IsBoss ? 178 : e.Definition.Id == "elite" ? 116 : 92;
            float pivot = .09f;
            if (IsV2 && e.Definition.IsBoss)
            {
                switch (e.Definition.CharacterId)
                {
                    case "lv_bu": case "cao_cao": s.Scale = 225; pivot = .14f; break;
                    case "gao_shun": s.Scale = 200; pivot = .11f; break;
                    case "yan_liang": s.Scale = 182; pivot = .11f; break;
                    case "zhang_liao": case "guan_yu": case "sima_yi": s.Scale = 184; pivot = .14f; break;
                }
                if (EndlessV2Enemies.IsDeputy(e.Definition.Id)) s.Scale *= .91f;
            }
            Pivot(s.Figure.rectTransform, .5f, pivot);
            s.Foot.color = IsV2 && e.Definition.IsBoss ? new Color(.86f,.12f,.04f,.8f) : new Color(.1f,.065f,.02f,.43f);
            s.Figure.rectTransform.sizeDelta = Vector2.one * s.Scale;
            s.Figure.sprite = (IsGuijin ? GuijinGuard(e, s) : null) ?? ui.LoadSprite(e.Definition.SpriteId);
            s.Figure.color = Color.white; s.Figure.material = null;
            s.Red = s.Out = s.HitUntil = s.HitPush = s.HitDuration = 0; s.HitFire = false; s.HitDir = Vector2.zero;
            s.LastX = e.Position.X; s.Dir = 1;
            s.Travel = s.LastTravel = BattleSession.RouteDistanceOf(e);
            s.LastFrame = playTime; s.SlideUntil = 0;
            // 对象池借出：按当前单位重新绑定名称、状态、位置与可见性。
            bool boss = e.Definition.IsBoss;
            if (boss && !s.BossTrack)
            {
                if (IsGuijin)
                {
                    s.Pointer = ui.Box(heroLayer, "首领指向", 0, 0, 0, 3, UiFactory.Hex("FFAC78"), false);
                    s.Pointer.rectTransform.SetAsFirstSibling();
                    Pivot(s.Pointer.rectTransform, 0, .5f);
                }
                // 名字、满血底槽和数值共用脚下锚点。只为当过首领的池对象创建底槽。
                Line(s.Warn.transform, 5, 32, 166, 28, Bronze);
                s.BossTrack = ui.Box(s.Warn.transform, "首领血槽", 6, 33, 164, 26, UiFactory.Hex("371E18"), false);
                s.LostHealth = Line(s.BossTrack.transform, 2, 2, 0, 22, gold);
                s.Health = Type(s.BossTrack.transform, "", 0, -4, 164, 34, 18, Color.white);
                InkShadow(s.Health);
            }
            s.Bar.rectTransform.SetParent(boss ? s.BossTrack.rectTransform : s.Root, false);
            if (boss)
            {
                s.Bar.rectTransform.SetSiblingIndex(1);
                s.LostHealth.rectTransform.sizeDelta = new Vector2(0, 22);
            }
            s.Warn.gameObject.SetActive(boss);
            s.Warn.text = boss ? e.Definition.Name : "";
            if (s.Mark != null) s.Mark.gameObject.SetActive(false);
            // 新兵入列时按纵深插入，前排不会被后刷出的远排覆盖。支援兵和首领保持可点选。
            if (IsGuijin && !boss && !EndlessV2Enemies.IsSupport(e.Definition.Id))
            {
                int insert = s.Root.GetSiblingIndex();
                foreach (var existing in troops.Values)
                {
                    if (existing.Root.parent != troopLayer) continue;
                    EnemyUnit other = existing.Unit;
                    if (other.Definition.IsBoss || EndlessV2Enemies.IsSupport(other.Definition.Id) ||
                        other.V2LaneOffset > e.V2LaneOffset)
                        insert = Mathf.Min(insert, existing.Root.GetSiblingIndex());
                }
                s.Root.SetSiblingIndex(insert);
            }
            troops.Add(e.Id, s); return s;
        }

        // 印记跟随兵身；只按当前敌人 ID 与所属根施法显示，首领稍大以免被立绘淹没。
        private void UpdateZhaoMark(Troop s, bool boss)
        {
            if (s.Mark == null) return;
            HashSet<int> roots;
            bool visible = zhaoVisualMarks.TryGetValue(s.Unit.Id, out roots) && roots.Count > 0;
            s.Mark.gameObject.SetActive(visible);
            if (!visible) return;
            float sz = boss ? 34f : 26f;
            s.Mark.rectTransform.sizeDelta = new Vector2(sz, sz);
            s.Mark.rectTransform.anchoredPosition = new Vector2(s.Scale * .34f, s.Scale * .55f);
            s.Mark.color = new Color(.72f, .90f, 1f, .96f);
        }
        private static string BossLife(float value)
        {
            return value >= 10000 ? (value / 10000f).ToString("0.#") + "万" : Mathf.CeilToInt(value).ToString();
        }

        // 名签与血槽占 176×62，始终预留两行预警，蓄力开始或结束都不移动点击区。
        private const float BossNameWidth = 176, BossPlateHeight = 62, BossWarningHeight = 68;
        private const float BossBlockHeight = BossPlateHeight + BossWarningHeight;
        private const float BossPlateGap = 8;
        private readonly List<Troop> bossLabels = new List<Troop>(2);
        private readonly List<Rect> bossObstacles = new List<Rect>(8);
        private int leftBossId;
        private static float BossBlend(float t) { return Mathf.SmoothStep(0, 1, t); }

        private Vector2 BossLabelGoal(Vector2 foot, int side, bool paired)
        {
            float gap = paired ? (BossNameWidth + BossPlateGap) * .5f : 0f;
            float top = foot.y + 6;
            float lateral = 0;
            // 先在靠近阵台时逐渐让出空间。仅按稳定脚点计算，不跟随受击和镜头晃动。
            foreach (var h in Session.Heroes)
            {
                Vector2 post = Spot(h.Position);
                float near = BossBlend((310 + gap - Mathf.Abs(foot.x - post.x)) / 110);
                if (post.y > 450)
                {
                    near *= Session.IsDiexia ? BossBlend((foot.y - 420) / 105) : BossBlend((foot.y - 396) / 70);
                    // 到阵台正下方再向侧面引出，避免在角落横跳或贴在守将脚下。
                    float center = BossBlend((196 - Mathf.Abs(foot.x - post.x)) / 160);
                    lateral = Mathf.Max(lateral, center * BossBlend((post.y - foot.y + 35) / 95));
                }
                else if (!Session.IsDiexia) continue;
                top = Mathf.Lerp(top, Mathf.Max(top, post.y + 35), near);
            }
            // 叠峡中段的两座石台之间足够并排放两条。先把整组移入空隙，靠近台心才绕行。
            if (paired && Session.IsDiexia && foot.y >= 495 && foot.y < 735)
            {
                // 过渡期间两侧各留 8 像素，避免后放的血槽被挤到另一行。
                float half = 111 + BossNameWidth * .5f + gap + BossPlateGap;
                float center = Mathf.Clamp(foot.x, Session.PostPosition(3).X + half, Session.PostPosition(4).X - half);
                float distance = Mathf.Abs(foot.x - center);
                top = Mathf.Lerp(foot.y + 6, top, BossBlend((distance - 18) / 88));
                foot.x = Mathf.Lerp(center, foot.x, BossBlend((distance - 106) / 108));
            }
            // 夜战桥头从上排守将头顶绕行。叠峡石桥借用两排守将之间的空带。
            if (!Session.IsDiexia && foot.y < 450)
            {
                float rise = BossBlend(Mathf.Min((foot.x - 350 + gap) / 155, (380 - foot.y) / 90));
                float flank = BossBlend(Mathf.Min((foot.x - 210 + gap) / 140, (450 - foot.y) / 70));
                if (paired) flank *= BossBlend((1740 - foot.x) / 135);
                gap = Mathf.Lerp(gap, 168, flank);
                top = Mathf.Lerp(top, 138, rise);
            }
            else if (Session.IsDiexia && foot.y < 495)
            {
                float rise = BossBlend(Mathf.Min((foot.x - 434 + gap) / 85, (974 + gap - foot.x) / 80));
                float flank = BossBlend(Mathf.Min((foot.x - 314 + gap) / 120, (1015 + gap - foot.x) / 100));
                gap = Mathf.Lerp(gap, 168, flank);
                top = Mathf.Lerp(top, 360, rise);
            }
            if (!paired) gap = Mathf.Max(gap, lateral * 156 * BossBlend((foot.y - 387) / 80));
            gap = Mathf.Lerp(gap, 168, BossBlend((foot.y - 705) / 50));
            float x = paired ? Mathf.Clamp(foot.x, 96 + gap, 1824 - gap) : foot.x;
            return new Vector2(x + side * gap - BossNameWidth * .5f, top);
        }

        private Rect FreeBossLabel(Vector2 goal, bool above)
        {
            // 拐弯、靠边或临时补将时，最近空位必在原位置或某个障碍边界上。
            if (above) goal.y -= BossWarningHeight;
            const float right = 1920 - BossPlateGap - BossNameWidth;
            const float bottom = 895 - BossBlockHeight;
            float upper = above ? 70 : 120;
            Rect best = new Rect(Mathf.Clamp(goal.x, BossPlateGap, right), Mathf.Clamp(goal.y, upper, bottom),
                BossNameWidth, BossBlockHeight);
            float cost = float.PositiveInfinity;
            int count = bossObstacles.Count;
            for (int y = -1; y < count * 2; y++)
            {
                float top = y < 0 ? goal.y : y % 2 == 0 ? bossObstacles[y / 2].yMin - BossBlockHeight : bossObstacles[y / 2].yMax;
                top = Mathf.Clamp(top, upper, bottom);
                if ((top - goal.y) * (top - goal.y) >= cost) continue;
                for (int x = -1; x < count * 2; x++)
                {
                    float left = x < 0 ? goal.x : x % 2 == 0 ? bossObstacles[x / 2].xMin - BossNameWidth : bossObstacles[x / 2].xMax;
                    var rect = new Rect(Mathf.Clamp(left, BossPlateGap, right), top, BossNameWidth, BossBlockHeight);
                    float distance = (rect.position - goal).sqrMagnitude;
                    if (distance >= cost) continue;
                    bool free = true;
                    foreach (Rect obstacle in bossObstacles)
                        if (rect.Overlaps(obstacle)) { free = false; break; }
                    if (!free) continue;
                    best = rect;
                    cost = distance;
                    if (cost == 0f) return best;
                }
            }
            return best;
        }

        private void LayoutBossLabels()
        {
            bossObstacles.Clear();
            foreach (var hero in Session.Heroes)
                bossObstacles.Add(new Rect(hero.Position.X - 111, hero.Position.Y - 196, 222, 224));
            // 两将接近时渐进并排，行进到弯道或脚点重叠时保留原有左右顺序。
            float together = bossLabels.Count == 2 ? BossBlend((390 - Vector2.Distance(bossFeet[0], bossFeet[1])) / 180) : 0;
            if (together <= 0) leftBossId = 0;
            else if (leftBossId != bossLabels[0].Unit.Id && leftBossId != bossLabels[1].Unit.Id)
                leftBossId = bossLabels[bossFeet[0].x <= bossFeet[1].x ? 0 : 1].Unit.Id;
            for (int i = 0; i < bossLabels.Count; i++)
            {
                Troop troop = bossLabels[i];
                Vector2 foot = bossFeet[i];
                Vector2 goal = together < 1 ? BossLabelGoal(foot, -1, false) : Vector2.zero;
                if (together > 0)
                {
                    var group = new Vector2((bossFeet[0].x + bossFeet[1].x) * .5f, Mathf.Max(bossFeet[0].y, bossFeet[1].y));
                    int side = troop.Unit.Id == leftBossId ? -1 : 1;
                    goal = Vector2.Lerp(goal, BossLabelGoal(group, side, true), together);
                }
                troop.WarningAbove = goal.y < 205;
                Rect best = FreeBossLabel(goal, troop.WarningAbove);
                bossObstacles.Add(new Rect(best.x - BossPlateGap, best.y - 4, best.width + 2 * BossPlateGap, best.height + 8));
                Vector2 at = new Vector2(best.x, best.y + (troop.WarningAbove ? BossWarningHeight : 0));
                Position(troop.Warn.rectTransform, at);
                // 指向线从边缘连到红色脚圈，放在守将身后，不能穿过脸和武将名。
                var line = troop.Pointer;
                Vector2 start = new Vector2(Mathf.Clamp(foot.x - at.x, 6, BossNameWidth - 6), foot.y < at.y ? 4 : 46);
                Vector2 delta = foot - at - start;
                line.enabled = delta.sqrMagnitude > 36 * 36;
                if (!line.enabled) continue;
                line.rectTransform.anchoredPosition = new Vector2(at.x + start.x, -at.y - start.y) - view.anchoredPosition;
                line.rectTransform.sizeDelta = new Vector2(delta.magnitude - 20, 3);
                line.rectTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(-delta.y, delta.x) * Mathf.Rad2Deg);
            }
        }

        private void Soldiers(float now)
        {
            Text previousLabel = null;
            bossFeet.Clear();
            bossLabels.Clear();
            foreach (var e in Session.Enemies) GetSoldier(e);
            retired.Clear();
            foreach (var pair in troops)
            {
                Troop s = pair.Value; EnemyUnit e = s.Unit; bool boss = e.Definition.IsBoss;
                // 仅在视觉命中时扣减血条。等待最后一击期间不重建死亡首领预警。
                float visibleHp = e.Health + PendingDamage(pair.Key);
                bool done = e.Health <= 0 || e.Progress >= 1;
                bool fading = done && (visibleHp <= 0 || e.Progress >= 1);
                if (done)
                {
                    // 首领死亡或漏城：立即撤掉危险提示并清掉过期印记，独立文字节点不再留在战场。
                    ClearWarn(s);
                    if (s.Mark != null) s.Mark.gameObject.SetActive(false);
                    zhaoVisualMarks.Remove(pair.Key);
                    if (fading && s.Out == 0) s.Out = now;
                }
                float death = fading ? (now - s.Out) / .24f : 0;
                if (death >= 1) { retired.Add(pair.Key); continue; }
                // 只插值路程，再沿原路取点。连续牵引从当前画面点接续，死亡时固定脚底。
                float travel = BattleSession.RouteDistanceOf(e);
                float dt = playTime - s.LastFrame;
                if (!done && !boss)
                {
                    float shift = Mathf.Abs(travel - s.LastTravel);
                    if (shift > 18f || travel < s.LastTravel)
                        s.SlideUntil = playTime + Mathf.Clamp(shift / 1700f, .11f, .34f);
                    float remaining = s.SlideUntil - s.LastFrame;
                    float next = remaining > dt ? Mathf.Lerp(s.Travel, travel, dt / remaining) : travel;
                    // 同一批敌兵可能先被携带再受牵引，不能让短牵引把尚未完成的长冲锋压成一帧。
                    s.Travel = Mathf.MoveTowards(s.Travel, next, Mathf.Min(38f, 1750f * dt));
                }
                s.LastFrame = playTime;
                s.LastTravel = travel;
                Vector2 pos = Spot(boss || s.Travel == travel ? e.Position : Session.SoldierPositionAt(e, s.Travel));
                if (Mathf.Abs(pos.x - s.LastX) > .1f) s.Dir = Mathf.Sign(pos.x - s.LastX);
                s.LastX = pos.x;
                if (!boss) pos.y += IsV2 ? e.V2LaneOffset * (Session.IsDiexia ? .56f : 1f) : (e.Id % 5 - 2) * 8.5f;
                float hit = s.HitDuration > 0f ? Mathf.Clamp01((s.Red - playTime) / s.HitDuration) : 0f;
                if (!done && frontTroops) SortByPost(s,pos);
                Position(s.Root, pos);
                UpdateZhaoMark(s, boss);
                var rt = s.Figure.rectTransform;
                // 局部顿挫只停被击者图像子节点，脚底、血条、预警与整队继续跟真实位置。
                if (playTime >= s.PauseUntil)
                {
                    // 行军朝向 s.Dir、受力向量 HitDir 与死亡退场三者分开；领域向量只在此转换一次 Y 轴。
                    bool reacting = IsV2 && !s.HitFire && hit > 0 && !ReduceFlash;
                    float recoil = hit;
                    if (reacting)
                    {
                        // 在最大位移处短暂停留，再缓出归位。脚点仍沿真实路径行军。
                        float hold = s.Impact == Weight.Heavy ? .27f : s.Impact == Weight.Solid ? .196f : 0;
                        float phase = Mathf.Clamp01(hit/(1-hold));
                        recoil = phase*phase*(3-2*phase);
                    }
                    Vector2 force = s.HitFire ? Vector2.zero : s.HitDir * (s.HitPush * recoil);
                    // 首领生存期间对合成后的最终向量做长度限制（非逐轴限幅）。
                    if (boss) force = Vector2.ClampMagnitude(force, 2f);
                    float stride = Mathf.Abs(Mathf.Sin(now * 13 + e.Id))*3;
                    if (reacting) stride *= 1-recoil;
                    rt.anchoredPosition = new Vector2(done && !reacting ? 0f : force.x, -force.y + stride + death*6);
                    bool whiteHit = Application.isPlaying && !ReduceFlash && playTime < s.HitUntil && !s.HitFire;
                    float bounce = whiteHit ? 1f + 0.08f * Mathf.Clamp01((s.HitUntil - playTime) / 0.085f) : 1f;
                    if (IsV2) bounce = 1;
                    float squash = reacting && !boss && playTime < s.LockEnd ?
                        (s.Impact == Weight.Heavy ? .075f : .03f) : 0;
                    rt.localScale = new Vector3(s.Dir * (bounce+squash*.55f),bounce-squash,1);
                    float tilt = s.Dir * (hit*8 + Mathf.Sin(now*12+e.Id)*2);
                    if (IsV2)
                    {
                        float lean = boss ? 1.5f : Mathf.Min(13f,s.HitPush*1.15f);
                        tilt = s.Dir*Mathf.Sin(now*12+e.Id)*2;
                        if (reacting) tilt = tilt*(1-recoil) - s.HitDir.x*lean*recoil;
                    }
                    rt.localRotation = Quaternion.Euler(0,0,s.HitFire ? 0f : tilt+s.Dir*death*36);
                    Material hitMat = whiteHit ? (UiVisualEffects.GetHitFlashMaterial() ?? flash) : (!ReduceFlash && hit > .52f && !s.HitFire && (!IsV2 || playTime < s.HitUntil) ? flash : null);
                    if (s.Figure.material != hitMat) s.Figure.material = hitMat;
                }
                // 受击结束（含持续火伤）一律恢复正常色，不残留火伤色调。
                if (IsV2 && !s.HitFire) hit *= ReduceFlash ? .28f : s.Impact == Weight.Brush ? .34f : .84f;
                s.Figure.color = hit <= 0f ? new Color(1, 1, 1, 1 - death)
                    : s.HitFire ? new Color(1, .88f - hit * .12f, .82f - hit * .18f, 1 - death)
                    : new Color(1, 1 - hit * .36f, 1 - hit * .5f, 1 - death);
                bool shielded = IsV2 && (e.V2Shield > 0 || e.V2GuardUntil > now);
                s.Bar.enabled = !fading && (boss || shielded || (visibleHp < e.MaxHealth &&
                    (!IsGuijin || visibleHp < e.MaxHealth * .28f || s.HitUntil > playTime - .24f)));
                s.Bar.color = new Color(.831f,.263f,.153f);
                float ratio = e.MaxHealth > 0 ? Mathf.Clamp01(visibleHp / e.MaxHealth) : 0;
                s.Bar.rectTransform.anchoredPosition = boss ? new Vector2(2, -2) : new Vector2(-21, s.Scale * .82f);
                s.Bar.rectTransform.sizeDelta = new Vector2((boss ? 160 : 42) * ratio, boss ? 22 : 4);
                if (IsV2)
                {
                    if (s.Rc7Shield == null && e.V2Shield > 0)
                        s.Rc7Shield = ui.Box(s.Bar.rectTransform.parent, "护盾条", 0, 0, 0, 4, UiFactory.Hex("63CBFF"), false);
                    if (s.Rc7Shield != null)
                    {
                        s.Rc7Shield.enabled = !done && e.V2Shield > 0;
                        s.Rc7Shield.rectTransform.anchoredPosition = s.Bar.rectTransform.anchoredPosition + new Vector2(0, boss ? 9f : 7f);
                        s.Rc7Shield.rectTransform.sizeDelta = new Vector2((boss ? 160f : 42f) * Mathf.Clamp01(e.V2Shield / e.MaxHealth), 4f);
                    }
                }
                // 只有存活首领才重建预警文字；已判定死亡或漏城的当帧不得把刚撤掉的节点再打开。
                if (boss && !done)
                {
                    bossFeet.Add(pos);
                    float remaining = s.Bar.rectTransform.sizeDelta.x;
                    float trail = Mathf.Max(remaining, s.LostHealth.rectTransform.sizeDelta.x - dt * 115);
                    s.LostHealth.rectTransform.sizeDelta = new Vector2(trail, 22);
                    if (IsGuijin) bossLabels.Add(s);
                    else Position(s.Warn.rectTransform, new Vector2(Mathf.Clamp(pos.x, 84, 1836) - 88, pos.y + 6));
                    s.Warn.gameObject.SetActive(true);
                    s.Warn.text = e.Definition.Name + (e.WarningUntil > now ? "  蓄势！" : "");
                    if (IsV2)
                    {
                        s.Root.SetAsLastSibling();
                        s.Warn.text = e.Definition.Name + (e.Rc7LivesRemaining > 0 ? " · 命结 " + e.Rc7LivesRemaining : "");
                        // 两将接近时把血槽向两侧分开，靠边时整体平移。
                        if (!IsGuijin && previousLabel != null)
                        {
                            Vector2 a = previousLabel.rectTransform.anchoredPosition;
                            Vector2 b = s.Warn.rectTransform.anchoredPosition;
                            if (Mathf.Abs(a.x-b.x)<184 && Mathf.Abs(a.y-b.y)<64)
                            {
                                float x = Mathf.Clamp((a.x+b.x)*.5f, 96, 1648);
                                float dir = a.x <= b.x ? 1 : -1;
                                previousLabel.rectTransform.anchoredPosition = new Vector2(x-92*dir,a.y);
                                s.Warn.rectTransform.anchoredPosition = new Vector2(x+92*dir,b.y);
                            }
                        }
                        previousLabel = s.Warn;
                    }
                    s.Warn.color = e.WarningUntil > now ? UiFactory.Hex("FFAE71") : silk;
                    s.Health.text = IsV2 ? BossLife(e.Health) + " / " + BossLife(e.MaxHealth)
                        : Mathf.CeilToInt(e.Health) + " / " + Mathf.CeilToInt(e.MaxHealth);
                }
                else ClearWarn(s);
            }
            if (bossLabels.Count > 0) LayoutBossLabels();
            // 退场完成：关闭独立文字节点、清内容并回收对象池；下次借出按新单位重新绑定。
            foreach (int id in retired)
            {
                var s = troops[id]; troops.Remove(id); s.Root.gameObject.SetActive(false);
                ClearWarn(s); if (s.Mark != null) s.Mark.gameObject.SetActive(false);
                freeTroops.Push(s);
            }
            // 目标失效、根动作结束或整局重置后回收过期印记视觉。
            if (zhaoVisualMarks.Count > 0)
            {
                var stale = new List<int>();
                foreach (var item in zhaoVisualMarks) if (!troops.ContainsKey(item.Key)) stale.Add(item.Key);
                foreach (int id in stale) zhaoVisualMarks.Remove(id);
            }
        }
        private float alertUntil;
        private void Announce(string msg)
        {
            report.text = msg;
            wordEnd = playTime + 1.42f;
            GuijinTheme.FitWash(reportWash, report);
            SetAnnouncementOpacity(1);
        }

        private void SetAnnouncementOpacity(float alpha)
        {
            report.color = new Color(1, .88f, .57f, alpha);
            if (!reportWash || !reportWash.enabled) return;
            reportWash.color = new Color(1, 1, 1, alpha);
            if (alpha == 0) reportWash.enabled = false;
        }
        private static int ComboTier(int count) { return count >= 60 ? 4 : count >= 40 ? 3 : count >= 25 ? 2 : count >= 12 ? 1 : 0; }
        private static string ComboTitle(int tier) { return tier >= 4 ? "万人莫敌" : tier == 3 ? "势不可挡" : tier == 2 ? "所向披靡" : tier == 1 ? "横扫千军" : "连破"; }
        private void KillBurst(Vector2 p, int hero)
        {
            if (strokes.Count >= 130) return;
            Color hue = HeroHue(hero);
            float tilt = (p.x + p.y * 3f) % 140f - 70f;
            StrokeAt(hero, -1, p, p + new Vector2(0, -4), 86, 76, .27f, tilt, 52, .9f, 0, 0, hue);
            for (int i = 0; i < 3 && strokes.Count < 134; i++)
            {
                float r = i * 2.17f + p.x * .013f; var v = new Vector2(Mathf.Cos(r) * 54, Mathf.Sin(r) * 40 - 20);
                StrokeAt(hero, -1, p, p + v, 27, 9, .22f + i * .025f, Angle(Vector2.zero, v), 0, .9f, 2, 0, i == 0 ? Color.white : hue);
            }
        }
        private static string LabelFor(string kind)
        {
            if (kind == "endless_blast") return "爆发";
            if (kind.StartsWith("endless_")) return kind.Substring(8);
            return kind;
        }
        private static bool BombChildBlast(BattleEvent e)
        {
            return e != null && e.Kind == "endless_blast" && e.Phase == "blast" && e.RootSequence != 0;
        }
        // 无尽阶段识别与去重在播放前完成：预览不抢主爆音，爆弹伤害圈不重复主爆光与主爆音。
        private void PlayEventAudio(BattleEvent e)
        {
            if (e == null) return;
            if (e.Kind == "endless_bomb" && (e.Phase == "launch" || e.Phase == "preview")) return;
            if (BombChildBlast(e)) return;
            bool alert = e.Kind == "boss_warning" || e.Kind == "boss_spawn" || e.Kind == "boss_phase" || e.Kind == "leak";
            if (AuditEnabled && alert) AlertSubmitted++;
            if (AuditEnabled) AudioSubmitted++;
            if (!GameAudio.SoundEnabled)
            {
                if (AuditEnabled) { AudioMuted++; if (alert) AlertDropped++; AppendAudioTrace(e.Kind + ":" + (e.ActionKey ?? "") + ":muted"); }
                return;
            }
            string reason; bool played = GameAudio.TryEvent(e, out reason);
            if (AuditEnabled)
            {
                if (played) { AudioPlayed++; if (alert) AlertPlayed++; }
                else if (reason == "muted") { AudioMuted++; if (alert) AlertDropped++; }
                else if (reason == "budget") { AudioBudgetSkipped++; if (alert) AlertDropped++; }
                else { AudioBlocked++; if (alert) AlertDropped++; }
                AppendAudioTrace(e.Kind + ":" + (e.ActionKey ?? "") + ":" + reason + ":" + GameAudio.LastSoundCue);
            }
        }
        private void PlayTelegraph(BattleEvent e)
        {
            if (e == null) return;
            if (AuditEnabled) AudioSubmitted++;
            if (!GameAudio.SoundEnabled)
            {
                if (AuditEnabled) { AudioMuted++; AppendAudioTrace("telegraph:" + e.HeroId + ":muted"); }
                return;
            }
            if (GameAudio.Telegraph(e))
            {
                if (AuditEnabled) { AudioPlayed++; AppendAudioTrace("telegraph:" + e.HeroId + ":played:" + GameAudio.LastSoundCue); }
            }
            else if (AuditEnabled) { AudioBudgetSkipped++; AppendAudioTrace("telegraph:" + e.HeroId + ":budget"); }
        }
        public void ResetFeelAudit()
        {
            RawEventCount = RequestCount = MainFlashCount = AudioSubmitted = AudioPlayed = AudioMuted = AudioBudgetSkipped = AudioBlocked =
                AlertSubmitted = AlertPlayed = AlertDropped = ComboCueRequests = 0;
        }
        private void OnEventVisual(BattleEvent e)
        {
            if (e == null || !e.Kind.StartsWith("endless_", StringComparison.Ordinal)) return;
            // 枪印通知只驱动印记状态，不画主光、不进三将动作演出。
            if (ZhaoMarkNotice(e)) return;
            if (BombChildBlast(e)) return;
            int h = EndlessRoster.IndexOf(e.HeroId);
            if (h < 0) return;
            // 只在有同名真实招式事件时提示，数值型秘技不虚报触发。
            int skill = Array.IndexOf(EndlessRoster.Get(h).Cards, e.Text);
            if (skill >= 3 && pendingSkills[h*9+skill])
            {
                pendingSkills[h*9+skill] = false;
                if (playTime >= alertUntil && !maxAnnounced)
                    Announce(EndlessRoster.Get(h).Name + " · " + e.Text + " 发动");
            }
            ActionEventCount++; LastAction = e.Kind; LastActionText = e.Text ?? "";
            FrameActionLabels = string.IsNullOrEmpty(FrameActionLabels) ? (e.Text ?? "") : (FrameActionLabels + "|" + (e.Text ?? ""));
            if (e.Kind == "endless_blast") BlastEvents++;
            if (AuditEnabled && e.Kind == "endless_bomb" && e.Phase != "launch" && e.Phase != "preview") MainFlashCount++;
            Vector2 a = Spot(e.Position), b = Spot(e.Target);
            int visualStage = ActionStage(h, e);
            float r = Mathf.Max(64f, e.SkillRange);
            float ang = Angle(a, b);
            if (!LegacyTrioFeel && IsTrioHero(h))
            {
                SetTrioPose(e, h, a, b, ActionRemain(e, Session.Time));
                if (!SignatureAction(e, h, a, b, r, visualStage)) TrioAction(e, h, a, b, ang, r, visualStage);
                return;
            }
            if (e.Kind != "endless_blast" && e.Kind != "endless_hit" && Vector2.Distance(a, b) > 4f) face[h] = b.x < a.x ? -1 : 1;
            if (e.Kind != "endless_blast") castAt[h] = playTime;
            if (SignatureAction(e, h, a, b, r, visualStage)) return;
            Color hue = HeroHue(h);
            if (e.Kind == "endless_blast")
            {
                StrokeAt(h, -1, b, b, r * 2.3f, r * 1.9f, .34f, 24, 80, .96f, 0, 0, hue, visualStage);
                StrokeAt(h, -1, b, b, r * 1.45f, r * 1.2f, .3f, -18, 60, .78f, 0, 0, Color.white, visualStage);
            }
            else if (e.Kind == "endless_bomb")
            {
                // 预告与判径按稳定阶段区分；主爆光只在实际确认时出现一次。
                bool preview = e.Phase == "launch" || e.Phase == "preview";
                Vector2 c = b;
                StrokeAt(h, -1, c, c, r * 2.1f, r * 1.75f, preview ? .18f : .3f, ang, preview ? 0 : 56, preview ? .28f : .92f, 0, 0, hue, visualStage);
                if (!preview && visualStage > 0) StrokeAt(h, -1, c, c, r * 1.25f, r * 1.05f, .26f, -ang, -40, .6f, 0, 0, Color.white, visualStage);
            }
            else if (e.Kind == "endless_fan" || e.Kind == "endless_roar" || e.Kind == "endless_spin" || e.Kind == "endless_fire" || e.Kind == "endless_frost" || e.Kind == "endless_land" || e.Kind == "endless_tremor" || e.Kind == "endless_shatter" || e.Kind == "endless_shatter_ring" || e.Kind == "endless_thunder"
                || e.Kind == "endless_overlord_land" || (e.Kind == "endless_counter" && Vector2.Distance(a, b) <= 4f))
            {
                Vector2 c = Vector2.Distance(a, b) > 4f ? Vector2.Lerp(a, b, .75f) : a;
                if (e.Kind == "endless_fan" || e.Kind == "endless_spin") c = a;
                StrokeAt(h, -1, c, c, r * 2.1f, r * 1.75f, .3f, ang, 56, .92f, 0, 0, hue, visualStage);
                if (visualStage > 0) StrokeAt(h, -1, c, c, r * 1.25f, r * 1.05f, .26f, -ang, -40, .6f, 0, 0, Color.white, visualStage);
            }
            else if (e.Kind == "endless_leap" || e.Kind == "endless_seed")
            {
                StrokeAt(h, -1, a, a, 128, 112, .28f, 18, 40, .86f, 0, 0, hue, visualStage);
            }
            else if (e.Kind == "endless_shadow" || e.Kind == "endless_flag")
            {
                // 挂旗与影印的落点由事件 Target(b) 解释，不能用施法者起点 a。
                StrokeAt(h, -1, b, b, 128, 112, .28f, 18, 40, .86f, 0, 0, hue, visualStage);
            }
            else
            {
                Vector2 d = (b - a).normalized;
                float len = Mathf.Max(90f, Vector2.Distance(a, b));
                StrokeAt(h, -1, a - d * 40, b + d * 40, Mathf.Max(162f, len + 150f), Mathf.Max(96f, r * 1.5f), .26f, ang, 0, .96f, 0, 0, hue, visualStage);
                if (visualStage > 0) StrokeAt(h, -1, a - d * 20, b + d * 24, Mathf.Max(126f, len + 80f), 70, .22f, ang, 0, .7f, 0, 0, Color.white, visualStage);
            }
        }
        private void ApplyRequest(EndlessFeedbackRequest r)
        {
            if (r == null) return;
            if (r.Type == "hit")
            {
                HitCount++;
                if (showDamage && !r.Neutral && r.ActualDamage > 0) RecordDamage(r);
                Troop s;
                if (troops.TryGetValue(r.EnemyId, out s))
                {
                    // 统一初始化每次有效命中的表现参数，再按招式覆盖。装饰限频只影响火花与局部顿挫，
                    // 不因合并火花漏掉真实受击；也不会继承上一击的时长、方向、火伤标志或材质。
                    Vector2 dir = new Vector2(r.ImpactDirX, r.ImpactDirY);
                    if (dir.sqrMagnitude > 1.0001f) dir.Normalize();
                    bool fireTick = r.ActionKey == "zhou.fire.tick" || r.ActionKey == "zhou.wildfire";
                    if (!LegacyTrioFeel && IsTrioHero(r.HeroIndex))
                    {
                        Vector2 chest = new Vector2(s.Root.anchoredPosition.x, -s.Root.anchoredPosition.y) + new Vector2(0f, -s.Scale * .32f);
                        TrioHit(r, s, r.HeroIndex, chest, dir);
                    }
                    else
                    {
                        float duration = fireTick ? .05f : .12f;
                        s.Red = playTime + duration; s.HitDuration = duration;
                        if (!fireTick) s.HitUntil = playTime + 0.085f;
                        s.HitPush = fireTick ? 0f : 3.2f; s.HitFire = fireTick;
                        s.HitDir = fireTick ? Vector2.zero : dir;
                        if (r.Decoration) s.PauseUntil = Mathf.Max(s.PauseUntil, playTime + .022f);
                    }
                }
                if (!r.Decoration) return;
                int h = r.HeroIndex;
                if (SignatureHit(r)) return;
                if (!LegacyTrioFeel && IsTrioHero(h)) return;
                Vector2 a = Spot(r.Position) + new Vector2(0, -29), up = new Vector2(0, -29);
                float strength = Mathf.Clamp(r.Strength / 190f, .35f, 1.45f);
                StrokeAt(h, -1, a, a + up * .5f, 98 * (.82f + strength * .32f), 78 * (.82f + strength * .28f), .18f, r.EnemyId * 31, 0, .95f, 0, 0, HeroHue(h));
            }
            else if (r.Type == "kill")
            {
                KillCount++;
                if (!HasSignature || r.Neutral) KillBurst(Spot(r.Position), r.Neutral ? -1 : r.HeroIndex);
                else SignatureKill(r);
            }
            else if (r.Type == "combo")
            {
                streak = r.ComboCount; streakTier = r.ComboTier;
                if (feedback.Peak > PeakCombo) PeakCombo = feedback.Peak;
                if (r.CrossedTier)
                {
                    if (r.HeroIndex >= 0 && r.HeroIndex < heroPauseUntil.Length)
                        heroPauseUntil[r.HeroIndex] = Mathf.Max(heroPauseUntil[r.HeroIndex], playTime + .085f);
                    if (r.PlayCue) { if (AuditEnabled) ComboCueRequests++; GameAudio.ComboCue(r.ComboTier); }
                    if (!ReduceFlash && playTime >= quietUntil)
                    {
                        shake = Mathf.Max(shake, Mathf.Min(.32f, .09f + r.ComboCount * .0046f));
                        flashPower = Mathf.Max(flashPower, .24f + Mathf.Min(.45f, r.ComboCount * .012f));
                        quietUntil = playTime + (Session.AutoEndless && effectFactor > 1 ? .55f : .35f);
                    }
                    if (r.Announce && wordEnd < playTime && !(combo && r.ComboCount >= 2)) Announce(ComboTitle(r.ComboTier) + "  " + r.ComboCount + " 人");
                }
            }
            else if (r.Type == "leak")
            {
                Announce("城防  −" + (int)r.Amount);
                if (vignette != null && Application.isPlaying) vignette.Flash(0.42f);
            }
            else if (r.Type == "wave")
            {
                streak = 0; streakTier = 0;
                if (Session.CurrentWave % 6 == 0) Announce("敌将压阵");
            }
            else if (r.Type == "boss")
            {
                alertUntil = playTime + 1.42f;
                if (!string.IsNullOrEmpty(r.Label)) Announce(r.Label);
                else if (r.Kind == "boss_warning") Announce("敌将预警");
                if (bossBanner != null && Application.isPlaying && r.Kind == "boss_spawn")
                {
                    EnemyUnit bossUnit = Session.Enemies.Find(en => en.Definition.IsBoss);
                    string bossName = bossUnit != null ? bossUnit.Definition.Name : (!string.IsNullOrEmpty(r.Label) ? r.Label : "首领");
                    string bossSprite = bossUnit != null ? bossUnit.Definition.SpriteId : "";
                    bossBanner.Show(ui, bossName, bossSprite);
                }
            }
            else if (r.Type == "bomb_blast" && !ReduceFlash)
            {
                flashPower = Mathf.Max(flashPower, .18f);
            }
            else if (r.Type == "synergy")
            {
                OnSynergyVisual(r);
            }
            else if (r.Type == "mark" || r.Type == "mark_break" || r.Type == "mark_expire")
            {
                if (r.EnemyId <= 0) return;
                int root = r.ActionRoot != 0 ? r.ActionRoot : (r.RootSequence != 0 ? r.RootSequence : r.AttackSequenceId);
                HashSet<int> roots;
                if (r.Type == "mark")
                {
                    if (!zhaoVisualMarks.TryGetValue(r.EnemyId, out roots)) { roots = new HashSet<int>(); zhaoVisualMarks[r.EnemyId] = roots; }
                    roots.Add(root);
                }
                else if (zhaoVisualMarks.TryGetValue(r.EnemyId, out roots))
                {
                    // 只碎同根的一枚，不误删另一根施法的印记；假碎印由领域侧不发放通知保证。
                    roots.Remove(root);
                    if (roots.Count == 0) zhaoVisualMarks.Remove(r.EnemyId);
                }
            }
        }
        private void AdvanceView(float dt, int factor)
        {
            int wave = Session.CurrentWave;
            float tempo = IsV2 ? 1f : (!draft.ShortTrack || wave >= 6 ? 1f : wave <= 3 ? .75f : wave == 4 ? 5f/6f : 11f/12f);
            float effectiveRate = IsV2 ? V2SpeedFactor : factor * tempo;
            SetPoseRate(effectiveRate);
            float delta = dt * playbackRate;
            effectFactor = Mathf.Max(1, Mathf.RoundToInt(effectiveRate));
            // 规则时钟不因受击顿挫停步：每帧只调用一次 Tick，内部仍按 30 Hz 累积。
            Session.Tick(delta);
            TickCalls++;
            playTime += dt;
            if (IsGuijin) AdvanceGuijin();
            List<BattleEvent> events = Session.DrainEvents();
            // 取帧观测：监听本显示帧已消费的同一份事件，不追加 DrainEvents、不重放历史事件。
            DisplayFrame++;
            SimStep = Mathf.RoundToInt(Session.Time * 30f);
            if (ObserveFrames)
                foreach (var ev in events)
                    if (ev != null) frameObservations.Add(new EndlessFrameObservation
                    { DisplayFrame = DisplayFrame, SimStep = SimStep, SimTime = Session.Time, Event = ev });
            if (IsV2)
            {
                // 张辽落旗、暗镖等副段可能先于普攻入队。先确定本帧起手，副段仍按原顺序结算和显示。
                if (IsV2)
                    foreach (var ev in events)
                    {
                        if (ev == null || ev.Kind != "v2_attack") continue;
                        int h = EndlessRoster.IndexOf(ev.HeroId);
                        if (HasBranch(h) && UsesContact(h) && castAt[h] != playTime) StartStrike(h,ev,0);
                    }
                foreach (var ev in events) HandleV2Event(ev);
                AdvanceStrikes();
                UpdateV2SpriteFx();
                UpdateV2FireZonesView();
                UpdateV2DamageNumbers();
                UpdateV2Pillars();
            }
            else if (FeedbackEnabled)
            {
                if (AuditEnabled) RawEventCount += events.Count;
                FrameActionLabels = null;
                IList<EndlessFeedbackRequest> requests = feedback.Consume(events, playTime);
                if (AuditEnabled) RequestCount += requests.Count;
                // 画面与音频只消费同一份去重后的准入请求；原事件不再另起一轮播放。
                foreach (var r in requests)
                {
                    if (r.Source == null) continue;
                    bool trio = !LegacyTrioFeel && r.HeroIndex >= 0 && r.HeroIndex <= 2;
                    if (r.Type == "action" && (trio || r.HeroIndex == 3 || r.HeroIndex == 11)) PlayTelegraph(r.Source);
                    else if (r.Type == "hit") { if (r.PlayCue && AllowSignatureCue(r)) PlayEventAudio(r.Source); }
                    else if (r.Type == "mark" || r.Type == "mark_break" || r.Type == "mark_expire" || r.Type == "synergy") { /* 枪印与联动通知不产生普通主光或主音 */ }
                    else if (r.Type != "bomb_preview" && AllowSignatureCue(r)) PlayEventAudio(r.Source);
                    if (r.Type != "synergy") OnEventVisual(r.Source);
                }
                foreach (var r in requests) ApplyRequest(r);
                feedback.Advance(Session.Time);
                streak = feedback.Streak; streakTier = feedback.Tier;
                if (feedback.Peak > PeakCombo) PeakCombo = feedback.Peak;
            }
            float now = Session.Time;
            if (shake > 0) shake = Mathf.Max(0, shake - dt);
            if (flashPower > 0) flashPower = Mathf.Max(0, flashPower - dt * 2.3f);
            float limit = (Session.EndlessFocus.HasValue || focusHeld || ReduceFlash) ? 0f : 1f;
            if (Session.AutoEndless) limit *= effectFactor > 1 ? .38f : .62f;
            viewShake = new Vector2(Mathf.Sin(109 * now) * 31 * shake * limit, Mathf.Sin(67 * now) * 18 * shake * limit);
            if (view) view.anchoredPosition = viewShake;
            if (!flashOverlay)
            {
                flashOverlay = ui.Box(air, "战意闪白", 0, 0, 1920, 1080, new Color(1, .93f, .72f, 0), false);
                StageBleed.Attach(flashOverlay, true);
            }
            float cap = Session.AutoEndless ? (ReduceFlash ? 0f : effectFactor > 1 ? .10f : .16f) : (ReduceFlash ? .10f : .26f);
            flashOverlay.color = new Color(1, .92f, .7f, Mathf.Clamp01(flashPower) * cap);
            flashOverlay.rectTransform.SetAsLastSibling();
            Soldiers(now); HeroesView(now); Zones(now); Paint(playTime);
            UpdateRc7Readouts();
            UpdateReadouts();
            UpdateSynergyVisual();
            if (Session.EndlessFocus.HasValue && mode == 0)
            {
                if (!focusMark) { focusMark = NewInk(stable != null ? stable : air, 0); focusMark.uvRect = Cell(0); }
                focusMark.gameObject.SetActive(true); Position(focusMark.rectTransform, Spot(Session.EndlessFocus.Value));
                float sz = selectedSeat >= 0 && selectedSeat < draft.Roster.Count ? 118 + Mathf.Sin(playTime * 9) * 12 : 104 + Mathf.Sin(playTime * 9) * 14;
                focusMark.rectTransform.sizeDelta = Vector2.one * sz;
                focusMark.color = selectedSeat >= 0 && selectedSeat < draft.Roster.Count ? HeroHue(draft.Roster[selectedSeat]) : UiFactory.Hex("F7DFAC");
            }
            else if (focusMark) focusMark.gameObject.SetActive(false);
            SetAnnouncementOpacity(Mathf.Clamp01((wordEnd - playTime) * 3));
            if (combo)
            {
                bool inspectLeft = inspection && inspection.gameObject.activeSelf && inspectHome.x < 960;
                if (streak >= 2 && Session.State == BattleState.Running && mode == 0 && !inspectLeft)
                {
                    int tier = ComboTier(streak); float weight = Mathf.Clamp01(streak / 40f);
                    combo.text = (tier > 0 ? ComboTitle(tier) : "连破") + " ×" + streak;
                    combo.color = Color.Lerp(Color.white, UiFactory.Hex("FFE69E"), weight);
                    combo.rectTransform.localScale = Vector3.one * (1f + .06f * weight + .025f * Mathf.Sin(playTime * 17f));
                }
                else { combo.text = ""; combo.rectTransform.localScale = Vector3.one; }
            }
            if (playTime >= refreshAt) { RefreshHud(); GameAudio.SyncBattle(Session); refreshAt = playTime + .1f; }
        }
    }
}
