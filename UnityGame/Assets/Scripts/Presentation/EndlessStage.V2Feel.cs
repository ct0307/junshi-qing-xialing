using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    public sealed partial class EndlessStage
    {
        private const int V2DamagePoolSize = 32;
        private const int V2SpriteFxPoolSize = 96;
        private const int V2GroundRingPoolSize = 24;
        private const int V2MaxCallouts = 2;
        private const float V2CalloutCooldown = 7.0f;

        private sealed class V2CalloutFx
        {
            public RectTransform Root;
            public Image MistBg, TopGlow, BotGlow;
            public Text Label, SubLabel;
            public int HeroId, Priority;
            public float Start, Duration;
            public Vector2 Anchor, SlideFrom;
            public Color Accent, MistTint;
        }

        private sealed class V2DamageSlot
        {
            public Text Label;
            public bool Active;
            public int CritTier, HeroId, EnemyId;
            public float Start, Duration, VelX, VelY, Amount;
            public Vector2 Origin;
        }

        private sealed class V2StanceState
        {
            public Vector2 TargetDir = Vector2.left;
            public float CastStart = -10f;
            public float AuraPulseUntil;
        }

        private sealed class V2SpriteFx
        {
            public Image Pic;
            public bool Active;
            public Vector2 Start, End;
            public float StartTime, Duration, StartScale, EndScale, SpinSpeed, ArcHeight;
            public float BaseWidth, BaseHeight, StartAngle, Alpha;
            public Color Tint;
            public Sprite[] Frames;
            public float FrameDuration;
            public bool LoopFrames, AlignToDir, SigBloom, IsMissile;
        }

        private sealed class V2FireZoneView
        {
            public Image Scorch;
            public Image FlameA;
            public Image FlameB;
            public bool Active;
        }

        private sealed class V2PillarFx
        {
            public Image GlowBeam;
            public Image CoreBeam;
            public Image GroundRing;
            public Text Floating;
            public float Start, Duration;
            public Vector2 At;
            public Color Hue;
        }

        private readonly V2DamageSlot[] v2DamagePool = new V2DamageSlot[V2DamagePoolSize];
        private readonly V2StanceState[] v2Stance = new V2StanceState[EndlessRoster.MaxPool];
        private readonly float[] v2SeatFlashUntil = new float[EndlessRoster.MaxSeats];
        private readonly List<V2SpriteFx> v2SpritePool = new List<V2SpriteFx>();
        private readonly List<V2SpriteFx> v2GroundRingPool = new List<V2SpriteFx>();
        private readonly List<V2FireZoneView> v2FireViews = new List<V2FireZoneView>();
        private readonly List<V2PillarFx> v2Pillars = new List<V2PillarFx>();
        private readonly List<BattleSession.EndlessZoneInfo> v2FireBuffer = new List<BattleSession.EndlessZoneInfo>();
        private readonly Dictionary<string, Sprite> v2VfxSprites = new Dictionary<string, Sprite>();
        private readonly Dictionary<string, Sprite[]> v2VfxAtlases = new Dictionary<string, Sprite[]>();
        private Texture2D v2SignatureTex;
        private readonly Sprite[] v2SignatureSprites = new Sprite[EndlessRoster.MaxPool * 3];
        private int v2LoadedSignatureCount;
        private bool nightSignature;

        public int V2LoadedSignatureSpriteCount
        {
            get
            {
                if (v2LoadedSignatureCount == 0) EnsureV2SignatureSprites();
                return v2LoadedSignatureCount;
            }
        }

        public int V2ActiveDamageNumbers
        {
            get
            {
                int c = 0;
                for (int i = 0; i < v2DamagePool.Length; i++)
                    if (v2DamagePool[i] != null && v2DamagePool[i].Active) c++;
                return c;
            }
        }

        public int V2DashTriggerCount { get; private set; }
        private sealed class V2SynergyBeamFx
        {
            public Image BeamA, BeamB;
            public Text Callout;
            public float Start, Duration;
            public Color ColA, ColB;
            public Vector2 Mid;
        }

        private readonly List<V2SynergyBeamFx> v2SynergyBeams = new List<V2SynergyBeamFx>();
        private readonly List<V2CalloutFx> v2Callouts = new List<V2CalloutFx>();
        private readonly float[] v2CalloutReadyAt = new float[EndlessRoster.MaxPool];
        private readonly Image[] v2OuterAuraRing = new Image[EndlessRoster.MaxPool];
        private readonly RectTransform[] v2OuterAuraPivot = new RectTransform[EndlessRoster.MaxPool];
        private Image v2XiahouGuardBand;
        public int V2AwakenTransformCount { get; private set; }
        public int V2SynergyBeamCount { get; private set; }
        public int V2ActiveCalloutCount { get { return v2Callouts.Count; } }
        public int V2CalloutSpawnCount { get; private set; }
        public int V2ActiveSpriteFxCount
        {
            get
            {
                int c = 0;
                for (int i = 0; i < v2SpritePool.Count; i++)
                    if (v2SpritePool[i] != null && v2SpritePool[i].Active) c++;
                return c;
            }
        }
        public int V2LoadedReliefSpriteCount { get { return v2VfxSprites.Count; } }
        public int V2LoadedReliefAtlasCount { get { return v2VfxAtlases.Count; } }

        private void ResetV2Feel()
        {
            for (int i = 0; i < v2Stance.Length; i++) v2Stance[i] = new V2StanceState();
            for (int i = 0; i < v2SeatFlashUntil.Length; i++) v2SeatFlashUntil[i] = 0f;
            for (int i = 0; i < v2DamagePool.Length; i++) v2DamagePool[i] = null;
            v2SpritePool.Clear();
            v2GroundRingPool.Clear();
            v2FireViews.Clear();
            v2Pillars.Clear();
            v2FireBuffer.Clear();
            v2SynergyBeams.Clear();
            for (int i = 0; i < v2Callouts.Count; i++)
                if (v2Callouts[i] != null && v2Callouts[i].Root != null) Remove(v2Callouts[i].Root);
            v2Callouts.Clear();
            Array.Clear(v2CalloutReadyAt, 0, v2CalloutReadyAt.Length);
            for (int i = 0; i < v2OuterAuraRing.Length; i++)
            {
                if (v2OuterAuraPivot[i] != null) { Remove(v2OuterAuraPivot[i]); v2OuterAuraPivot[i] = null; }
                else if (v2OuterAuraRing[i] != null) { Remove(v2OuterAuraRing[i].rectTransform); }
                v2OuterAuraRing[i] = null;
            }
            if (v2XiahouGuardBand != null) { Remove(v2XiahouGuardBand.rectTransform); v2XiahouGuardBand = null; }
            V2DashTriggerCount = 0;
            V2AwakenTransformCount = 0;
            Array.Clear(veilPulse, 0, veilPulse.Length);
            Array.Clear(nextEmber, 0, nextEmber.Length);
            V2SynergyBeamCount = 0;
            V2CalloutSpawnCount = 0;
            v2SpeedStep = 0;
            EnsureV2SignatureSprites();
        }

        private void EnsureV2SignatureSprites()
        {
            if (v2LoadedSignatureCount >= EndlessRoster.MaxPool * 3 && nightSignature == IsGuijin) return;
            if (nightSignature != IsGuijin)
            {
                Array.Clear(v2SignatureSprites, 0, v2SignatureSprites.Length);
                v2LoadedSignatureCount = 0;
                nightSignature = IsGuijin;
            }
            if (IsGuijin) { LoadNightEffects(); return; }
            if (v2SignatureTex == null) v2SignatureTex = Resources.Load<Texture2D>("Game/Endless/Vfx/Signature");
            if (v2SignatureTex == null || v2SignatureTex.width <= 0 || v2SignatureTex.height <= 0) return;
            int cellW = v2SignatureTex.width / 8;
            int cellH = v2SignatureTex.height / 6;
            if (cellW <= 0 || cellH <= 0) return;
            int count = 0;
            for (int h = 0; h < EndlessRoster.MaxPool; h++)
            {
                for (int g = 0; g < 3; g++)
                {
                    int n = h * 3 + g;
                    if (v2SignatureSprites[n] == null)
                    {
                        int col = n % 8;
                        int row = 5 - (n / 8);
                        v2SignatureSprites[n] = Sprite.Create(v2SignatureTex, new Rect(col * cellW, row * cellH, cellW, cellH), new Vector2(0.5f, 0.5f), 100f);
                    }
                    if (v2SignatureSprites[n] != null) count++;
                }
            }
            v2LoadedSignatureCount = count;
        }

        public Sprite LoadV2SignatureSprite(int heroId, int glyph)
        {
            if (heroId < 0 || heroId >= EndlessRoster.MaxPool || glyph < 0 || glyph > 2) return null;
            if (v2LoadedSignatureCount == 0) EnsureV2SignatureSprites();
            return v2SignatureSprites[heroId * 3 + glyph];
        }

        public static Color V2HeroDamageTint(int heroId)
        {
            switch (heroId)
            {
                case 0: return UiFactory.Hex("B8F6DC"); // 关羽：翡翠浅玉
                case 1: return UiFactory.Hex("D6ECFF"); // 赵云：银蓝亮白
                case 2: return UiFactory.Hex("FFC49B"); // 周瑜：炽焰暖白
                case 3: return UiFactory.Hex("FFB5B5"); // 张飞：赤红浅粉
                case 4: return UiFactory.Hex("E8F3FF"); // 马超：银霜白
                case 5: return UiFactory.Hex("FFE7A8"); // 黄忠：鎏金暖白
                case 6: return UiFactory.Hex("E4C9FF"); // 张辽：幽紫浅白
                case 7: return UiFactory.Hex("FFD2A6"); // 典韦：赤金铜白
                case 8: return UiFactory.Hex("FFBBB0"); // 夏侯惇：烈红暖白
                case 9: return UiFactory.Hex("D9C7FF"); // 司马懿：紫冥淡白
                case 10: return UiFactory.Hex("BFEFFF"); // 郭嘉：冰蓝霜白
                case 11: return UiFactory.Hex("B3F0EA"); // 孙策：碧浪青白
                case 12: return UiFactory.Hex("FFD7B0"); // 陆逊：丹焰浅橙
                case 13: return UiFactory.Hex("A8E6FF"); // 甘宁：水蓝亮白
                case 14: return UiFactory.Hex("FFC9DE"); // 孙尚香：粉金亮白
            }
            if (heroId >= 0 && heroId < HeroHues.Length)
                return Color.Lerp(HeroHues[heroId], Color.white, 0.55f);
            return UiFactory.Hex("F8F2E4");
        }

        private Sprite LoadV2Sprite(string name)
        {
            Sprite cached;
            if (v2VfxSprites.TryGetValue(name, out cached)) return cached;
            Sprite loaded = ui.LoadSprite("Game/EffectsRelief/" + name);
            v2VfxSprites[name] = loaded;
            return loaded;
        }

        private Sprite[] LoadV2Frames(string name)
        {
            Sprite[] cached;
            if (v2VfxAtlases.TryGetValue(name, out cached)) return cached;
            Texture2D tex = Resources.Load<Texture2D>("Game/EffectsRelief/" + name + "_atlas");
            if (tex == null)
            {
                Sprite sp = Resources.Load<Sprite>("Game/EffectsRelief/" + name + "_atlas");
                if (sp != null) tex = sp.texture;
            }
            if (tex == null || tex.height <= 0 || tex.width < tex.height)
            {
                v2VfxAtlases[name] = null;
                return null;
            }
            int size = tex.height;
            int count = Mathf.Max(1, tex.width / size);
            var frames = new Sprite[count];
            for (int i = 0; i < count; i++)
                frames[i] = Sprite.Create(tex, new Rect(i * size, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            v2VfxAtlases[name] = frames;
            return frames;
        }

        private void EnsureV2SpritePool()
        {
            if (air == null || v2SpritePool.Count > 0) return;
            for (int i = 0; i < V2SpriteFxPoolSize; i++)
            {
                Image img = ui.Box(air, "V2Fx_" + i, 0, 0, 64, 64, Color.white, false);
                img.raycastTarget = false;
                img.preserveAspect = true;
                img.enabled = false;
                Pivot(img.rectTransform, 0.5f, 0.5f);
                v2SpritePool.Add(new V2SpriteFx { Pic = img });
            }
        }

        private V2SpriteFx SpawnV2DirectSpriteFx(Sprite directSprite, Vector2 start, Vector2 end,
            float width, float height, float duration, Color tint,
            float startScale = 1f, float endScale = 1f, float spinSpeed = 0f, float arcHeight = 0f,
            bool alignToDir = false, float startAngle = 0f, float delay = 0f, bool sigBloom = false)
        {
            if (directSprite == null) return null;
            return SpawnV2SpriteFxCore(directSprite, null, start, end, width, height, duration, tint,
                startScale, endScale, spinSpeed, arcHeight, alignToDir, false, startAngle, delay, sigBloom);
        }

        private V2SpriteFx SpawnV2SpriteFx(string spriteName, string atlasName, Vector2 start, Vector2 end,
            float width, float height, float duration, Color tint,
            float startScale = 1f, float endScale = 1f, float spinSpeed = 0f, float arcHeight = 0f,
            bool alignToDir = false, bool loopFrames = false, float startAngle = 0f, float delay = 0f)
        {
            Sprite sp = string.IsNullOrEmpty(spriteName) ? null : LoadV2Sprite(spriteName);
            Sprite[] frames = string.IsNullOrEmpty(atlasName) ? null : LoadV2Frames(atlasName);
            if (sp == null && (frames == null || frames.Length == 0)) return null;
            return SpawnV2SpriteFxCore(sp, frames, start, end, width, height, duration, tint,
                startScale, endScale, spinSpeed, arcHeight, alignToDir, loopFrames, startAngle, delay, false);
        }

        private V2SpriteFx SpawnV2SpriteFxCore(Sprite sp, Sprite[] frames, Vector2 start, Vector2 end,
            float width, float height, float duration, Color tint,
            float startScale, float endScale, float spinSpeed, float arcHeight,
            bool alignToDir, bool loopFrames, float startAngle, float delay, bool sigBloom)
        {
            EnsureV2SpritePool();
            if (v2SpritePool.Count == 0) return null;

            V2SpriteFx fx = null;
            float oldest = float.MaxValue;
            int oldestIdx = 0;
            for (int i = 0; i < v2SpritePool.Count; i++)
            {
                if (!v2SpritePool[i].Active) { fx = v2SpritePool[i]; break; }
                if (v2SpritePool[i].IsMissile && playTime < v2SpritePool[i].StartTime + v2SpritePool[i].Duration) continue;
                if (v2SpritePool[i].StartTime < oldest) { oldest = v2SpritePool[i].StartTime; oldestIdx = i; }
            }
            if (fx == null && oldest == float.MaxValue) return null;
            if (fx == null) fx = v2SpritePool[oldestIdx];

            fx.IsMissile = false;
            fx.Active = true;
            fx.Start = start;
            fx.End = end;
            fx.StartTime = playTime + delay;
            fx.Duration = Mathf.Max(0.05f, duration);
            fx.BaseWidth = width;
            fx.BaseHeight = height;
            fx.StartScale = startScale;
            fx.EndScale = endScale;
            fx.SpinSpeed = spinSpeed;
            fx.ArcHeight = arcHeight;
            fx.AlignToDir = alignToDir;
            fx.LoopFrames = loopFrames;
            fx.SigBloom = sigBloom;
            fx.FrameDuration = Mathf.Max(0.18f, duration);
            fx.Tint = tint;
            fx.Alpha = tint.a;
            fx.Frames = frames;
            fx.StartAngle = alignToDir && Vector2.Distance(start, end) > 2f ? Angle(start, end) : startAngle;

            fx.Pic.sprite = (frames != null && frames.Length > 0) ? frames[0] : sp;
            fx.Pic.color = delay > 0f ? new Color(tint.r, tint.g, tint.b, 0f) : tint;
            fx.Pic.rectTransform.sizeDelta = new Vector2(width, height);
            fx.Pic.rectTransform.localScale = Vector3.one * startScale;
            fx.Pic.rectTransform.localRotation = Quaternion.Euler(0, 0, fx.StartAngle);
            Position(fx.Pic.rectTransform, start);
            fx.Pic.enabled = delay <= 0f;
            return fx;
        }

        private void EnsureV2GroundRingPool()
        {
            if (field == null || v2GroundRingPool.Count > 0) return;
            for (int i = 0; i < V2GroundRingPoolSize; i++)
            {
                Image img = ui.Box(field, "V2GroundRing_" + i, 0, 0, 64, 64, Color.white, false);
                img.raycastTarget = false;
                img.preserveAspect = true;
                img.enabled = false;
                Pivot(img.rectTransform, 0.5f, 0.5f);
                v2GroundRingPool.Add(new V2SpriteFx { Pic = img });
            }
        }

        private V2SpriteFx SpawnV2GroundRing(Vector2 at, float width, float height, float duration, Color tint, float startScale, float endScale, bool fitPlatform = false)
        {
            EnsureV2GroundRingPool();
            Sprite ringSp = ui.LoadSprite(UiSkin.NodeGlowRing);
            if (ringSp == null) ringSp = ui.LoadSprite(UiSkin.HeroAuraGlow);
            if (ringSp == null || v2GroundRingPool.Count == 0) return null;
            V2SpriteFx fx = null;
            float oldest = float.MaxValue;
            int oldestIdx = 0;
            for (int i = 0; i < v2GroundRingPool.Count; i++)
            {
                if (!v2GroundRingPool[i].Active) { fx = v2GroundRingPool[i]; break; }
                if (v2GroundRingPool[i].StartTime < oldest) { oldest = v2GroundRingPool[i].StartTime; oldestIdx = i; }
            }
            if (fx == null) fx = v2GroundRingPool[oldestIdx];
            fx.Active = true;
            fx.Start = at;
            fx.End = at;
            fx.StartTime = playTime;
            fx.Duration = Mathf.Max(0.08f, duration);
            fx.BaseWidth = width;
            fx.BaseHeight = height;
            fx.StartScale = startScale;
            fx.EndScale = endScale;
            fx.SpinSpeed = 0f;
            fx.ArcHeight = 0f;
            fx.AlignToDir = false;
            fx.LoopFrames = false;
            fx.SigBloom = false;
            fx.Frames = null;
            fx.Tint = tint;
            fx.Alpha = tint.a;
            fx.StartAngle = 0f;
            // 对象池复用时恢复普通命中圈的比例，阵台光圈按地面透视压扁。
            fx.Pic.preserveAspect = !fitPlatform;
            fx.Pic.sprite = ringSp;
            fx.Pic.color = tint;
            fx.Pic.rectTransform.sizeDelta = new Vector2(width, height);
            fx.Pic.rectTransform.localScale = Vector3.one * startScale;
            fx.Pic.rectTransform.localRotation = Quaternion.identity;
            Position(fx.Pic.rectTransform, at);
            fx.Pic.enabled = true;
            return fx;
        }

        private void UpdateV2SpritePoolList(List<V2SpriteFx> pool)
        {
            for (int i = 0; i < pool.Count; i++)
            {
                V2SpriteFx fx = pool[i];
                if (!fx.Active || fx.Pic == null) continue;
                float elapsed = playTime - fx.StartTime;
                if (elapsed < 0f) { fx.Pic.enabled = false; continue; }
                if (elapsed >= fx.Duration)
                {
                    fx.Active = false;
                    fx.Pic.enabled = false;
                    continue;
                }
                fx.Pic.enabled = true;
                float t = elapsed / fx.Duration;
                Vector2 pos = Vector2.Lerp(fx.Start, fx.End, t);
                if (fx.ArcHeight > 0.1f)
                    pos.y -= Mathf.Sin(t * Mathf.PI) * fx.ArcHeight;
                Position(fx.Pic.rectTransform, pos);
                float sc;
                if (fx.SigBloom)
                {
                    float ease = t < 0.25f ? (1f - (1f - t / 0.25f) * (1f - t / 0.25f)) * 0.85f : 0.85f + ((t - 0.25f) / 0.75f) * 0.15f;
                    sc = Mathf.Lerp(fx.StartScale, fx.EndScale, ease);
                }
                else
                {
                    sc = Mathf.Lerp(fx.StartScale, fx.EndScale, t);
                }
                fx.Pic.rectTransform.localScale = Vector3.one * sc;
                fx.Pic.rectTransform.localRotation = Quaternion.Euler(0, 0, fx.StartAngle + fx.SpinSpeed * elapsed);

                if (fx.Frames != null && fx.Frames.Length > 0)
                {
                    int idx = fx.LoopFrames
                        ? Mathf.FloorToInt(elapsed / fx.FrameDuration * fx.Frames.Length) % fx.Frames.Length
                        : Mathf.Clamp(Mathf.FloorToInt(t * fx.Frames.Length), 0, fx.Frames.Length - 1);
                    fx.Pic.sprite = fx.Frames[idx];
                }
                float fade = fx.SigBloom
                    ? (t < 0.10f ? Mathf.Clamp01(t / 0.10f) : (t > 0.65f ? Mathf.Clamp01((1f - t) / 0.35f) : 1f))
                    : (t > 0.68f ? Mathf.Clamp01((1f - t) / 0.32f) : 1f);
                fx.Pic.color = new Color(fx.Tint.r, fx.Tint.g, fx.Tint.b, fx.Alpha * fade);
            }
        }

        private void UpdateV2SpriteFx()
        {
            UpdateV2SpritePoolList(v2GroundRingPool);
            UpdateV2SpritePoolList(v2SpritePool);
        }

        private void UpdateV2FireZonesView()
        {
            if (field == null || Session == null || !IsV2) return;
            Session.GetV2FireZones(v2FireBuffer);
            Sprite[] fireFrames = LoadV2Frames("fire");
            Sprite scorchSp = ui.LoadSprite(UiSkin.HeroAuraGlow);
            while (v2FireViews.Count < v2FireBuffer.Count)
            {
                Image scorch = ui.Box(field, "V2火痕_" + v2FireViews.Count, 0, 0, 200, 120, new Color(0.95f, 0.32f, 0.08f, 0.38f), false);
                scorch.sprite = scorchSp; scorch.raycastTarget = false; Pivot(scorch.rectTransform);
                Image fA = ui.Box(field, "V2火苗A_" + v2FireViews.Count, 0, 0, 140, 140, Color.white, false);
                fA.preserveAspect = true; fA.raycastTarget = false; Pivot(fA.rectTransform, 0.5f, 0.25f);
                Image fB = ui.Box(field, "V2火苗B_" + v2FireViews.Count, 0, 0, 110, 110, new Color(1f, 0.90f, 0.72f, 0.92f), false);
                fB.preserveAspect = true; fB.raycastTarget = false; Pivot(fB.rectTransform, 0.5f, 0.25f);
                v2FireViews.Add(new V2FireZoneView { Scorch = scorch, FlameA = fA, FlameB = fB });
            }
            for (int i = 0; i < v2FireViews.Count; i++)
            {
                V2FireZoneView v = v2FireViews[i];
                if (i >= v2FireBuffer.Count)
                {
                    v.Active = false;
                    v.Scorch.enabled = v.FlameA.enabled = v.FlameB.enabled = false;
                    continue;
                }
                v.Active = true;
                var z = v2FireBuffer[i];
                Vector2 p = Spot(z.At);
                float diam = z.Radius * 2.0f;
                v.Scorch.enabled = true;
                v.Scorch.rectTransform.sizeDelta = new Vector2(diam, diam * 0.62f);
                Position(v.Scorch.rectTransform, p);
                float pulse = 0.34f + 0.08f * Mathf.Sin(playTime * 7f + i);
                v.Scorch.color = new Color(0.96f, 0.30f, 0.06f, pulse);

                if (fireFrames != null && fireFrames.Length > 0)
                {
                    int idxA = Mathf.FloorToInt((playTime * 11f + i * 2.1f)) % fireFrames.Length;
                    int idxB = Mathf.FloorToInt((playTime * 13f + i * 3.7f + 2f)) % fireFrames.Length;
                    v.FlameA.sprite = fireFrames[idxA];
                    v.FlameB.sprite = fireFrames[idxB];
                    v.FlameA.enabled = v.FlameB.enabled = true;
                    v.FlameA.rectTransform.sizeDelta = new Vector2(diam * 0.46f, diam * 0.46f);
                    v.FlameB.rectTransform.sizeDelta = new Vector2(diam * 0.34f, diam * 0.34f);
                    v.FlameA.color = new Color(1f, 1f, 1f, 0.78f);
                    v.FlameB.color = new Color(1f, 0.90f, 0.72f, 0.78f);
                    Position(v.FlameA.rectTransform, p + new Vector2(-18f, 12f));
                    Position(v.FlameB.rectTransform, p + new Vector2(28f, -6f));
                }
                else
                {
                    v.FlameA.enabled = v.FlameB.enabled = false;
                }
            }
        }

        private void EnsureV2DamagePool()
        {
            if (stable == null) return;
            if (v2DamagePool[0] != null && v2DamagePool[0].Label != null) return;
            for (int i = 0; i < V2DamagePoolSize; i++)
            {
                Text t = Type(stable, "", 0, 0, 320, 72, 26, Color.white);
                t.horizontalOverflow = HorizontalWrapMode.Overflow;
                t.verticalOverflow = VerticalWrapMode.Overflow;
                t.raycastTarget = false;
                t.supportRichText = true;
                t.name = "V2飘字_" + i;
                t.enabled = false;
                Pivot(t.rectTransform);
                Outline ol = t.gameObject.AddComponent<Outline>();
                ol.effectColor = new Color(0.04f, 0.02f, 0.01f, 0.96f);
                ol.effectDistance = new Vector2(2f, -2f);
                v2DamagePool[i] = new V2DamageSlot { Label = t };
            }
        }

        private void ClearV2DamageNumbers()
        {
            for (int i = 0; i < v2DamagePool.Length; i++)
            {
                if (v2DamagePool[i] == null) continue;
                v2DamagePool[i].Active = false;
                if (v2DamagePool[i].Label != null) v2DamagePool[i].Label.enabled = false;
            }
        }

        public void SpawnV2DamageNumber(Vector2 worldPos, float amount, int critTier, bool isExecute = false, int heroId = -1)
        {
            RenderV2DamageNumber(worldPos, amount, critTier, isExecute, heroId, 0);
        }

        private void RenderV2DamageNumber(Vector2 worldPos, float amount, int critTier, bool isExecute, int heroId, int enemyId)
        {
            if (amount <= 0f) return;
            EnsureV2DamagePool();
            if (v2DamagePool[0] == null) return;
            if (IsV2 && critTier == 0 && enemyId > 0)
            {
                foreach (V2DamageSlot entry in v2DamagePool)
                {
                    if (!entry.Active || entry.CritTier != 0 || entry.EnemyId != enemyId ||
                        entry.HeroId != heroId || playTime - entry.Start > .15f) continue;
                    entry.Amount += amount;
                    entry.Label.text = Mathf.RoundToInt(entry.Amount).ToString("N0");
                    return;
                }
            }

            // 只限制夜战同一区域内同时显示的飘字，不改变伤害或击破结算。
            if (IsGuijin && enemyId > 0 && critTier < 2)
            {
                int nearby = 0;
                foreach (var label in v2DamagePool)
                {
                    if (!label.Active || label.CritTier < critTier) continue;
                    if (Mathf.Abs(label.Origin.x - worldPos.x) < 144 && Mathf.Abs(label.Origin.y - worldPos.y + 90) < 95)
                        if (++nearby >= (critTier == 0 ? (Session.IsDiexia ? 1 : 2) : 1)) return;
                }
            }
            int chosen = -1;
            for (int i = 0; i < V2DamagePoolSize; i++)
            {
                if (!v2DamagePool[i].Active) { chosen = i; break; }
            }
            if (chosen < 0)
            {
                int worstTier = int.MaxValue;
                float oldestStart = float.MaxValue;
                for (int i = 0; i < V2DamagePoolSize; i++)
                {
                    var s = v2DamagePool[i];
                    if (s.CritTier < worstTier || (s.CritTier == worstTier && s.Start < oldestStart))
                    {
                        worstTier = s.CritTier;
                        oldestStart = s.Start;
                        chosen = i;
                    }
                }
                if (chosen >= 0 && v2DamagePool[chosen].CritTier > critTier) return;
            }
            if (chosen < 0) return;

            V2DamageSlot slot = v2DamagePool[chosen];
            slot.Active = true;
            slot.CritTier = critTier;
            slot.HeroId = heroId;
            slot.EnemyId = enemyId;
            slot.Amount = amount;
            slot.Start = playTime;
            slot.Duration = critTier >= 2 ? 0.85f : critTier == 1 ? 0.72f : 0.52f;
            float spreadX = ((chosen * 71) % 210) - 105f;
            float spreadY = -((chosen * 37) % 126) - 34f;
            if (IsGuijin)
            {
                spreadX *= .62f;
                spreadY = critTier > 0 ? -104 : -66 - (chosen % 3) * 13;
            }
            slot.Origin = worldPos + new Vector2(spreadX, spreadY);
            slot.VelX = spreadX * 0.58f;
            slot.VelY = critTier >= 2 ? 126f : critTier == 1 ? 108f : 86f;

            Outline ol = slot.Label.GetComponent<Outline>();
            string numStr = Mathf.RoundToInt(amount).ToString("N0");
            if (critTier >= 2)
            {
                slot.Label.fontSize = 46;
                slot.Label.text = (isExecute ? "斩杀 " : "绝世 ") + numStr;
                slot.Label.color = UiFactory.Hex("FF5B52");
                if (ol != null) ol.effectDistance = new Vector2(2.2f, -2.2f);
            }
            else if (critTier == 1)
            {
                slot.Label.fontSize = IsGuijin ? 31 : 36;
                slot.Label.text = IsGuijin ? numStr : "暴 " + numStr;
                slot.Label.color = UiFactory.Hex("F4C760");
                if (ol != null) ol.effectDistance = new Vector2(1.8f, -1.8f);
            }
            else
            {
                slot.Label.fontSize = 21;
                slot.Label.text = numStr;
                Color tint = V2HeroDamageTint(heroId);
                slot.Label.color = new Color(tint.r, tint.g, tint.b, 0.84f);
                if (ol != null) ol.effectDistance = new Vector2(1.2f, -1.2f);
            }
            slot.Label.enabled = true;
            Position(slot.Label.rectTransform, slot.Origin);

            // 暴击/斩杀触发底栏将印微闪 0.24s
            if (critTier >= 1 && heroId >= 0 && draft != null)
            {
                int seat = draft.Roster.IndexOf(heroId);
                if (seat >= 0 && seat < v2SeatFlashUntil.Length)
                    v2SeatFlashUntil[seat] = playTime + 0.24f;
            }
        }

        private void UpdateV2DamageNumbers()
        {
            for (int i = 0; i < V2DamagePoolSize; i++)
            {
                V2DamageSlot slot = v2DamagePool[i];
                if (slot == null || !slot.Active || slot.Label == null) continue;
                float elapsed = playTime - slot.Start;
                if (elapsed >= slot.Duration)
                {
                    slot.Active = false;
                    slot.Label.enabled = false;
                    continue;
                }
                float t = elapsed / slot.Duration;
                float scale = 1f;
                if (!ReduceFlash && slot.CritTier >= 1)
                {
                    if (elapsed < 0.08f) scale = slot.CritTier >= 2 ? 1.52f : 1.38f;
                    else if (elapsed < 0.22f) scale = Mathf.Lerp(slot.CritTier >= 2 ? 1.52f : 1.38f, 1.0f, (elapsed - 0.08f) / 0.14f);
                }
                float yOffset = -(slot.VelY * elapsed - 0.5f * 150f * elapsed * elapsed);
                Vector2 p = slot.Origin + new Vector2(slot.VelX * elapsed, yOffset);
                p.x = Mathf.Clamp(p.x, 120f, 1800f);
                p.y = Mathf.Clamp(p.y, 120f, 880f);
                Position(slot.Label.rectTransform, p);
                slot.Label.rectTransform.localScale = Vector3.one * scale;
                Color c = slot.Label.color;
                float baseA = slot.CritTier >= 1 ? 1f : 0.84f;
                c.a = baseA * (t > 0.65f ? Mathf.Clamp01((1f - t) / 0.35f) : 1f);
                slot.Label.color = c;
            }
        }

        private void TriggerV2Stance(int h, Vector2 home, Vector2 target)
        {
            if (h < 0 || h >= v2Stance.Length) return;
            V2StanceState st = v2Stance[h];
            if (st == null) { st = new V2StanceState(); v2Stance[h] = st; }
            Vector2 delta = target - home;
            st.TargetDir = delta.sqrMagnitude > 1f ? delta.normalized : Vector2.left;
            st.CastStart = playTime;
            st.AuraPulseUntil = playTime + 0.22f;
            V2DashTriggerCount++;
        }

        private float V2HeroFxScale(int h)
        {
            if (draft == null || draft.V2 == null || h < 0 || h >= EndlessRoster.MaxPool) return 1.0f;
            return draft.V2.Heroes[h].VisualEffectScale;
        }

        private void EnsureV2OuterAuraRing(int h)
        {
            RectTransform parent = heroLayer != null ? heroLayer : army;
            if (h < 0 || h >= v2OuterAuraRing.Length || v2OuterAuraRing[h] != null || parent == null) return;
            // 外层容器压扁成固定 2.5D 椭圆地面投影（永不旋转），内层精灵在平面内平稳自转，彻底消除竖蛋变形。
            RectTransform holder = ui.Rect(parent, "V2升格光环座_" + h, 0, 0, 224, 224);
            Pivot(holder, 0.5f, 0.5f);
            Image ring = ui.Box(holder, "V2升格光环_" + h, 0, 0, 224, 224, new Color(1f, 1f, 1f, 0f), false);
            Sprite sp = ui.LoadSprite(UiSkin.NodeGlowRing);
            if (sp == null) sp = ui.LoadSprite(UiSkin.HeroAuraGlow);
            if (sp != null) ring.sprite = sp;
            ring.preserveAspect = true;
            ring.raycastTarget = false;
            Pivot(ring.rectTransform, 0.5f, 0.5f);
            Position(ring.rectTransform, new Vector2(112f, 112f));
            if (officers[h] != null)
            {
                int idx = officers[h].transform.GetSiblingIndex();
                holder.SetSiblingIndex(Mathf.Max(0, idx));
            }
            v2OuterAuraPivot[h] = holder;
            v2OuterAuraRing[h] = ring;
        }

        // 四级柔和 2.5D 椭圆脚底光环升格：青(0..4) → 紫(5..11) → 鎏金旋转(12..19) → 赤金双环(>=20 或持有绝世红卡)
        private void UpdateV2HeroAura(int h, Vector2 home, Image aura, float now, V2StanceState st)
        {
            if (aura == null || draft == null || draft.V2 == null) return;
            int tier = draft.V2.Heroes[h].VisualTier;
            float effScale = draft.V2.Heroes[h].VisualEffectScale;
            Color innerCol = tier >= 3 ? UiFactory.Hex("FF5B52")
                : tier == 2 ? UiFactory.Hex("F4C760")
                : tier == 1 ? UiFactory.Hex("B87CFF")
                : UiFactory.Hex("6EC2A9");
            float pulseBoost = playTime < st.AuraPulseUntil ? 0.30f : 0f;
            float baseAlpha = (tier >= 2 ? 0.42f : tier == 1 ? 0.32f : (draft.Awaken[h] > 0 ? 0.28f : 0.18f)) + 0.05f * Mathf.Sin(now * 2.8f + h);
            aura.color = new Color(innerCol.r, innerCol.g, innerCol.b, Mathf.Clamp01(baseAlpha + pulseBoost));
            Position(aura.rectTransform, home + new Vector2(0, -14));
            float innerS = effScale * (1.02f + (playTime < st.AuraPulseUntil ? 0.12f : 0f));
            aura.rectTransform.localScale = new Vector3(innerS, innerS * 0.56f, 1f);
            aura.rectTransform.localRotation = Quaternion.identity;

            if (tier >= 1)
            {
                EnsureV2OuterAuraRing(h);
                Image outer = v2OuterAuraRing[h];
                RectTransform holder = v2OuterAuraPivot[h];
                if (outer != null && holder != null)
                {
                    outer.enabled = true;
                    Color outerCol = tier >= 3 ? UiFactory.Hex("F4C760") : tier == 2 ? UiFactory.Hex("FFE699") : UiFactory.Hex("B87CFF");
                    float outerAlpha = (tier >= 3 ? 0.68f : tier == 2 ? 0.52f : 0.38f) + 0.07f * Mathf.Sin(now * 3.4f + h);
                    outer.color = new Color(outerCol.r, outerCol.g, outerCol.b, Mathf.Clamp01(outerAlpha + pulseBoost * 0.5f));
                    Position(holder, home + new Vector2(0, -12));
                    float ringSize = (tier >= 3 ? 1.24f : tier == 2 ? 1.12f : 1.00f) + (playTime < st.AuraPulseUntil ? 0.08f : 0f);
                    holder.localScale = new Vector3(ringSize, ringSize * 0.56f, 1f);
                    holder.localRotation = Quaternion.identity;
                    outer.rectTransform.localRotation = Quaternion.Euler(0, 0, tier >= 3 ? -now * 24f : tier == 2 ? now * 16f : 0f);
                }
            }
            else if (v2OuterAuraRing[h] != null)
            {
                v2OuterAuraRing[h].enabled = false;
            }
        }

        // 无边框水墨飞白题字：单将冷却 7.0s，全局同屏最多 2 条（觉醒 95 > 绝世/联动 88 > 招牌大招 80）
        public bool SpawnV2Callout(int heroId, string text, int priority = 80, bool bypassCooldown = false)
        {
            if (stable == null || heroId < 0 || heroId >= EndlessRoster.MaxPool || string.IsNullOrEmpty(text)) return false;
            if (!bypassCooldown && playTime < v2CalloutReadyAt[heroId]) return false;

            // 多将同场只报一次普通绝技，其他武将由头像亮边提示，保留高优先级预警和觉醒。
            if (CoordinatedBattle && !bypassCooldown && priority <= 80 && v2Callouts.Count > 0)
                return false;
            if (v2Callouts.Count >= V2MaxCallouts)
            {
                int dropIdx = -1;
                int lowestPrio = int.MaxValue;
                float oldest = float.MaxValue;
                for (int i = 0; i < v2Callouts.Count; i++)
                {
                    var c = v2Callouts[i];
                    if (c.Priority < lowestPrio || (c.Priority == lowestPrio && c.Start < oldest))
                    {
                        lowestPrio = c.Priority; oldest = c.Start; dropIdx = i;
                    }
                }
                if (dropIdx < 0 || priority <= lowestPrio) return false;
                if (v2Callouts[dropIdx].Root != null) Remove(v2Callouts[dropIdx].Root);
                v2Callouts.RemoveAt(dropIdx);
            }

            int seat = draft != null ? draft.Roster.IndexOf(heroId) : 0;
            if (seat < 0) seat = 0;
            Vector2 home = Spot(Session.PostPosition(seat));
            bool onRight = home.x > 960f;
            float width = 360f, height = 94f;
            float x = onRight ? (home.x - 92f - width) : (home.x + 92f);
            float y = home.y - 182f;
            // 避开顶部 HUD、底部将印与边缘裁切
            x = Mathf.Clamp(x, 36f, 1884f - width);
            y = Mathf.Clamp(y, 134f, 822f - height);
            // 喊招只在创建时避开正在飘起的大字，避免逐帧追着数字跳动。
            if (IsV2)
                foreach (var damage in v2DamagePool)
                {
                    if (damage == null || !damage.Active || damage.CritTier < 2) continue;
                    var pos = damage.Label.rectTransform.anchoredPosition;
                    if (Mathf.Abs(x + width * .5f - pos.x) >= 260f || Mathf.Abs(y + height * .5f + pos.y) >= 105f) continue;
                    float center = pos.x + (pos.x < 960f ? 300f : -300f);
                    x = Mathf.Clamp(center - width * .5f, 36f, 1884f - width);
                }

            if (CoordinatedBattle && v2Callouts.Count > 0)
            {
                Vector2 other = v2Callouts[0].Anchor;
                if (Mathf.Abs(other.x-x) < width && Mathf.Abs(other.y+y) < height)
                    y = -other.y > 242 ? -other.y-height-10 : -other.y+height+10;
            }
            Color accent = priority >= 95 ? UiFactory.Hex("F4C760")
                : priority >= 88 ? UiFactory.Hex("FF7466")
                : V2HeroDamageTint(heroId);
            Color mistTint = priority >= 88 ? new Color(0.24f, 0.06f, 0.05f, 0.84f) : new Color(0.03f, 0.09f, 0.09f, 0.84f);

            RectTransform root = ui.Rect(stable, "V2水墨题字_" + heroId, x, y, width, height);
            Sprite hazeSp = ui.LoadSprite(UiSkin.HeroAuraGlow);

            // 底层羽化水墨气韵拖尾（零直角、零硬边）
            Image mistBg = ui.Box(root, "水墨雾带", 0, 0, width, height, mistTint, false);
            if (hazeSp != null) mistBg.sprite = hazeSp;
            mistBg.raycastTarget = false;

            // 上下极细渐变流光丝（两端自然淡隐）
            Image topGlow = ui.Box(root, "上流光丝", 50, 22, 260, 3, new Color(accent.r, accent.g, accent.b, 0.72f), false);
            if (hazeSp != null) topGlow.sprite = hazeSp;
            topGlow.raycastTarget = false;
            Image botGlow = ui.Box(root, "下流光丝", 50, 72, 260, 3, new Color(accent.r, accent.g, accent.b, 0.56f), false);
            if (hazeSp != null) botGlow.sprite = hazeSp;
            botGlow.raycastTarget = false;

            string heroName = EndlessRoster.Get(heroId).Name;
            string subTitle = (priority >= 88 && text.Contains("合击") || text.Contains("连营") || text.Contains("东风") || text.Contains("鸣炮") || text.Contains("截道") || text.Contains("夺旗") || text.Contains("应援") || text.Contains("断后"))
                ? "双将联动" : heroName;
            Text sub = Type(root, subTitle, 0, 2, width, 20, 15, new Color(accent.r, accent.g, accent.b, 0.85f), TextAnchor.MiddleCenter);
            sub.raycastTarget = false;
            Outline subOl = sub.gameObject.AddComponent<Outline>();
            subOl.effectColor = new Color(0.03f, 0.02f, 0.01f, 0.88f);
            subOl.effectDistance = new Vector2(1f, -1f);

            Text lbl = Type(root, text, 0, 24, width, 48, 33, UiFactory.Hex("FFF6E2"), TextAnchor.MiddleCenter);
            BattleTypography.Display(lbl, 33);
            lbl.raycastTarget = false;
            lbl.horizontalOverflow = HorizontalWrapMode.Overflow;
            Outline lblOl = lbl.gameObject.AddComponent<Outline>();
            lblOl.effectColor = new Color(0.04f, 0.02f, 0.01f, 0.96f);
            lblOl.effectDistance = new Vector2(2f, -2f);
            InkShadow(lbl);

            float dir = onRight ? 1f : -1f;
            Vector2 anchor = new Vector2(x, -y);
            Vector2 slideFrom = anchor + new Vector2(dir * 32f, 0f);
            root.anchoredPosition = ReduceFlash ? anchor : slideFrom;
            root.localRotation = Quaternion.identity;
            root.localScale = ReduceFlash ? Vector3.one : Vector3.one * 0.88f;

            v2Callouts.Add(new V2CalloutFx
            {
                Root = root, MistBg = mistBg, TopGlow = topGlow, BotGlow = botGlow,
                Label = lbl, SubLabel = sub, HeroId = heroId, Priority = priority,
                Start = playTime, Duration = 0.82f, Anchor = anchor, SlideFrom = slideFrom, Accent = accent, MistTint = mistTint
            });
            v2CalloutReadyAt[heroId] = playTime + V2CalloutCooldown;
            V2CalloutSpawnCount++;
            return true;
        }

        private void UpdateV2Callouts()
        {
            for (int i = v2Callouts.Count - 1; i >= 0; i--)
            {
                var c = v2Callouts[i];
                float elapsed = playTime - c.Start;
                if (elapsed >= c.Duration)
                {
                    if (c.Root != null) Remove(c.Root);
                    v2Callouts.RemoveAt(i);
                    continue;
                }
                float alpha = 1f;
                float scale = 1f;
                Vector2 pos = c.Anchor;
                if (elapsed < 0.14f)
                {
                    float u = elapsed / 0.14f;
                    float ease = 1f - (1f - u) * (1f - u);
                    if (!ReduceFlash)
                    {
                        pos = Vector2.Lerp(c.SlideFrom, c.Anchor, ease);
                        scale = u < 0.7f ? Mathf.Lerp(0.88f, 1.04f, u / 0.7f) : Mathf.Lerp(1.04f, 1.0f, (u - 0.7f) / 0.3f);
                    }
                    alpha = Mathf.Clamp01(u * 1.4f);
                }
                else if (elapsed > 0.62f)
                {
                    float u = (elapsed - 0.62f) / 0.20f;
                    alpha = Mathf.Clamp01(1f - u);
                    if (!ReduceFlash) pos = c.Anchor + new Vector2(0f, u * 14f);
                }
                if (c.Root != null)
                {
                    c.Root.anchoredPosition = pos;
                    c.Root.localScale = Vector3.one * scale;
                }
                if (c.MistBg != null) c.MistBg.color = new Color(c.MistTint.r, c.MistTint.g, c.MistTint.b, c.MistTint.a * alpha);
                if (c.TopGlow != null) c.TopGlow.color = new Color(c.Accent.r, c.Accent.g, c.Accent.b, 0.72f * alpha);
                if (c.BotGlow != null) c.BotGlow.color = new Color(c.Accent.r, c.Accent.g, c.Accent.b, 0.56f * alpha);
                if (c.Label != null) c.Label.color = new Color(1f, 0.965f, 0.886f, alpha);
                if (c.SubLabel != null) c.SubLabel.color = new Color(c.Accent.r, c.Accent.g, c.Accent.b, 0.85f * alpha);
            }
        }

        // 稳守帅位不瞬移：仅做蓄势后拉(-8px) -> 爆发前压(+20px) -> 干脆回正(<=28px 严格保证)
        private void UpdateV2HeroStance(int h, Vector2 home, RectTransform rt, Image aura, float now)
        {
            if (h < 0 || h >= v2Stance.Length || rt == null) return;
            V2StanceState st = v2Stance[h];
            if (st == null) { st = new V2StanceState(); v2Stance[h] = st; }
            float facing = face[h] == 0 ? 1f : face[h];
            float elapsed = playTime - st.CastStart;
            if (IsGuijin)
            {
                // 动作按当前姿势对齐脚点，关羽保持稳立。
                rt.localScale = Vector3.one;
                rt.localRotation = Quaternion.identity;
                Position(rt, home + new Vector2(0f, 1.2f * Mathf.Sin(now * 2f + h)));
                UpdateV2HeroAura(h, home, aura, now, st);
                if (poses[h,0]) DrawStrike(h,home,rt);
                if (h == 0 && originalLook[h])
                {
                    rt.sizeDelta = Vector2.one * 176;
                    Pivot(rt,.5f,.04f);
                }
                if (nightCrests[h]) AnimateVeil(h, originalLook[h] ? 0 : draft.Awaken[h], home, nightCrests[h], aura);
                return;
            }

            Vector2 offset = Vector2.zero;
            float tilt = 0f;
            float scale = 1f;

            if (elapsed >= 0f && elapsed < 0.09f)
            {
                float u = elapsed / 0.09f;
                offset = -st.TargetDir * (8f * u);
                tilt = 7f * u * facing;
                scale = 1f - 0.03f * u;
            }
            else if (elapsed >= 0.09f && elapsed < 0.23f)
            {
                float u = (elapsed - 0.09f) / 0.14f;
                float punch = Mathf.Sin(u * Mathf.PI);
                offset = st.TargetDir * (20f * punch);
                tilt = -12f * punch * facing;
                scale = 1f + 0.10f * punch;
            }
            else if (elapsed >= 0.23f && elapsed < 0.39f)
            {
                float u = 1f - (elapsed - 0.23f) / 0.16f;
                offset = st.TargetDir * (6f * u);
                tilt = -4f * u * facing;
            }

            offset = Vector2.ClampMagnitude(offset, 24f);
            Vector2 idle = new Vector2(0f, 1.2f * Mathf.Sin(now * 2f + h));
            rt.localScale = new Vector3(facing * scale, scale, 1f);
            rt.localRotation = Quaternion.Euler(0, 0, tilt);
            Position(rt, home + offset + idle);

            UpdateV2HeroAura(h, home, aura, now, st);
        }

        // 顶栏下方留出整段上浮距离，避免上排武将的文字刚出现就被裁掉。
        private static float UpgradeLabelY(float seatY, float progress)
        {
            const float rise = 65f;
            return Mathf.Max(96f + rise, seatY - 245f) - progress * rise;
        }

        private void PlayV2UpgradePillar(int heroId, EndlessV2Quality quality, string shortLabel)
        {
            if (air == null || draft == null) return;
            int seat = draft.Roster.IndexOf(heroId);
            if (seat < 0) return;
            Vector2 p = Spot(Session.PostPosition(seat));
            Color col = V2QualityColor(quality);
            Sprite glowSp = ui.LoadSprite(UiSkin.HeroAuraGlow);
            Sprite ringSp = ui.LoadSprite(UiSkin.NodeGlowRing);

            // 柔边渐变光晕光柱（废除硬边矩形）
            Image glowBeam = ui.Box(air, "V2柔光柱", p.x - 110f, p.y - 380f, 220f, 420f, new Color(col.r, col.g, col.b, ReduceFlash ? 0.25f : 0.72f), false);
            glowBeam.sprite = glowSp;
            glowBeam.raycastTarget = false;

            Image coreBeam = ui.Box(air, "V2光芯", p.x - 42f, p.y - 340f, 84f, 340f, new Color(1f, 0.98f, 0.90f, ReduceFlash ? 0.15f : 0.55f), false);
            coreBeam.sprite = glowSp;
            coreBeam.raycastTarget = false;

            Image ring = ui.Box(air, "V2脚环", p.x - 96f, p.y - 96f, 192f, 192f, new Color(col.r, col.g, col.b, 0.82f), false);
            if (ringSp != null) ring.sprite = ringSp;
            ring.preserveAspect = true;
            ring.raycastTarget = false;
            Pivot(ring.rectTransform);
            Position(ring.rectTransform, p);
            ring.rectTransform.localScale = new Vector3(0.65f, 0.65f * 0.56f, 1f);

            Text txt = Type(stable != null ? stable : air, "【" + EndlessV2Defs.QualityName(quality) + "】" + shortLabel, p.x - 170f, UpgradeLabelY(p.y, 0f), 340f, 48f, 27, col);
            txt.raycastTarget = false;
            txt.horizontalOverflow = HorizontalWrapMode.Overflow;
            InkShadow(txt);
            v2Pillars.Add(new V2PillarFx { GlowBeam = glowBeam, CoreBeam = coreBeam, GroundRing = ring, Floating = txt, Start = playTime, Duration = 0.75f, At = p, Hue = col });
        }

        private void PlayV2AwakenTransform(int heroId, int route)
        {
            V2AwakenTransformCount++;
            PulseAwakening(heroId, route, true);
            int seat = draft != null ? draft.Roster.IndexOf(heroId) : -1;
            if (seat >= 0 && seat < v2SeatFlashUntil.Length) v2SeatFlashUntil[seat] = playTime + 0.45f;
            string ult = EndlessRoster.Get(heroId).Ultimates[Mathf.Clamp(route - 1, 0, 1)];
            // 已有贴身觉醒演出的武将不再叠通用光柱和第二个脚环。
            if (AwakeningIndex(heroId,route) < 0 || !poses[heroId,0])
                PlayV2UpgradePillar(heroId, EndlessV2Quality.Precious, "觉醒 · " + ult + "！");
            SpawnV2Callout(heroId, ult + "！", 95, true);
            GameAudio.PlayGuijinAwakening();
            GameAudio.PlayHeroUltVoice(EndlessRoster.Get(heroId).Id, 95, true);
            if (!ReduceFlash) flashPower = Mathf.Max(flashPower, 0.24f);
            Announce(EndlessRoster.Get(heroId).Name + " 原地觉醒 · " + ult + "！");
        }

        private void UpdateV2Pillars()
        {
            UpdateV2XiahouGuardView();
            UpdateV2SynergyBeams();
            UpdateV2Callouts();
            for (int i = v2Pillars.Count - 1; i >= 0; i--)
            {
                V2PillarFx fx = v2Pillars[i];
                float elapsed = playTime - fx.Start;
                if (elapsed >= fx.Duration)
                {
                    if (fx.GlowBeam != null) Remove(fx.GlowBeam.rectTransform);
                    if (fx.CoreBeam != null) Remove(fx.CoreBeam.rectTransform);
                    if (fx.GroundRing != null) Remove(fx.GroundRing.rectTransform);
                    if (fx.Floating != null) Remove(fx.Floating.rectTransform);
                    v2Pillars.RemoveAt(i);
                    continue;
                }
                float t = elapsed / fx.Duration;
                float a = Mathf.Clamp01(1f - t);
                if (fx.GlowBeam != null)
                {
                    fx.GlowBeam.color = new Color(fx.Hue.r, fx.Hue.g, fx.Hue.b, a * 0.72f);
                    fx.GlowBeam.rectTransform.localScale = new Vector3(1f + t * 0.45f, 1f + t * 0.15f, 1f);
                }
                if (fx.CoreBeam != null)
                {
                    fx.CoreBeam.color = new Color(1f, 0.98f, 0.90f, a * 0.55f);
                }
                if (fx.GroundRing != null)
                {
                    fx.GroundRing.color = new Color(fx.Hue.r, fx.Hue.g, fx.Hue.b, a * 0.82f);
                    float rs = 0.65f + t * 1.15f;
                    fx.GroundRing.rectTransform.localScale = new Vector3(rs, rs * 0.56f, 1f);
                }
                if (fx.Floating != null)
                {
                    fx.Floating.color = new Color(fx.Hue.r, fx.Hue.g, fx.Hue.b, a);
                    fx.Floating.rectTransform.anchoredPosition = new Vector2(fx.At.x - 170f, -UpgradeLabelY(fx.At.y, t));
                }
            }
        }

        // 军议补击只有命中事件。用出手武将自己的图案，不重复触发攻击、大招或语音。
        private void PlayTacticHit(int hero, BattleEvent ev)
        {
            bool echo = ev.ActionKey == "v2.rc7.echo";
            if (!echo && ev.ActionKey != "v2.rc7.pursuit" && ev.ActionKey != "v2.rc7.volley") return;
            Vector2 end = Spot(ev.Target) + new Vector2(0, -34);
            Color tint = V2HeroDamageTint(hero);
            tint.a = ReduceFlash ? .50f : .83f;
            if (echo || ReduceFlash)
            {
                float size = ReduceFlash ? 74 : 118;
                SpawnV2DirectSpriteFx(LoadV2SignatureSprite(hero, echo ? 2 : 1), end, end, size, size,
                    .25f, tint, .8f, 1.04f);
                return;
            }
            Vector2 start = officers[hero] ? new Vector2(officers[hero].rectTransform.anchoredPosition.x,
                -officers[hero].rectTransform.anchoredPosition.y - 55) : end + new Vector2(0, -90);
            SpawnV2DirectSpriteFx(LoadV2SignatureSprite(hero, 0), start, end, 92, 72, .17f, tint, .86f, 1f, 0, 0, true);
            SpawnV2DirectSpriteFx(LoadV2SignatureSprite(hero, 1), end, end, 86, 86, .18f, tint, .7f, 1.06f, 0, 0, false, 0, .13f);
        }

        private void HandleV2Event(BattleEvent ev)
        {
            if (ev == null) return;
            if (IsV2 && (ev.Kind.StartsWith("rc7_", StringComparison.Ordinal) || ev.Kind.StartsWith("rc8_", StringComparison.Ordinal)))
                HandleRc7Event(ev);
            if (HasOrdersUI && ev.Kind.StartsWith("rc11_", StringComparison.Ordinal))
                HandleRc11Event(ev);
            switch (ev.Kind)
            {
                case "v2_attack": case "v2_synergy": case "v2_wave_clear":
                case "rc11_order_guard": case "rc11_order_volley": case "rc11_guard_block":
                case "wave": case "boss_warning": case "boss_phase": case "leak":
                    PlayEventAudio(ev);
                    break;
            }
            if (ev.Kind == "v2_route_contact")
            {
                int h = EndlessRoster.IndexOf(ev.HeroId);
                if (h >= 0 && UsesContact(h)) QueueContact(h,ev,draft.Awaken[h],true);
                return;
            }
            if (ev.Kind == "hit" && ev.ActualDamage > 0f)
            {
                HitCount++;
                if (IsGuijin && ScheduleHit(ev)) return;
                int hitHeroId = EndlessRoster.IndexOf(ev.HeroId);
                if (IsV2 && hitHeroId >= 0) PlayTacticHit(hitHeroId, ev);
                bool executed = ev.Text == "斩杀";
                if (ev.CritTier >= 1) GameAudio.PlayV2CritHit(ev.CritTier >= 2 || executed);
                RenderV2DamageNumber(Spot(ev.Target), ev.ActualDamage, ev.CritTier, executed, hitHeroId, ev.TargetEnemyId);
                Troop s;
                if (troops.TryGetValue(ev.TargetEnemyId, out s))
                {
                    if (IsV2)
                    {
                        float dir = hitHeroId >= 0 && face[hitHeroId] != 0 ? face[hitHeroId] : -s.Dir;
                        ReactToStrike(s, ev.CritTier > 0 ? Weight.Solid : Weight.Brush,dir);
                        return;
                    }
                    s.Red = playTime + 0.12f;
                    s.HitDuration = 0.12f;
                    s.HitUntil = playTime + 0.085f;
                    s.HitPush = ev.CritTier >= 1 ? 6f : 3f;
                    s.HitFire = false;
                }
                return;
            }
            if (ev.Kind == "v2_attack")
            {
                int h = EndlessRoster.IndexOf(ev.HeroId);
                if (h < 0) return;
                Vector2 a = Spot(ev.Position), b = Spot(ev.Target);
                if (UsesContact(h))
                {
                    // 同一帧的绝技和普攻共用出手，普攻不打断多段绝技。
                    if (castAt[h] != playTime || special[h] == 0)
                    {
                        if (castAt[h] != playTime || !HasBranch(h)) StartStrike(h,ev,0);
                        QueueContact(h,ev,0,true);
                    }
                    ActionEventCount++;
                    LastAction = ev.ActionKey;
                    return;
                }
                if (b.x != a.x) face[h] = b.x < a.x ? -1f : 1f;
                castAt[h] = playTime;
                TriggerV2Stance(h, a, b);
                ActionEventCount++;
                LastAction = ev.ActionKey;
                Vector2 fromChest = a + new Vector2(0f, -68f);
                Vector2 toBody = b + new Vector2(0f, -34f);
                float fxScale = V2HeroFxScale(h);

                // 1. 出招溯源起手闪光（瘦身至 56px / alpha=0.72）
                Sprite auraSp = ui.LoadSprite(UiSkin.HeroAuraGlow);
                if (auraSp != null)
                {
                    Color hTint = V2HeroDamageTint(h);
                    SpawnV2DirectSpriteFx(auraSp, fromChest, fromChest, 56f * fxScale, 56f * fxScale, 0.14f, new Color(hTint.r, hTint.g, hTint.b, 0.72f), 1.0f, 0.32f);
                }

                // 2. 普攻专属气劲飞行 Signature[h, 0] (78~96px, alpha=0.84, 0.20~0.25s) + 单层精炼落点爆花 (72~92px, alpha=0.76)
                Sprite sig0 = LoadV2SignatureSprite(h, 0);
                Sprite sig1 = LoadV2SignatureSprite(h, 1);
                bool isArc = (h == 2 || h == 12 || h == 14);
                bool align = !(h == 9 || isArc);
                float flyDur = (h == 2 || h == 12 || h == 10) ? 0.25f : (h == 5 || h == 1 || h == 13 ? 0.20f : 0.22f);
                float projW = (h == 0 || h == 3 || h == 7 || h == 8 ? 92f : h == 4 || h == 11 ? 96f : h == 5 ? 86f : 78f) * fxScale;
                float projH = (h == 5 ? 44f : isArc ? 76f : 68f) * fxScale;
                if (IsGuijin) { projW *= 1.28f; projH *= h == 1 ? .86f : 1.08f; }
                if (sig0 != null)
                {
                    SpawnV2DirectSpriteFx(sig0, fromChest, toBody, projW, projH, flyDur, new Color(1f, 1f, 1f, 0.84f), 0.82f, 1.06f,
                        h == 9 ? 200f : (isArc ? 120f : 0f), h == 2 ? 56f : (h == 14 ? 40f : (h == 12 ? 26f : 0f)), align);
                }
                else
                {
                    Color hh = HeroHue(h);
                    SpawnV2SpriteFx("vfx_slash_jade", null, fromChest, toBody, 84f * fxScale, 54f * fxScale, flyDur, new Color(hh.r, hh.g, hh.b, 0.82f), 0.80f, 1.05f, 0f, 0f, true);
                }

                float sparkDelay = flyDur * (IsGuijin ? .86f : .70f);
                float burstSz = Mathf.Clamp(ev.SkillRange * 0.78f, 72f, 92f) * fxScale;
                if (sig1 != null)
                {
                    SpawnV2DirectSpriteFx(sig1, toBody, toBody, burstSz, burstSz, 0.22f, new Color(1f, 1f, 1f, 0.76f), 0.72f, 1.12f, 0f, 0f, false, Angle(a, b) * 0.2f, sparkDelay);
                }
                else
                {
                    string hitAtlas = (h == 3 || h == 7 || h == 8) ? "slash_crimson"
                        : (h == 2 || h == 12 || h == 14) ? "fire"
                        : (h == 10) ? "frost"
                        : (h == 6 || h == 9) ? "lightning"
                        : "slash";
                    Color hTint = V2HeroDamageTint(h);
                    SpawnV2SpriteFx(null, hitAtlas, toBody, toBody, burstSz, burstSz, 0.22f, new Color(hTint.r, hTint.g, hTint.b, 0.76f), 0.72f, 1.12f, 0f, 0f, false, false, (hitAtlas == "slash" || hitAtlas == "slash_crimson") ? Angle(a, b) : 0f, sparkDelay);
                }
                return;
            }
            if (ev.Kind == "v2_effect")
            {
                int h = EndlessRoster.IndexOf(ev.HeroId);
                if (h < 0) return;
                Vector2 a = Spot(ev.Position), b = Spot(ev.Target);
                string key = ev.ActionKey ?? "";
                float fxScale = V2HeroFxScale(h);
                float r = Mathf.Max(70f, ev.SkillRange) * fxScale;

                if (key == "v2.mythic.thunder")
                {
                    SpawnV2SpriteFx(null, "lightning", b + new Vector2(0f, -95f), b + new Vector2(0f, -95f), 115f, 195f, 0.30f, new Color(1f, 0.49f, 0.32f, 0.78f), 0.9f, 1.12f);
                    Color rCol = UiFactory.Hex("FF5B52");
                    SpawnV2GroundRing(b, r * 1.65f, r * 0.92f, 0.34f, new Color(rCol.r, rCol.g, rCol.b, 0.68f), 0.45f, 1.18f);
                    if (!ReduceFlash) shake = Mathf.Max(shake, 0.14f);
                }
                else if (key.Contains("ult_") && IsV2 && AwakeningIndex(h, draft.Awaken[h]) >= 0)
                {
                    StartStrike(h,ev,draft.Awaken[h]);
                    if (HasBranch(h)) QueueContact(h,ev,draft.Awaken[h],true,0);
                }
                else if (key.Contains("ult_"))
                {
                    Sprite sig2 = LoadV2SignatureSprite(h, 2);
                    float bigSz = Mathf.Clamp(Mathf.Max(145f, r * 0.95f), 145f, 185f) * fxScale;
                    if (sig2 != null)
                        SpawnV2DirectSpriteFx(sig2, b + new Vector2(0f, -34f), b + new Vector2(0f, -46f), bigSz, bigSz, 0.40f, new Color(1f, 1f, 1f, 0.74f), 0.68f, 1.08f, 0f, 0f, false, 0f, 0f, true);
                    Color hTint = V2HeroDamageTint(h);
                    SpawnV2GroundRing(b, r * 1.60f, r * 0.90f, 0.38f, new Color(hTint.r, hTint.g, hTint.b, 0.65f), 0.45f, 1.22f);
                    if (!ReduceFlash) shake = Mathf.Max(shake, 0.14f);
                    int seat = draft != null ? draft.Roster.IndexOf(h) : -1;
                    if (seat >= 0 && seat < v2SeatFlashUntil.Length) v2SeatFlashUntil[seat] = playTime + 0.30f;
                }
                else if (UsesContact(h) && (castAt[h] == playTime || BeforeBranchImpact(h,key)) && string.IsNullOrEmpty(ev.CalloutText))
                    return;
                else if (key == "v2.guan.wide" || key == "v2.guan.back" || key == "v2.guan.wave" || key == "v2.guan.quake" || key == "v2.guan.thunder"
                    || key == "v2.huang.rain" || key == "v2.zhou.phoenix" || key == "v2.zhang.roar" || key == "v2.ma.charge"
                    || key == "v2.sima.expand" || key == "v2.guo.avalanche" || key == "v2.luxun.lotus" || key == "v2.sx.nuke")
                {
                    Sprite sig2 = LoadV2SignatureSprite(h, 2);
                    if (sig2 != null)
                    {
                        float sz2 = Mathf.Clamp(Mathf.Max(125f, r * 0.85f), 125f, 155f) * fxScale;
                        SpawnV2DirectSpriteFx(sig2, b + new Vector2(0f, -26f), b + new Vector2(0f, -38f), sz2, sz2, 0.34f, new Color(1f, 1f, 1f, 0.72f), 0.70f, 1.08f, 0f, 0f, false, 0f, 0f, true);
                    }
                    if (key == "v2.huang.rain")
                    {
                        for (int k = 0; k < 5; k++)
                        {
                            Vector2 dst = b + new Vector2(((k % 3) - 1) * 42f, ((k / 3) - 0.5f) * 28f);
                            SpawnV2SpriteFx("vfx_arrow_gold", null, dst + new Vector2(150f, -250f), dst, 86f, 24f, 0.20f, new Color(1f, 0.91f, 0.66f, 0.82f), 1f, 1f, 0f, 0f, true, false, 0f, k * 0.04f);
                        }
                    }
                    else if (key == "v2.guan.thunder")
                    {
                        SpawnV2SpriteFx(null, "lightning", b + new Vector2(0f, -88f), b + new Vector2(0f, -88f), 112f, 185f, 0.28f, new Color(0.45f, 0.96f, 0.86f, 0.74f), 0.9f, 1.08f);
                    }
                    Color hTint = V2HeroDamageTint(h);
                    SpawnV2GroundRing(b, r * 1.45f, r * 0.82f, 0.30f, new Color(hTint.r, hTint.g, hTint.b, 0.60f), 0.42f, 1.15f);
                }
                else if (key == "v2.guan.exec_chain" || key == "v2.huang.pierce" || key == "v2.huang.triple" || key == "v2.huang.boomerang" || key == "v2.huang.firebomb" || key == "v2.zhou.blast" || key == "v2.zhou.burnout" || key == "v2.zhou.wave" || key == "v2.zhou.link" || key == "v2.zhou.twin")
                {
                    if (key == "v2.huang.triple")
                    {
                        for (int k = -1; k <= 1; k++)
                            SpawnV2SpriteFx("vfx_arrow_gold", null, a + new Vector2(0, -68), b + new Vector2(k * 22f, -34f + k * 24f), 90f, 24f, 0.20f, new Color(1f, 1f, 1f, 0.84f), 1f, 1f, 0f, 0f, true);
                    }
                    else if (key == "v2.zhou.link")
                    {
                        for (int k = 0; k <= 2; k++)
                        {
                            Vector2 pt = Vector2.Lerp(a, b, k * 0.5f);
                            SpawnV2SpriteFx(null, "fire", pt, pt, 82f, 82f, 0.32f, new Color(1f, 1f, 1f, 0.72f), 0.8f, 1.05f, 0f, 0f, false, true);
                        }
                    }
                    else if (key == "v2.huang.pierce" || key == "v2.huang.boomerang")
                    {
                        SpawnV2SpriteFx("vfx_arrow_gold", null, a + new Vector2(0, -68), b + new Vector2(0, -34), 106f, 28f, 0.20f, new Color(1f, 0.91f, 0.66f, 0.84f), 1f, 1.05f, 0f, key == "v2.huang.boomerang" ? 20f : 0f, true);
                    }
                    else
                    {
                        float s1Sz = Mathf.Min(115f, r * 1.15f);
                        Sprite s1 = LoadV2SignatureSprite(h, 1);
                        if (s1 != null) SpawnV2DirectSpriteFx(s1, b, b, s1Sz, s1Sz, 0.24f, new Color(1f, 1f, 1f, 0.74f), 0.68f, 1.12f);
                        else SpawnV2SpriteFx(null, (h == 2 || h == 5) ? "fire" : "slash", b, b, s1Sz, s1Sz, 0.26f, new Color(1f, 1f, 1f, 0.74f), 0.68f, 1.12f);
                    }
                }
                else if (key.StartsWith("v2.guo.", StringComparison.Ordinal))
                {
                    float s1Sz = Mathf.Min(115f, r * 1.12f);
                    Sprite s1 = LoadV2SignatureSprite(h, 1);
                    if (s1 != null) SpawnV2DirectSpriteFx(s1, b, b, s1Sz, s1Sz, 0.24f, new Color(1f, 1f, 1f, 0.74f), 0.68f, 1.12f);
                    else SpawnV2SpriteFx(null, "frost", b, b, s1Sz, s1Sz, 0.28f, new Color(1f, 1f, 1f, 0.74f), 0.70f, 1.12f);
                }
                else if (key.StartsWith("v2.sima.", StringComparison.Ordinal) || key.StartsWith("v2.liao.", StringComparison.Ordinal))
                {
                    float s1Sz = Mathf.Min(115f, r * 1.12f);
                    Sprite s1 = LoadV2SignatureSprite(h, 1);
                    if (s1 != null) SpawnV2DirectSpriteFx(s1, b, b, s1Sz, s1Sz, 0.24f, new Color(1f, 1f, 1f, 0.74f), 0.68f, 1.12f);
                    else SpawnV2SpriteFx("vfx_lightning_purple", null, a, b, s1Sz, s1Sz * 0.85f, 0.24f, new Color(1f, 1f, 1f, 0.74f), 0.65f, 1.12f, 0f, 0f, false);
                }
                else if (key.StartsWith("v2.luxun.", StringComparison.Ordinal) || key.StartsWith("v2.sx.", StringComparison.Ordinal))
                {
                    float s1Sz = Mathf.Min(115f, r * 1.12f);
                    Sprite s1 = LoadV2SignatureSprite(h, 1);
                    if (s1 != null) SpawnV2DirectSpriteFx(s1, b, b, s1Sz, s1Sz, 0.24f, new Color(1f, 1f, 1f, 0.74f), 0.68f, 1.12f);
                    else SpawnV2SpriteFx(null, "fire", b, b, s1Sz, s1Sz, 0.26f, key.StartsWith("v2.sx.", StringComparison.Ordinal) ? new Color(1f, 0.60f, 0.76f, 0.74f) : new Color(1f, 1f, 1f, 0.74f), 0.65f, 1.12f);
                }
                else if (key.StartsWith("v2.zhang.", StringComparison.Ordinal) || key.StartsWith("v2.dian.", StringComparison.Ordinal) || key.StartsWith("v2.xiahou.", StringComparison.Ordinal))
                {
                    float s1Sz = Mathf.Min(115f, r * 1.12f);
                    if (key == "v2.xiahou.shield")
                        SpawnV2SpriteFx("vfx_shield_wall", null, b, b, s1Sz, s1Sz, 0.42f, new Color(1f, 1f, 1f, 0.74f), 0.8f, 1.08f);
                    else
                    {
                        Sprite s1 = LoadV2SignatureSprite(h, 1);
                        if (s1 != null) SpawnV2DirectSpriteFx(s1, b, b, s1Sz, s1Sz, 0.24f, new Color(1f, 1f, 1f, 0.74f), 0.68f, 1.12f);
                        else SpawnV2SpriteFx(null, "slash_crimson", b, b, s1Sz, s1Sz, 0.26f, new Color(1f, 1f, 1f, 0.74f), 0.70f, 1.12f);
                    }
                }
                else if (key.StartsWith("v2.zhao.", StringComparison.Ordinal) || key.StartsWith("v2.ma.", StringComparison.Ordinal) || key.StartsWith("v2.sunce.", StringComparison.Ordinal) || key.StartsWith("v2.gan.", StringComparison.Ordinal))
                {
                    float s0Sz = Mathf.Min(115f, r * 1.05f);
                    Sprite s0 = LoadV2SignatureSprite(h, 0);
                    Sprite s1 = LoadV2SignatureSprite(h, 1);
                    if (s0 != null) SpawnV2DirectSpriteFx(s0, a, b, s0Sz, s0Sz * 0.72f, 0.22f, new Color(1f, 1f, 1f, 0.78f), 0.78f, 1.08f, 0f, 0f, true);
                    if (s1 != null) SpawnV2DirectSpriteFx(s1, b, b, Mathf.Min(100f, s0Sz), Mathf.Min(100f, s0Sz), 0.22f, new Color(1f, 1f, 1f, 0.74f), 0.68f, 1.10f, 0f, 0f, false, 0f, 0.14f);
                }
                else
                {
                    float s1Sz = Mathf.Min(115f, r * 1.12f);
                    Sprite s1 = LoadV2SignatureSprite(h, 1);
                    if (s1 != null) SpawnV2DirectSpriteFx(s1, b, b, s1Sz, s1Sz, 0.24f, new Color(1f, 1f, 1f, 0.74f), 0.72f, 1.10f);
                }

                if (!string.IsNullOrEmpty(ev.CalloutText))
                {
                    int prio = key.Contains("mythic") ? 88 : (key.Contains("ult_") ? 80 : 0);
                    bool shown = prio > 0 && SpawnV2Callout(h, ev.CalloutText, prio, false);
                    if (!CoordinatedBattle || prio != 80 || shown)
                        Announce(EndlessRoster.Get(h).Name + " · " + ev.CalloutText);
                    if (shown) GameAudio.PlayHeroUltVoice(EndlessRoster.Get(h).Id,84,false);
                    if (CoordinatedBattle && prio == 80 && !ReduceFlash)
                    {
                        int seat = draft.Roster.IndexOf(h);
                        if (seat >= 0 && seat < v2SeatFlashUntil.Length)
                            v2SeatFlashUntil[seat] = playTime + .26f;
                    }
                }
                return;
            }
            if (ev.Kind == "v2_synergy")
            {
                int g = Mathf.RoundToInt(ev.Amount);
                if (!ReduceFlash) shake = Mathf.Max(shake, 0.17f); // ~3.2px 轻震屏
                SpawnV2SynergyBeam(g, Spot(ev.Position), Spot(ev.Target), ev.CalloutText);
                var sDef = EndlessSynergies.Get(g);
                if (sDef != null) SpawnV2Callout(sDef.HeroA, !string.IsNullOrEmpty(ev.CalloutText) ? ev.CalloutText : (sDef.Name + "！"), 88, false);
                return;
            }
            if (ev.Kind == "v2_skill_highlight")
            {
                // 此事件仅表示学会后的首次出手，并不代表条件技已经命中。
                int hero = EndlessRoster.IndexOf(ev.HeroId);
                int slot = (int)ev.Amount;
                if (hero >= 0 && slot >= 0 && slot < EndlessV2Defs.BasicSkillsPerHero)
                    Announce(EndlessRoster.Get(hero).Name + " 已学会 " + EndlessV2Defs.BasicSkills[hero][slot].Name);
                return;
            }
            if (ev.Kind == "v2_wave_clear" || ev.Kind == "boss_spawn" || ev.Kind == "boss_warning"
                || (IsV2 && (ev.Kind == "wave" || ev.Kind == "boss_phase")))
            {
                Announce(ev.Text);
                return;
            }
            if (ev.Kind == "kill")
            {
                KillCount++;
                KillBurst(Spot(ev.Position), EndlessRoster.IndexOf(ev.HeroId));
            }
            else if (ev.Kind == "leak" && ev.Amount > 0)
            {
                Announce("城防 −" + (int)ev.Amount);
                if (vignette != null && Application.isPlaying) vignette.Flash(0.42f);
            }
        }
        private void UpdateV2XiahouGuardView()
        {
            if (field == null || Session == null || !IsV2) return;
            Point2 gp;
            bool show = Session.GetV2XiahouGuardPosition(out gp);
            if (!show)
            {
                if (v2XiahouGuardBand != null) v2XiahouGuardBand.enabled = false;
                return;
            }
            if (v2XiahouGuardBand == null)
            {
                v2XiahouGuardBand = ui.Box(field, "夏侯惇前线警戒带", 0, 0, 26f, 142f, new Color(0.95f, 0.24f, 0.20f, 0.52f), false);
                v2XiahouGuardBand.raycastTarget = false;
                Sprite sp = LoadV2Sprite("vfx_shield_wall");
                if (sp != null) { v2XiahouGuardBand.sprite = sp; v2XiahouGuardBand.preserveAspect = true; v2XiahouGuardBand.rectTransform.sizeDelta = new Vector2(118f, 118f); }
                Pivot(v2XiahouGuardBand.rectTransform);
            }
            v2XiahouGuardBand.enabled = true;
            float pulse = 0.40f + 0.14f * Mathf.Sin(playTime * 5.0f);
            v2XiahouGuardBand.color = new Color(0.98f, 0.30f, 0.24f, pulse);
            Position(v2XiahouGuardBand.rectTransform, Spot(gp));
        }

        private void SpawnV2SynergyBeam(int groupIndex, Vector2 a, Vector2 b, string callout)
        {
            var def = EndlessSynergies.Get(groupIndex);
            if (def == null) return;
            V2SynergyBeamCount++;
            Color colA = HeroHue(def.HeroA);
            Color colB = HeroHue(def.HeroB);
            if (draft != null)
            {
                int seatA = draft.Roster.IndexOf(def.HeroA);
                int seatB = draft.Roster.IndexOf(def.HeroB);
                if (seatA >= 0 && seatA < v2SeatFlashUntil.Length) v2SeatFlashUntil[seatA] = playTime + 0.45f;
                if (seatB >= 0 && seatB < v2SeatFlashUntil.Length) v2SeatFlashUntil[seatB] = playTime + 0.45f;
            }
            Vector2 mid = (a + b) * 0.5f;
            string text = !string.IsNullOrEmpty(callout) ? callout : (def.Name + "！");
            Announce("【联动】" + text);
            if (air == null || stable == null) return;

            Image beamA = null, beamB = null;
            if (!ReduceFlash)
            {
                Sprite beamSp = ui.LoadSprite(UiSkin.HeroAuraGlow);
                float dist = Mathf.Max(40f, Vector2.Distance(a, b));
                float ang = Angle(a, b);
                beamA = ui.Box(air, "联动光束A", 0, 0, dist * 1.08f, 34f, new Color(colA.r, colA.g, colA.b, 0.86f), false);
                if (beamSp != null) beamA.sprite = beamSp;
                beamA.raycastTarget = false; Pivot(beamA.rectTransform);
                Position(beamA.rectTransform, mid + new Vector2(0f, -8f));
                beamA.rectTransform.localRotation = Quaternion.Euler(0, 0, ang);

                beamB = ui.Box(air, "联动光束B", 0, 0, dist * 1.08f, 34f, new Color(colB.r, colB.g, colB.b, 0.86f), false);
                if (beamSp != null) beamB.sprite = beamSp;
                beamB.raycastTarget = false; Pivot(beamB.rectTransform);
                Position(beamB.rectTransform, mid + new Vector2(0f, 8f));
                beamB.rectTransform.localRotation = Quaternion.Euler(0, 0, ang);
            }
            // 多将场已有稳定层题字，光束中点再写一次会横穿武将面部。
            Text lbl = null;
            if (!CoordinatedBattle)
            {
                lbl = Type(stable, text, mid.x - 160f, mid.y - 44f, 320f, 56f, 38, UiFactory.Hex("FFF3C4"));
                lbl.raycastTarget = false;
                lbl.horizontalOverflow = HorizontalWrapMode.Overflow;
                InkShadow(lbl);
            }
            v2SynergyBeams.Add(new V2SynergyBeamFx { BeamA = beamA, BeamB = beamB, Callout = lbl, Start = playTime, Duration = 0.45f, ColA = colA, ColB = colB, Mid = mid });
        }

        private void UpdateV2SynergyBeams()
        {
            for (int i = v2SynergyBeams.Count - 1; i >= 0; i--)
            {
                V2SynergyBeamFx fx = v2SynergyBeams[i];
                float elapsed = playTime - fx.Start;
                if (elapsed >= fx.Duration)
                {
                    if (fx.BeamA != null) Remove(fx.BeamA.rectTransform);
                    if (fx.BeamB != null) Remove(fx.BeamB.rectTransform);
                    if (fx.Callout != null) Remove(fx.Callout.rectTransform);
                    v2SynergyBeams.RemoveAt(i);
                    continue;
                }
                float a = Mathf.Clamp01(1f - elapsed / fx.Duration) * (CoordinatedBattle ? .53f : 1f);
                if (fx.BeamA != null) fx.BeamA.color = new Color(fx.ColA.r, fx.ColA.g, fx.ColA.b, a * 0.90f);
                if (fx.BeamB != null) fx.BeamB.color = new Color(fx.ColB.r, fx.ColB.g, fx.ColB.b, a * 0.90f);
                if (fx.Callout != null)
                {
                    fx.Callout.color = new Color(1f, 0.95f, 0.77f, a);
                    fx.Callout.rectTransform.anchoredPosition = new Vector2(fx.Mid.x - 160f, -(fx.Mid.y - 44f - elapsed * 58f));
                }
            }
        }
    }
}
