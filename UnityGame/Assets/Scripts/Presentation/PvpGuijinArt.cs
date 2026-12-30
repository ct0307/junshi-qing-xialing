using System;
using System.Collections.Generic;
using UnityEngine;

namespace YanyiSandpan.Presentation
{
    // 由 UiFactory 持有，局外、战役和博望共用一份图集切片。
    public sealed class PvpGuijinArt : IDisposable
    {
        [Serializable]
        private sealed class AtlasManifest
        {
            public int ArtifactCols = 4;
            public int ArtifactRows = 4;
            public List<string> ArtifactKeys = new List<string>();
            public int HeroCols = 8;
            public int HeroRows = 6;
            public List<string> HeroIds = new List<string>();
        }

        private readonly UiFactory ui;
        private bool enemiesLoaded, effectsLoaded;
        private Sprite pedestal;
        public Sprite Pedestal { get { LoadEnemies(); return pedestal; } }
        public int ArtifactCount { get { return artifacts.Count; } }
        public int HeroFace44Count { get { return heroFaces44.Count; } }
        public int HeroBody44Count { get { return heroBodies44.Count; } }

        private readonly Dictionary<string, Sprite> heroBodiesNight = new Dictionary<string, Sprite>(StringComparer.Ordinal);
        private readonly Dictionary<string, Sprite> heroFacesNight = new Dictionary<string, Sprite>(StringComparer.Ordinal);
        private readonly Dictionary<string, Sprite> heroBodies44 = new Dictionary<string, Sprite>(StringComparer.Ordinal);
        private readonly Dictionary<Sprite, Sprite> fieldBodies = new Dictionary<Sprite, Sprite>();
        private Texture2D officerSheet, fieldSheet;
        private bool fieldSheetTried;
        private readonly Dictionary<string, Sprite> heroFaces44 = new Dictionary<string, Sprite>(StringComparer.Ordinal);
        private readonly Dictionary<string, Sprite> artifacts = new Dictionary<string, Sprite>(StringComparer.Ordinal);
        private readonly Dictionary<string, Sprite> enemySprites = new Dictionary<string, Sprite>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> heroVfxIndex = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Sprite[] bolts = new Sprite[15];
        private readonly Sprite[] sparks = new Sprite[15];
        private readonly Sprite[] spirits = new Sprite[15];
        private readonly List<Sprite> ownedSlices = new List<Sprite>();
        private bool disposed;
        private readonly Dictionary<string, int> riverIndex = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Sprite[,] riverFx = new Sprite[3, GuijinSignatures.Heroes.Length];
        private static readonly string[] RiverSheets = { "RiverBolts", "RiverSparks", "RiverSpirits" };

        public PvpGuijinArt(UiFactory ui)
        {
            if (ui == null) throw new ArgumentNullException("ui");
            this.ui = ui;
            LoadHeroes();
            for (int i = 0; i < GuijinSignatures.Heroes.Length; i++)
                riverIndex.Add(GuijinSignatures.Heroes[i], i);
        }

        // 战场站桩立绘：已有 15 将优先取夜战专绘，其余 29 将无缝使用 44 将归津三头身新稿。
        public Sprite GetHeroBody(string heroId)
        {
            if (string.IsNullOrEmpty(heroId)) return null;
            Sprite s;
            if (heroBodiesNight.TryGetValue(heroId, out s)) return s;
            return heroBodies44.TryGetValue(heroId, out s) ? s : null;
        }

        // 44 格立绘的脚底均留了 13～15 像素透明边。夜战专绘已紧裁，不用扣除。
        internal float FootInset(Sprite body)
        {
            return body != null && (body.texture == officerSheet || body.texture == fieldSheet) ? 14f / 384f : 0;
        }

        // 近景保留原画。战场共用一份半尺寸的多级纹理，避免小兵器和衣纹在移动时闪烁。
        public Sprite FieldBody(Sprite source)
        {
            if (source == null || source.texture != officerSheet || disposed) return source;
            Sprite cached;
            if (fieldBodies.TryGetValue(source, out cached)) return cached;
            if (!fieldSheetTried)
            {
                fieldSheetTried = true;
                if ((SystemInfo.copyTextureSupport & UnityEngine.Rendering.CopyTextureSupport.RTToTexture) != 0)
                {
                    var sheet = new Texture2D(officerSheet.width / 2, officerSheet.height / 2, TextureFormat.RGBA32, true);
                    sheet.name = "归津阵前立绘";
                    sheet.filterMode = FilterMode.Trilinear;
                    sheet.mipMapBias = -.35f;
                    sheet.wrapMode = TextureWrapMode.Clamp;
                    sheet.Apply(false, true);
                    if (Graphics.ConvertTexture(officerSheet, sheet)) fieldSheet = sheet;
                    else Release(sheet);
                }
            }
            if (fieldSheet == null) return source;
            Rect r = source.rect;
            cached = SliceTex(fieldSheet, officerSheet.width, officerSheet.height, (int)r.x,
                officerSheet.height - (int)r.yMax, (int)r.width, (int)r.height);
            fieldBodies.Add(source, cached);
            return cached;
        }

        // 有夜战专绘时取同一原画的头部切片，保证选将、主将和战场的头冠、五官与须发一致。
        public Sprite GetHeroFace(string heroId)
        {
            if (string.IsNullOrEmpty(heroId)) return null;
            Sprite s;
            if (heroFacesNight.TryGetValue(heroId, out s)) return s;
            return heroFaces44.TryGetValue(heroId, out s) ? s : null;
        }

        // 终局展示与出战共用同一造型。
        public Sprite GetHeroFullCutout(string heroId)
        {
            return GetHeroBody(heroId);
        }

        public Sprite GetArtifact(string key)
        {
            Sprite s;
            return !string.IsNullOrEmpty(key) && artifacts.TryGetValue(key, out s) ? s : null;
        }

        public bool Owns(Sprite sprite) { return sprite != null && ownedSlices.Contains(sprite); }

        public Sprite GetEnemySprite(string enemyId)
        {
            Sprite s;
            if (string.IsNullOrEmpty(enemyId)) return null;
            if (enemyId.StartsWith("boss_", StringComparison.Ordinal))
            {
                Sprite general = GetHeroBody(enemyId.Substring(5));
                if (general != null) return general;
            }
            LoadEnemies();
            if (enemySprites.TryGetValue(enemyId, out s)) return s;
            if (enemyId == "cavalry") return GetEnemySprite("scout_cavalry");
            return enemySprites.TryGetValue("pvp_" + enemyId, out s) ? s : null;
        }

        public bool HasSignature(string heroId)
        {
            return !string.IsNullOrEmpty(heroId) && (heroVfxIndex.ContainsKey(heroId) || riverIndex.ContainsKey(heroId));
        }

        public Sprite GetBolt(string heroId)
        {
            return Signature(heroId, bolts, 0);
        }

        public Sprite GetSpark(string heroId)
        {
            return Signature(heroId, sparks, 1);
        }

        public Sprite GetSpirit(string heroId)
        {
            return Signature(heroId, spirits, 2);
        }

        public Sprite FireSpirit { get { LoadEffects(); return spirits[2] ?? spirits[12]; } } // 周瑜 / 陆逊烈焰魂纹

        private Sprite Signature(string heroId, Sprite[] painted, int kind)
        {
            if (string.IsNullOrEmpty(heroId)) return null;
            int idx;
            if (heroVfxIndex.TryGetValue(heroId, out idx))
            {
                LoadEffects();
                return painted[idx];
            }
            if (!riverIndex.TryGetValue(heroId, out idx)) return null;
            if (riverFx[kind, idx] == null)
            {
                int col = idx % 5, row = idx / 5;
                int left = GuijinSignatures.Columns[kind,col], top = GuijinSignatures.Rows[kind,row];
                int width = GuijinSignatures.Columns[kind,col+1] - left;
                int height = GuijinSignatures.Rows[kind,row+1] - top;
                Sprite sheet = ui.LoadSprite("Game/Guijin/" + RiverSheets[kind]);
                riverFx[kind, idx] = Slice(sheet,1145,1374,left+2,top+2,width-4,height-4);
            }
            return riverFx[kind, idx];
        }

        internal sealed class Gesture
        {
            internal readonly Sprite[] Frames = new Sprite[4];
            internal readonly float[] Feet = new float[4];
        }

        private readonly Dictionary<int, Gesture> gestures = new Dictionary<int, Gesture>();

        // 与无尽共用原画和脚点定义，按出场武将切片。战役只使用未觉醒的一排。
        internal Gesture GetGesture(Sprite standing)
        {
            int index = -1;
            foreach (var entry in heroBodiesNight)
                if (entry.Value == standing && heroVfxIndex.TryGetValue(entry.Key, out index)) break;
            if (index <= 0) return null;
            Gesture value;
            if (gestures.TryGetValue(index, out value)) return value;
            var pose = new Gesture();
            EndlessStage.VisitSequenceRects((h, coords) =>
            {
                if (h != index) return;
                Sprite sheet = ui.LoadSprite("Game/Guijin/Step" + h);
                for (int k = 0; k < 4; k++)
                {
                    int p = k == 0 ? 0 : 5*k + 3;
                    pose.Frames[k] = Slice(sheet,1280,720,coords[p],coords[p+1],coords[p+2],coords[p+3]);
                    pose.Feet[k] = (float)coords[p+4]/coords[p+2];
                }
            });
            EndlessStage.VisitPoseRows((h, name, x, foot, y, fx, fy, side) =>
            {
                if (h != index) return;
                Sprite sheet = ui.LoadSprite("Game/Guijin/" + name);
                for (int k = 0; k < 4; k++)
                {
                    int start = y[0] + (h == 7 && k == 0 ? 58 : 0);
                    int width = x[2*k+1] - x[2*k];
                    pose.Frames[k] = Slice(sheet,1448,1086,x[2*k],start,width,y[1]-start);
                    pose.Feet[k] = (foot[k] - x[2*k])/(float)width;
                }
            });
            foreach (Sprite frame in pose.Frames) if (frame == null) return null;
            gestures.Add(index, pose);
            return pose;
        }

        private Sprite Slice(Sprite sheet, int w, int h, int x, int y, int width, int height)
        {
            if (sheet == null || sheet.texture == null) return null;
            return SliceTex(sheet.texture, w, h, x, y, width, height);
        }

        private Sprite SliceTex(Texture2D tex, int w, int h, int x, int y, int width, int height)
        {
            if (tex == null || w <= 0 || h <= 0) return null;
            float sx = (float)tex.width / w;
            float sy = (float)tex.height / h;
            var rect = new Rect(x * sx, (h - y - height) * sy, width * sx, height * sy);
            Sprite sp = Sprite.Create(tex, rect, new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            ownedSlices.Add(sp);
            return sp;
        }

        private void BindHero(Sprite sheet, string id, int vfxIdx, int x, int y, int w, int h, int fx, int fy, int fSide)
        {
            Sprite body = Slice(sheet, 1254, 1254, x, y, w, h);
            Sprite face = Slice(sheet, 1254, 1254, fx, fy, fSide, fSide);
            if (body != null) heroBodiesNight[id] = body;
            if (face != null) heroFacesNight[id] = face;
            heroVfxIndex[id] = vfxIdx;
        }

        private void LoadNewConceptAtlases()
        {
            TextAsset manifestAsset = Resources.Load<TextAsset>("Game/Guijin/pvp-guijin-atlas");
            if (manifestAsset == null || string.IsNullOrEmpty(manifestAsset.text)) return;
            AtlasManifest manifest = JsonUtility.FromJson<AtlasManifest>(manifestAsset.text);
            if (manifest == null) return;

            Texture2D artTex = Resources.Load<Texture2D>("Game/Guijin/PvpArtifacts");
            if (artTex != null && manifest.ArtifactKeys != null && manifest.ArtifactCols > 0 && manifest.ArtifactRows > 0)
            {
                int cw = artTex.width / manifest.ArtifactCols;
                int ch = artTex.height / manifest.ArtifactRows;
                for (int i = 0; i < manifest.ArtifactKeys.Count; i++)
                {
                    string key = manifest.ArtifactKeys[i];
                    if (string.IsNullOrEmpty(key)) continue;
                    int col = i % manifest.ArtifactCols;
                    int row = i / manifest.ArtifactCols;
                    Sprite sp = SliceTex(artTex, artTex.width, artTex.height, col * cw, row * ch, cw, ch);
                    if (sp != null) artifacts[key] = sp;
                }
            }

            officerSheet = Resources.Load<Texture2D>("Game/Guijin/PvpHeroBodies44");
            Texture2D facesTex = Resources.Load<Texture2D>("Game/Guijin/PvpHeroFaces44");
            if (manifest.HeroIds != null && manifest.HeroCols > 0 && manifest.HeroRows > 0)
            {
                int bw = officerSheet != null ? officerSheet.width / manifest.HeroCols : 0;
                int bh = officerSheet != null ? officerSheet.height / manifest.HeroRows : 0;
                int fw = facesTex != null ? facesTex.width / manifest.HeroCols : 0;
                int fh = facesTex != null ? facesTex.height / manifest.HeroRows : 0;

                for (int i = 0; i < manifest.HeroIds.Count; i++)
                {
                    string heroId = manifest.HeroIds[i];
                    if (string.IsNullOrEmpty(heroId)) continue;
                    int col = i % manifest.HeroCols;
                    int row = i / manifest.HeroCols;
                    if (officerSheet != null && bw > 0 && bh > 0)
                    {
                        Sprite body = SliceTex(officerSheet, officerSheet.width, officerSheet.height, col * bw, row * bh, bw, bh);
                        if (body != null) heroBodies44[heroId] = body;
                    }
                    if (facesTex != null && fw > 0 && fh > 0)
                    {
                        Sprite face = SliceTex(facesTex, facesTex.width, facesTex.height, col * fw, row * fh, fw, fh);
                        if (face != null) heroFaces44[heroId] = face;
                    }
                }
            }
        }

        private void LoadHeroes()
        {
            LoadNewConceptAtlases();

            Sprite trio = ui.LoadSprite("Game/Guijin/Trio");
            if (trio != null)
            {
                heroBodiesNight["guan_yu"] = Slice(trio, 1774, 887, 3, 65, 553, 813);
                heroFacesNight["guan_yu"] = Slice(trio, 1774, 887, 77, 71, 371, 371);
                heroVfxIndex["guan_yu"] = 0;

                heroBodiesNight["zhao_yun"] = Slice(trio, 1774, 887, 588, 6, 562, 864);
                heroFacesNight["zhao_yun"] = Slice(trio, 1774, 887, 661, 91, 365, 365);
                heroVfxIndex["zhao_yun"] = 1;

                heroBodiesNight["zhang_fei"] = Slice(trio, 1774, 887, 1153, 0, 620, 871);
                heroFacesNight["zhang_fei"] = Slice(trio, 1774, 887, 1253, 105, 371, 371);
                heroVfxIndex["zhang_fei"] = 3;
            }

            Sprite a = ui.LoadSprite("Game/Guijin/HeroesA");
            if (a != null)
            {
                BindHero(a, "zhou_yu", 2, 6, 19, 375, 555, 86, 40, 246);
                BindHero(a, "ma_chao", 4, 396, 0, 392, 579, 458, 41, 261);
                BindHero(a, "huang_zhong", 5, 815, 15, 426, 569, 872, 42, 267);
                BindHero(a, "zhang_liao", 6, 1, 635, 393, 616, 74, 690, 259);
                BindHero(a, "dian_wei", 7, 400, 741, 428, 511, 487, 728, 282);
                BindHero(a, "xiahou_dun", 8, 831, 678, 417, 574, 883, 684, 254);
            }

            Sprite b = ui.LoadSprite("Game/Guijin/HeroesB");
            if (b != null)
            {
                BindHero(b, "sima_yi", 9, 18, 34, 389, 558, 68, 55, 264);
                BindHero(b, "guo_jia", 10, 422, 33, 381, 559, 457, 56, 264);
                BindHero(b, "sun_ce", 11, 809, 1, 427, 591, 880, 45, 266);
                BindHero(b, "lu_xun", 12, 35, 644, 371, 596, 81, 658, 256);
                BindHero(b, "gan_ning", 13, 420, 642, 383, 598, 477, 642, 267);
                BindHero(b, "sun_shangxiang", 14, 811, 645, 440, 595, 870, 665, 274);
            }

        }

        // 帅帐与名将录无需解码战场兵种、敌将或技能图集。
        private void LoadEnemies()
        {
            if (enemiesLoaded) return;
            enemiesLoaded = true;
            Sprite guard = ui.LoadSprite("Game/Guijin/Guard");
            if (guard != null)
            {
                enemySprites["pvp_shield"] = Slice(guard, 2172, 724, 102, 280, 345, 338);
                enemySprites["pvp_infantry"] = Slice(guard, 2172, 724, 590, 251, 374, 377);
                pedestal = Slice(guard, 2172, 724, 1645, 358, 498, 245);
            }

            Sprite strike = ui.LoadSprite("Game/Guijin/Strike");
            if (strike != null)
                enemySprites["scout_cavalry"] = Slice(strike, 2172, 724, 24, 132, 544, 488);

            Sprite vanguard = ui.LoadSprite("Game/Guijin/Vanguard");
            if (vanguard != null)
                enemySprites["pvp_cavalry"] = Slice(vanguard, 1254, 1254, 744, 600, 509, 634);

            Sprite legion = ui.LoadSprite("Game/Guijin/Legion");
            if (legion != null)
                enemySprites["pvp_healer"] = Slice(legion, 1254, 1254, 0, 40, 366, 483);

            Sprite warlords = ui.LoadSprite("Game/Guijin/Warlords");
            if (warlords != null)
                enemySprites["pvp_boss_lv_bu"] = Slice(warlords, 1254, 1254, 826, 0, 425, 589);

            Sprite assault = ui.LoadSprite("Game/Guijin/Assault");
            if (assault != null)
                enemySprites["pvp_boss_zhang_jiao"] = Slice(assault, 2172, 724, 1488, 3, 620, 683);

            if (heroBodiesNight.ContainsKey("zhang_liao")) enemySprites["pvp_boss_zhang_liao"] = heroBodiesNight["zhang_liao"];
            if (heroBodiesNight.ContainsKey("sima_yi")) enemySprites["pvp_boss_sima_yi"] = heroBodiesNight["sima_yi"];

            enemySprites["archer"] = Slice(assault, 2172, 724, 83, 155, 560, 523);
            enemySprites["elite"] = Slice(vanguard, 1254, 1254, 395, 681, 342, 558);
            enemySprites["boss_yuan_shao"] = Slice(warlords, 1254, 1254, 0, 1, 395, 589);
            enemySprites["boss_xu_chu"] = Slice(warlords, 1254, 1254, 404, 9, 416, 581);
            enemySprites["boss_cao_cao"] = Slice(warlords, 1254, 1254, 0, 649, 397, 581);

        }

        private void LoadEffects()
        {
            if (effectsLoaded) return;
            effectsLoaded = true;
            string[] names = { "Bolts", "Sparks", "Spirits" };
            Sprite[][] arrays = { bolts, sparks, spirits };
            for (int g = 0; g < 3; g++)
            {
                Sprite sheet = ui.LoadSprite("Game/Guijin/" + names[g]);
                if (sheet == null) continue;
                for (int h = 0; h < 15; h++)
                {
                    int x = (h % 5) * 324 + 5;
                    int y = (h / 5) * 323 + 5;
                    int height = 312;
                    if (g == 0)
                    {
                        y = h < 5 ? 72 : h < 10 ? 346 : 634;
                        height = h < 5 ? 228 : h < 10 ? 255 : 253;
                    }
                    arrays[g][h] = Slice(sheet, 1619, 971, x, y, 313, height);
                }
            }
        }

        private static void Release(UnityEngine.Object resource)
        {
            if (resource == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(resource);
            else UnityEngine.Object.DestroyImmediate(resource);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            gestures.Clear();
            for (int i = 0; i < ownedSlices.Count; i++) Release(ownedSlices[i]);
            ownedSlices.Clear();
            fieldBodies.Clear();
            Release(fieldSheet);
            fieldSheet = officerSheet = null;
            heroBodiesNight.Clear();
            heroFacesNight.Clear();
            heroBodies44.Clear();
            heroFaces44.Clear();
            artifacts.Clear();
            enemySprites.Clear();
        }
    }
}
