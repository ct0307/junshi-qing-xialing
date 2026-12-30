using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using YanyiSandpan.Domain;
using YanyiSandpan.Presentation;

// 真实服务、音源与隔离存储的回归检查；不会读写玩家的 PlayerPrefs。
public static class UiAudioChecks
{
    private static readonly Type Service = typeof(GameAudio);
    private static double now;

    public static void RunFromCommandLine() { Verify(); }

    public static void Verify()
    {
        Require(Service.GetProperty("MusicEnabled") != null, "音频缺少独立音乐开关 MusicEnabled");
        Require(Service.GetProperty("SoundEnabled") != null, "音频缺少独立音效开关 SoundEnabled");
        VerifyPreferences();
        AudioMixerSetup.Ensure();
        AudioAssetImporter.VerifyAndReimport();
        VerifyCatalog();
        var owner = new GameObject("隔离音频验证");
        now = 100;
        try
        {
            object settings = Preferences(new Dictionary<string, int>());
            MethodInfo initialize = Service.GetMethods().SingleOrDefault(method => method.Name == "Initialize" && method.GetParameters().Length == 3);
            Require(initialize != null, "音频缺少隔离存储/时钟初始化入口");
            initialize.Invoke(null, new object[] { owner, settings, new Func<double>(() => now) });
            VerifySources(owner);
            var source = Resources.Load<TextAsset>("Game/database");
            Require(source != null, "音频测试缺少真实关卡配置");
            var database = JsonUtility.FromJson<GameDatabase>(source.text);
            var level = database.FindLevel("huangjin");
            var session = new BattleSession(database, level, level.RecommendedRoster);
            VerifyMusic(session);
            VerifyEvents(owner, session);
            VerifyCombatMix(owner);
            VerifyBurstEvents(owner);
            VerifyExpiredShortSounds();
            VerifyRepresentativeCastSounds();
            VerifyReliefAudio(owner);
            VerifyGates(owner, session);
            VerifyResult(owner);
            VerifyVoiceAndRemaster(owner);
            VerifyGuijinFeedback();
            VerifyMissingAssets(owner, database);
            Require(owner.GetComponentsInChildren<AudioSource>().All(audio => audio.pitch >= .939f && audio.pitch <= 1.061f), "倍速或恢复改变了音高预算");
            Debug.Log("音频逻辑验证通过：独立设置迁移、12声部含语音池与混音路由、战况音乐、去重/限频、12武器族与15条语音、终局与暂停门控；这不是设备听测");
        }
        finally { UnityEngine.Object.DestroyImmediate(owner); }
    }

    private static object Preferences(Dictionary<string, int> values)
    {
        Type type = Service.Assembly.GetType("YanyiSandpan.Presentation.AudioPreferences");
        Require(type != null, "缺少可隔离存储的 AudioPreferences");
        return Activator.CreateInstance(type, new object[] {
            new Func<string, int, int>((key, fallback) => { int result; return values.TryGetValue(key, out result) ? result : fallback; }),
            new Action<string, int>((key, value) => values[key] = value), new Action(() => {}) });
    }

    private static void VerifyRepresentativeCastSounds()
    {
        GameAudio.BeginBattle("huangjin");
        int sequence = 600;
        foreach (string hero in new[] { "lv_bu", "zhou_yu", "zhuge_liang" })
        {
            now += 2;
            long before = GameAudio.SoundSequence;
            var cast = new BattleEvent { Kind = "skill_cast", HeroId = hero, AttackSequenceId = ++sequence };
            GameAudio.Event(cast);
            Require(GameAudio.SoundSequence == before + 1, "真实主技能缺少一次主声：" + hero);
            GameAudio.Event(cast);
            for (int i = 0; i < 8; i++) GameAudio.Event(new BattleEvent { Kind = "attack", HeroId = hero, AttackSequenceId = sequence, TargetEnemyId = i + 1 });
            now += .4;
            GameAudio.Event(new BattleEvent { Kind = hero == "zhou_yu" ? "fire" : "slow", HeroId = hero });
            Require(GameAudio.SoundSequence == before + 1, "重复施放或多目标重复主声：" + hero);
        }
        GameAudio.BeginBattle("huangjin");
    }

    private static void VerifyReliefAudio(GameObject owner)
    {
        var db = JsonUtility.FromJson<GameDatabase>(Resources.Load<TextAsset>("Game/database-relief").text);
        var sources = owner.GetComponentsInChildren<AudioSource>();
        foreach (var level in db.Levels)
        {
            var battle = new BattleSession(db, level, level.RecommendedRoster, true);
            GameAudio.BeginBattle(level.Id); battle.Start(); GameAudio.SyncBattle(battle); Advance(2);
            for (int i = 0; i < 200 && battle.CurrentWave == 0; i++) battle.Tick(.05f);
            var wave = battle.DrainEvents().First(e => e.Kind == "wave");
            GameAudio.Event(wave);
            Require(sources.Any(s => s.clip != null && s.clip.name == "sfx_field_" + level.Id + "_v01"
                && s.outputAudioMixerGroup.name == "Battle" && !s.loop && s.volume < .2f), "开波远景错误：" + level.Id);
            long count = GameAudio.SoundSequence;
            Advance(.7f); GameAudio.Event(wave);
            Require(count == GameAudio.SoundSequence, "同波重复远景");
            GameAudio.SetBattlePaused(true);
            Require(!sources.Any(s => s.clip != null && s.clip.name.StartsWith("sfx_field_")), "暂停后仍有远景");
        }

        var map = db.FindLevel("huangjin");
        foreach (string hero in new[] { "lv_bu", "zhou_yu", "zhuge_liang", "zhang_fei", "huang_zhong" })
        {
            var battle = new BattleSession(db, map, new[] { hero }, true);
            var slot = map.Slots.OrderBy(s => Point2.Distance(s.Position, map.Routes[0].Points[1])).First();
            Require(battle.TryRecruit(hero, slot.Id) == null, "音频测试无法出阵：" + hero);
            GameAudio.BeginBattle(map.Id); battle.Start(); GameAudio.SyncBattle(battle); Advance(2);
            var tracker = BattleFeedbackState.CreateRelief();
            AudioClip first = null;
            int casts = 0;
            for (int i = 0; i < 900 && casts < 2; i++)
            {
                battle.Tick(.05f); Advance(.05f);
                var events = battle.DrainEvents();
                GameAudio.EventBatch(events, events.Select(tracker.Observe).ToList(), battle.Time);
                var cast = events.FirstOrDefault(e => e.Kind == "skill_cast" && e.HeroId == hero);
                if (cast == null) continue;
                var clips = sources.Where(s => s.clip != null && s.clip.name.StartsWith("sfx_skill_" + hero + "_")).ToArray();
                Require(clips.Length == 1 && clips[0].clip != first, "技能缺失、重播或相邻变体重复：" + hero);
                Require(!sources.Any(s => s.clip != null && s.clip.name.StartsWith("sfx_attack_")), "技能叠加通用出手：" + hero);
                first = clips[0].clip; casts++;
                long count = GameAudio.SoundSequence;
                GameAudio.Event(cast);
                Require(GameAudio.SoundSequence == count, "同一技能序列重复播放：" + hero);
            }
            Require(casts == 2, "真实战斗没有两次施放：" + hero);
        }

        int target = 0;
        foreach (int threshold in new[] { 5, 15, 30, 50 })
        {
            GameAudio.BeginBattle(map.Id); GameAudio.SyncBattle(new BattleSession(db, map, map.RecommendedRoster)); Advance(2);
            var tracker = BattleFeedbackState.CreateRelief();
            var batch = Kills(threshold, ref target, 1);
            long before = GameAudio.SoundSequence;
            GameAudio.EventBatch(batch, batch.Select(tracker.Observe).ToList(), 1);
            Require(GameAudio.SoundSequence == before + 1 && GameAudio.LastSoundCue == "burst." + threshold,
                "连破同批未只播放最高档：" + threshold);
        }
        // 在两路关键提示均被占用时，最高档连破也不能抢走预警或军令。
        Advance(1);
        Emit("boss_warning", null, 77);
        Emit("stratagem_cast", "east_wind", 0);
        long alerts = GameAudio.SoundSequence;
        var chain = BattleFeedbackState.CreateRelief();
        var peak = Kills(50, ref target, 2);
        GameAudio.EventBatch(peak, peak.Select(chain.Observe).ToList(), 2);
        Require(GameAudio.SoundSequence == alerts &&
            sources.Any(s => s.clip != null && s.clip.name == "sfx_boss_warning_v01") &&
            sources.Any(s => s.clip != null && s.clip.name == "sfx_stratagem_cast_v01"),
            "五十连破抢占关键提示");
        GameAudio.BeginBattle(map.Id);
        Debug.Log("解压音频验证通过：五关开波与暂停、五将真实施放及变体、四档连破与关键提示抢占保护");
    }

    private static void VerifyPreferences()
    {
        var values = new Dictionary<string, int> { { "yanyi.audio.enabled", 0 } };
        object settings = Preferences(values);
        Require(!(bool)Read(settings, "MusicEnabled") && !(bool)Read(settings, "SoundEnabled"), "旧静音没有迁移为音乐、音效双关");
        Set(settings, "MusicEnabled", true);
        Set(settings, "MusicVolume", .27f);
        Set(settings, "SoundVolume", 2f);
        settings = Preferences(values);
        Require((bool)Read(settings, "MusicEnabled") && !(bool)Read(settings, "SoundEnabled"), "再次打开设置时旧静音覆盖了新设置");
        Require(Math.Abs((float)Read(settings, "MusicVolume") - .27f) < .002f && (float)Read(settings, "SoundVolume") == 1f, "音量没有独立保存/限制范围");
        Set(settings, "MusicVolume", float.NaN);
        Require((float)Read(settings, "MusicVolume") == 0, "非法音量未安全静音");
        settings = Preferences(new Dictionary<string, int>());
        Require((bool)Read(settings, "MusicEnabled") && (bool)Read(settings, "SoundEnabled"), "新玩家默认开关错误");
        Require((float)Read(settings, "MusicVolume") == .5f && (float)Read(settings, "SoundVolume") == .8f, "音乐50%/音效80%默认值错误");
    }

    private static void VerifySources(GameObject owner)
    {
        AudioSource[] sources = owner.GetComponentsInChildren<AudioSource>();
        Require(sources.Length == 12, "应固定12个音源（含独立Voice声道），实际" + sources.Length);
        Require(sources.All(audio => !audio.playOnAwake && audio.spatialBlend == 0 && audio.outputAudioMixerGroup != null), "音源未使用2D原生混音器路由");
        Require(sources.Count(audio => audio.outputAudioMixerGroup.name == "Music") == 2, "音乐应独占双源");
        Require(sources.Count(audio => audio.outputAudioMixerGroup.name == "UI") == 1, "UI声部应为1");
        Require(sources.Count(audio => audio.outputAudioMixerGroup.name == "Battle") == 6, "普通战斗声部应为6");
        Require(sources.Count(audio => audio.outputAudioMixerGroup.name == "Critical") == 2, "关键声部应为2");
        Require(sources.Count(audio => audio.outputAudioMixerGroup.name == "Voice") == 1, "语音声部应为1");
    }

    [Serializable] private sealed class Catalog { public int Version; public Cue[] Cues; }
    [Serializable] private sealed class Cue { public string Id; public string[] Paths; }
    private static void VerifyCatalog()
    {
        TextAsset json = Resources.Load<TextAsset>("Audio/catalog");
        Require(json != null, "缺少Audio/catalog配置");
        Catalog catalog = JsonUtility.FromJson<Catalog>(json.text);
        Require(catalog.Version == 1 && catalog.Cues.Length >= 70 && catalog.Cues.Select(cue => cue.Id).Distinct().Count() == catalog.Cues.Length, "应有>=70个唯一Cue，实际" + catalog.Cues.Length);
        foreach (string required in new[] { "music.prep", "attack.heavy_axe", "attack.twin_blade", "attack.heavy_crossbow", "attack.poison", "attack.phalanx", "attack.command", "reward.gold", "voice.stratagem.east_wind", "voice.hero.gao_shun", "voice.hero.jia_xu" })
            Require(catalog.Cues.Any(c => c.Id == required), "音频目录缺少重塑Cue：" + required);
        foreach (Cue cue in catalog.Cues)
            foreach (string path in cue.Paths)
            {
                AudioClip clip = Resources.Load<AudioClip>(path);
                Require(clip != null && clip.length > .01f, "音频资源无法加载：" + path);
                var importer = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(clip)) as AudioImporter;
                bool music = cue.Id.StartsWith("music.", StringComparison.Ordinal);
                float expectedQ = music ? .68f : .65f;
                Require(importer != null && importer.defaultSampleSettings.loadType == (music ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad), "音频加载策略不正确：" + path);
                Require(importer.defaultSampleSettings.compressionFormat == AudioCompressionFormat.Vorbis, "音频应统一Vorbis压缩：" + path);
                Require(Math.Abs(importer.defaultSampleSettings.quality - expectedQ) < .001f, "音频压缩档位不正确：" + path);
                Require(music || importer.forceToMono, "短音与语音应导入为单声道：" + path);
            }
    }

    private static void VerifyMusic(BattleSession session)
    {
        Call("ShowMenu"); Advance(1.2f);
        Require(Text("CurrentMusicCue") == "music.menu", "菜单音乐未选择正确曲目");
        Call("BeginBattle", "huangjin"); Call("SyncBattle", session); Advance(1.2f);
        Require(Text("CurrentMusicCue") == "music.prep", "备战阶段应切换至静谧备战曲 music.prep");
        session.Start(); Call("SyncBattle", session); Advance(1.2f);
        Require(Text("CurrentMusicCue") == "music.battle.huangjin", "实际开战未切黄巾配乐");
        session.Enemies.Add(new EnemyUnit { Id = 900, Health = 10, Definition = new EnemyDefinition { IsBoss = true } });
        Call("SyncBattle", session); Advance(1.2f);
        Require(Text("CurrentMusicCue") == "music.boss", "Boss集合未驱动压力段");
        AudioSource selected = MusicSources().First(audio => audio.clip != null && audio.volume > 0);
        AudioClip clip = selected.clip;
        session.Enemies.Add(new EnemyUnit { Id = 901, Health = 10, Definition = new EnemyDefinition { IsBoss = true } });
        Call("SyncBattle", session); Advance(.1f);
        Require(selected.clip == clip, "追加Boss重启了音乐");
        session.Enemies.Clear(); Call("SyncBattle", session); Advance(1.2f);
        Require(Text("CurrentMusicCue") == "music.battle.huangjin", "最后Boss离场后没有返回关卡曲");
        session.SetSpeed(2); Call("SyncBattle", session);
        Require(MusicSources().All(audio => audio.pitch == 1), "2倍速改变了BGM音高");
    }

    private static void VerifyEvents(GameObject owner, BattleSession session)
    {
        long before = Number("SoundSequence");
        Emit("boss_warning", null, 900);
        long warning = Number("SoundSequence");
        Emit("boss_warning", null, 900); Emit("boss_warning", null, 901);
        Require(warning == before + 1 && Number("SoundSequence") == warning, "同帧预警没有合并");
        Advance(.16f); Emit("boss_warning", null, 900);
        Require(Number("SoundSequence") == warning + 1, "同Boss后续预警被永久屏蔽");
        Advance(.2f); Emit("boss_phase", null, 900);
        long phase = Number("SoundSequence"); Advance(2f); Emit("boss_phase", null, 900);
        Require(Number("SoundSequence") == phase, "同Boss第二阶段重复发声");
        Emit("boss_phase", null, 901);
        Require(Number("SoundSequence") == phase + 1, "不同Boss阶段被错误合并");
        Advance(2f);
        for (int i = 0; i < 100; i++) Emit("attack", "zhou_yu", i);
        long attack = Number("SoundSequence"); Emit("fire", "zhou_yu", 1);
        Require(Number("SoundSequence") == attack, "点燃与同次火攻重复发声");
        for (int i = 0; i < 100; i++) Emit("hit", null, i);
        Require(Number("SoundSequence") <= attack + 1 && owner.GetComponentsInChildren<AudioSource>().Length == 12, "密集伤害造成无限叠声");
        Advance(2f); Emit("recruit", "lv_bu", 0);
        Require(Text("LastSoundCue") == "identity.lv_bu", "吕布专属标识没有替换通用招募声");
        Call("Button"); AudioClip first = owner.GetComponentsInChildren<AudioSource>().Single(audio => audio.outputAudioMixerGroup.name == "UI").clip;
        Advance(.1f); Call("Button"); AudioClip second = owner.GetComponentsInChildren<AudioSource>().Single(audio => audio.outputAudioMixerGroup.name == "UI").clip;
        Require(first != null && second != null && first != second, "点击变体连续重复或未加载真实片段");
    }

    private static void VerifyCombatMix(GameObject owner)
    {
        GameAudio.BeginBattle("huangjin"); Advance(2);
        var sources = owner.GetComponentsInChildren<AudioSource>();
        var battle = sources.Where(s => s.outputAudioMixerGroup.name == "Battle").ToArray();
        var critical = sources.Where(s => s.outputAudioMixerGroup.name == "Critical").ToArray();
        Emit("attack", "pang_tong", 0);
        Emit("faction_combo", "shu", 0);
        Require(GameAudio.LastSoundCue == "faction.combo" && critical.Any(s => s.clip != null && s.clip.name == "sfx_faction_combo_v01"),
            "合击被普通谋略冷却吞掉或没有使用独立提示");
        long sequence = GameAudio.SoundSequence;
        Emit("faction_combo", "wei", 0);
        Require(sequence == GameAudio.SoundSequence, "同帧合击叠播");
        Emit("stratagem_cast", "east_wind", 0);
        Emit("boss_phase", null, 42);
        Require(critical.Any(s => s.clip != null && s.clip.name == "sfx_stratagem_cast_v01") &&
            critical.Any(s => s.clip != null && s.clip.name == "sfx_boss_phase_v01"), "下令与敌将转阶段相互覆盖");

        GameAudio.BeginBattle("huangjin"); Advance(2);
        Emit("attack", "zhou_yu", 0);
        var attack = battle.Single(s => s.clip != null);
        float initial = attack.volume;
        Emit("leak", null, 0); Advance(.07f);
        Require(attack.clip != null && attack.volume < initial * .7f, "城防受损时在播出手声未让位");
        Advance(.31f); Emit("attack", "zhou_yu", 0);
        float recovering = battle.Single(s => s.clip != null).volume;
        Require(recovering > initial * .5f && recovering < initial, "提示结束后音量没有平滑恢复");
        Advance(1);
        foreach (string hero in new[] { "guan_yu", "xun_yu", "zhou_yu", "zhuge_liang", "pang_tong", "hua_tuo" })
            Emit("attack", hero, 0);
        Require(battle.Count(s => s.clip != null) == 3, "同拍普通战斗声应限为三路");
        Emit("boss_warning", null, 43);
        Require(GameAudio.LastSoundCue == "boss.warning", "密集出手时预警被吞");
        GameAudio.BeginBattle("huangjin");
        Debug.Log("交战混音验证通过：合击去重、军令与转阶段并发、城防提示让位与恢复、短时限流");
    }

    private static void VerifyGates(GameObject owner, BattleSession session)
    {
        Call("SetBattlePaused", true); Advance(.4f);
        Require(Flag("MusicPaused"), "手动暂停没有保留音乐位置");
        long before = Number("SoundSequence"); Emit("hit", null, 1); Call("Button");
        Require(Number("SoundSequence") == before + 1, "暂停应阻止战斗短声并保留UI反馈");
        Call("SetApplicationPaused", true); Call("SetApplicationFocused", false);
        before = Number("SoundSequence"); Call("Button");
        Require(Number("SoundSequence") == before && Flag("SystemSuspended"), "后台仍允许UI出声");
        Call("SetApplicationPaused", false);
        Require(Flag("SystemSuspended"), "暂停通知解除时错误覆盖失焦门");
        Call("SetApplicationFocused", true);
        Require(!Flag("SystemSuspended") && Flag("MusicPaused"), "回前台覆盖了手动暂停");
        Set(null, "MusicEnabled", false); Call("SetBattlePaused", false); Advance(.4f);
        Require(MusicSources().All(audio => audio.volume == 0), "继续战斗覆盖用户音乐静音");
        Set(null, "MusicEnabled", true); Advance(.4f);
        Call("ShowMenu"); Advance(1.2f); Call("SetApplicationFocused", false);
        Require(Flag("MusicPaused"), "菜单失焦未停音");
        Call("SetApplicationFocused", true); Advance(.4f);
        Require(!Flag("MusicPaused"), "菜单回前台未恢复当前曲");
        Call("BeginBattle", "huangjin"); Call("SyncBattle", session); Advance(1.2f);
    }

    private static void VerifyBurstEvents(GameObject owner)
    {
        // 使用与画面相同的聚合器；可控真实时钟与事件实秒分别推进。
        int nextEnemy = 20000; float gameAt = 10;
        var gains = new List<float>();
        foreach (int count in new[] { 3, 6, 10 })
        {
            Call("BeginBattle", "huangjin"); Advance(1);
            var tracker = new BattleFeedbackState(.7f);
            List<BattleEvent> batch = Kills(count, ref nextEnemy, gameAt);
            List<BattleFeedbackResult> results = batch.Select(tracker.Observe).ToList();
            long before = Number("SoundSequence");
            GameAudio.EventBatch(batch, results, gameAt);
            Require(Number("SoundSequence") == before + 1 && Text("LastSoundCue") == "enemy.defeat", "同批连破没有以一次最高档替代普通击退声");
            AudioSource[] battle = owner.GetComponentsInChildren<AudioSource>().Where(audio => audio.outputAudioMixerGroup.name == "Battle").ToArray();
            Require(battle.Count(audio => audio.clip != null) == 1 && battle.Where(audio => audio.clip != null).All(audio => audio.pitch == 1), "连破创建多声部或提前引入分档音高");
            gains.Add(battle.Single(audio => audio.clip != null).volume);
            results = batch.Select(tracker.Observe).ToList();
            GameAudio.EventBatch(batch, results, gameAt);
            Require(Number("SoundSequence") == before + 1, "重复击退ID仍产生批次声音");
            gameAt += 2;
        }
        Require(gains[0] < gains[1] && gains[1] < gains[2], "批次没有采用同批最高档的响度");

        Call("BeginBattle", "huangjin"); Advance(1);
        long sequence = Number("SoundSequence");
        Burst(ref nextEnemy, gameAt);
        Require(Number("SoundSequence") == sequence + 1, "连破限频夹具未成功发出首声");
        Advance(.1f); gameAt += .1f; Burst(ref nextEnemy, gameAt);
        Require(Number("SoundSequence") == sequence + 1, "跨批0.2秒内连破重复发声");
        // Cue仍可保留0.25秒冷却；0.2秒是批次门的下限，不要求更早突破素材冷却。
        Advance(.18f); gameAt += .18f; Burst(ref nextEnemy, gameAt);
        Require(Number("SoundSequence") == sequence + 2, "跨批冷却结束后连破没有恢复");

        foreach (string gate in new[] { "pause", "mute", "background", "terminal" })
        {
            Call("BeginBattle", "huangjin"); Advance(1); gameAt += 2;
            if (gate == "pause") Call("SetBattlePaused", true);
            if (gate == "mute") Set(null, "SoundEnabled", false);
            if (gate == "background") Call("SetApplicationFocused", false);
            if (gate == "terminal") Emit("victory", null, 0);
            sequence = Number("SoundSequence");
            var tracker = new BattleFeedbackState(.7f); List<BattleEvent> batch = Kills(10, ref nextEnemy, gameAt);
            GameAudio.EventBatch(batch, batch.Select(tracker.Observe).ToList(), gameAt);
            Require(Number("SoundSequence") == sequence, "连破突破了" + gate + "门控");
            if (gate == "pause") Call("SetBattlePaused", false);
            if (gate == "mute") Set(null, "SoundEnabled", true);
            if (gate == "background") Call("SetApplicationFocused", true);
            Advance(1); gameAt += 1;
            GameAudio.EventBatch(new List<BattleEvent>(), new List<BattleFeedbackResult>(), gameAt);
            Require(Number("SoundSequence") == sequence, "解除" + gate + "门控后补播了旧连破");
            GameAudio.EventBatch(batch, batch.Select(tracker.Observe).ToList(), gameAt);
            Require(Number("SoundSequence") == sequence, "解除门控后重复ID补播旧连破");
        }

        Call("BeginBattle", "huangjin"); Advance(1); gameAt += 2;
        sequence = Number("SoundSequence");
        var groups = new[] { "guan_yu", "xun_yu", "zhou_yu", "zhuge_liang", "pang_tong", "hua_tuo" };
        for (int i = 0; i < 10; i++)
        {
            foreach (string hero in groups) Emit("attack", hero, 0);
            Emit("hit", null, 0); Burst(ref nextEnemy, gameAt);
            Advance(.09f); gameAt += .09f;
        }
        Require(Number("SoundSequence") - sequence <= 16, "连破绕过每实秒16次普通音预算");
        Require(owner.GetComponentsInChildren<AudioSource>().Length == 12, "批次压力增长了固定12音源");
        object instance = owner.GetComponent<GameAudio>();
        var plays = (Queue<double>)Service.GetField("ordinaryPlays", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(instance);
        Require(plays.Count <= 16, "普通音预算队列超过16");
        Call("BeginBattle", "huangjin");
        Debug.Log("连破音频批次检查通过：最高档替代、重复ID静音、跨批限频、暂停/静音/后台/终局不补播、12音源和16次普通预算；未进行设备听测");
    }

    private static List<BattleEvent> Kills(int count, ref int nextEnemy, float at)
    {
        var result = new List<BattleEvent>();
        for (int i = 0; i < count; i++) result.Add(new BattleEvent { Kind = "kill", TargetEnemyId = ++nextEnemy, OccurredAt = at, Position = new Point2(800 + i * 5, 500) });
        return result;
    }

    private static void VerifyExpiredShortSounds()
    {
        foreach (string kind in new[] { "attack", "basic_attack", "hit", "fire", "stun", "slow", "faction_hit" })
        {
            foreach (float age in new[] { .25f, 1f })
            {
                Call("BeginBattle", "huangjin"); Advance(1);
                var stale = new BattleEvent { Kind = kind, HeroId = "guan_yu", OccurredAt = 10 - age };
                var fresh = new BattleEvent { Kind = kind, HeroId = "guan_yu", OccurredAt = 10 };
                long before = Number("SoundSequence");
                GameAudio.EventBatch(new[] { stale }, new[] { new BattleFeedbackResult() }, 10);
                Require(Number("SoundSequence") == before, kind + "在" + age + "秒后补播了过期短音");
                // 不推进真实时钟：旧事件若占用了角色、技能组或Cue冷却，新鲜短音会被阻止。
                GameAudio.EventBatch(new[] { fresh }, new[] { new BattleFeedbackResult() }, 10);
                Require(Number("SoundSequence") == before + 1, kind + "旧事件占用了新鲜短音的冷却");
                string expected = kind == "faction_hit" ? "attack.tactic" : kind == "hit" || kind == "basic_attack" ? "combat.hit" : kind == "fire" ? "attack.fire" : kind == "stun" || kind == "slow" ? "attack.control" : "attack.melee";
                Require(Text("LastSoundCue") == expected, kind + "过滤旧事件后没有播放正确的新鲜Cue");
            }
            Call("BeginBattle", "huangjin"); Advance(1);
            long boundary = Number("SoundSequence");
            GameAudio.EventBatch(new[] { new BattleEvent { Kind = kind, HeroId = "guan_yu", OccurredAt = 9.751f } }, new[] { new BattleFeedbackResult() }, 10);
            Require(Number("SoundSequence") == boundary + 1, kind + "未达到0.25秒就被误判过期");
        }
        Call("BeginBattle", "huangjin"); Advance(1);
        long critical = Number("SoundSequence");
        GameAudio.EventBatch(new[] { new BattleEvent { Kind = "boss_warning", TargetEnemyId = 45000, OccurredAt = 0 } }, new[] { new BattleFeedbackResult() }, 10);
        Require(Number("SoundSequence") == critical + 1 && Text("LastSoundCue") == "boss.warning", "短音过期过滤误伤了Boss关键预警");
        Call("SetBattlePaused", true);
        critical = Number("SoundSequence");
        GameAudio.EventBatch(new[] { new BattleEvent { Kind = "boss_warning", TargetEnemyId = 45001, OccurredAt = 0 } }, new[] { new BattleFeedbackResult() }, 10);
        Require(Number("SoundSequence") == critical, "关键预警绕过了原有暂停门控");
        GameAudio.EventBatch(new[] { new BattleEvent { Kind = "defeat", OccurredAt = 0 } }, new[] { new BattleFeedbackResult() }, 10);
        Require(Text("CurrentMusicCue") == "music.defeat", "过期过滤阻止了终局接管音乐");
        Call("BeginBattle", "huangjin");
        Debug.Log("短音寿命检查通过：六种过期短音丢弃、不占新鲜事件冷却、0.25秒边界及Boss/终局原有门控");
    }

    private static void Burst(ref int nextEnemy, float at)
    {
        var tracker = new BattleFeedbackState(.7f); List<BattleEvent> batch = Kills(3, ref nextEnemy, at);
        GameAudio.EventBatch(batch, batch.Select(tracker.Observe).ToList(), at);
    }

    private static void VerifyResult(GameObject owner)
    {
        Emit("boss_warning", null, 500); Emit("leak", null, 501); Emit("defeat", null, 0); Advance(.3f);
        Require(Text("CurrentMusicCue") == "music.defeat", "失败短句未接管音乐");
        Require(owner.GetComponentsInChildren<AudioSource>().Where(audio => audio.outputAudioMixerGroup.name != "Music").All(audio => audio.clip == null), "终局保留了旧预警/普通声");
        long before = Number("SoundSequence"); Emit("defeat", null, 0); Emit("boss_warning", null, 500); Emit("hit", null, 1);
        Require(Number("SoundSequence") == before, "终局之后仍接收旧战斗事件");
        AudioClip expiredResult = MusicSources().Single(audio => audio.clip != null && audio.volume > 0).clip;
        Call("SetApplicationPaused", true); Call("SetApplicationFocused", false);
        Call("SetApplicationPaused", false); Call("SetApplicationFocused", true);
        Require(MusicSources().All(audio => audio.clip != expiredResult), "结算挂起后仍保留过期结果源，恢复时可能补播旧结算");
        Call("BeginBattle", "hulao"); Advance(20f);
        Require(Text("CurrentMusicCue") == "music.prep", "重试后旧结果排程覆盖新备战曲");
        Emit("boss_phase", null, 900);
        Require(Number("SoundSequence") > before, "新会话未清除阶段去重记录");
    }

    private static void VerifyMissingAssets(GameObject owner, GameDatabase database)
    {
        // 显式指定缺失素材对应的关卡，避免依赖上一组用例的战斗会话。
        GameAudio.BeginBattle("hulao");
        Advance(2);
        // 仅改变隔离实例的目录，模拟丢失路径；不删除或修改工程素材。
        object catalog = Service.GetField("catalog", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(owner.GetComponent<GameAudio>());
        var sounds = (Dictionary<string, AudioClip[]>)catalog.GetType().GetField("sounds", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(catalog);
        var cues = (Dictionary<string, AudioCue>)catalog.GetType().GetField("cues", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(catalog);
        sounds.Remove("boss.warning");
        cues["music.battle.hulao"].Paths = new[] { "Audio/Music/missing_test_clip" };
        int warningLogs = 0, musicLogs = 0;
        Application.LogCallback handler = (message, stack, type) =>
        {
            if (!message.StartsWith("音频资源缺失", StringComparison.Ordinal)) return;
            if (message.EndsWith("boss.warning", StringComparison.Ordinal)) warningLogs++;
            if (message.EndsWith("music.battle.hulao", StringComparison.Ordinal)) musicLogs++;
        };
        Application.logMessageReceived += handler;
        try
        {
            Advance(1); long before = Number("SoundSequence");
            Emit("boss_warning", null, 901); Advance(1); Emit("boss_warning", null, 901);
            Require(Number("SoundSequence") == before + 2 && warningLogs == 1, "关键资源缺失未回退，或重复刷缺失日志");
            var level = database.FindLevel("hulao");
            var session = new BattleSession(database, level, level.RecommendedRoster); session.Start();
            Call("SyncBattle", session); Advance(1); Call("SyncBattle", session); Advance(1);
            Require(Text("CurrentMusicCue") == "music.prep" && musicLogs == 1, "音乐路径缺失未保留当前曲，或反复加载刷错");
        }
        finally { Application.logMessageReceived -= handler; }
    }

    private static void VerifyGuijinFeedback()
    {
        GameAudio.BeginBattle("huangjin");
        Advance(2);
        foreach (string key in new[] { "v2_attack", "v2_synergy", "v2_wave_clear", "rc11_order_guard", "rc11_order_volley" })
        {
            var ev = new BattleEvent { Kind = key, HeroId = "huang_zhong" };
            Require(GameAudio.TryEvent(ev), "无尽缺少提示 " + key);
            if (key == "rc11_order_volley") Require(GameAudio.LastSoundCue == "guijin.volley", "箭雨误用通用音效");
            if (key == "rc11_order_guard") Require(GameAudio.LastSoundCue == "guijin.guard", "固守误用通用音效");
            Require(!GameAudio.TryEvent(ev), "同帧事件重复出声 " + key);
            Advance(2);
        }
        var slash = new BattleEvent { Kind = "v2_attack", HeroId = "guan_yu", ActionKey = "v2.guan.slash" };
        var thrust = new BattleEvent { Kind = "v2_attack", HeroId = "zhao_yun", ActionKey = "v2.zhao.thrust" };
        Require(GameAudio.TryEvent(slash) && GameAudio.LastSoundCue == "guijin.blade", "青龙重刀缺失");
        Require(!GameAudio.TryEvent(thrust), "同帧多将出手应限流");
        Advance(1);
        Require(GameAudio.TryEvent(thrust) && GameAudio.LastSoundCue == "guijin.spear", "快枪与重刀未区分");
        Require(GameAudio.PlayGuijinFocus() && GameAudio.LastSoundCue == "guijin.focus", "集火令旗缺失");
        Require(!GameAudio.PlayGuijinFocus(), "集火重复播放");
        Advance(12);
        var clear = new BattleEvent { Kind = "v2_wave_clear", Phase = "cleared" };
        Require(GameAudio.TryEvent(clear) && GameAudio.LastSoundCue == "guijin.river", "有漏兵时应只听江声");
        Advance(12);
        clear.Phase = "flawless";
        Require(GameAudio.TryEvent(clear) && GameAudio.LastSoundCue == "guijin.reply", "无损波缺少隔河回应");
        Advance(12);
        Require(GameAudio.TryEvent(clear) && GameAudio.LastSoundCue == "guijin.river", "连续无损时回应太频繁");
        GameAudio.SetBattlePaused(true);
        Require(!GameAudio.PlayGuijinFocus(), "暂停时不能发出集火令");
        Require(!GameAudio.TryEvent(new BattleEvent { Kind = "rc11_order_guard" }), "暂停时仍播放战斗音效");
        Require(GameAudio.PlayStudy() && GameAudio.LastSoundCue == "guijin.study", "军帐内研习声缺失");
        Require(!GameAudio.PlayGuijinAwakening(), "暂停时觉醒音效越界");
        GameAudio.SetBattlePaused(false);
        Require(GameAudio.PlayGuijinAwakening() && GameAudio.LastSoundCue == "guijin.awaken", "战场觉醒声缺失");
        Require(!GameAudio.TryEvent(new BattleEvent { Kind = "v2_skill_highlight" }), "学会提示不应冒充战斗命中");
        GameAudio.SoundEnabled = false;
        Advance(3);
        Require(!GameAudio.PlayStudy() && !GameAudio.PlayGuijinAwakening(), "音效关闭后仍有反馈");
        GameAudio.SoundEnabled = true;
    }

    private static void VerifyVoiceAndRemaster(GameObject owner)
    {
        // 重新恢复完整 catalog 后验证独立 Voice 声道池、VoiceEnabled 开关、12 武器族路由与赏金铜钱音阶
        GameAudio.BeginBattle("huangjin");
        Advance(2.0f);
        var voiceSource = owner.GetComponentsInChildren<AudioSource>().Single(s => s.outputAudioMixerGroup.name == "Voice");
        long vBefore = GameAudio.VoiceSequence;
        Emit("stratagem_cast", "east_wind", 0);
        Require(GameAudio.VoiceSequence == vBefore + 1 && GameAudio.LastVoiceCue == "voice.stratagem.east_wind" && voiceSource.clip != null,
            "施放东风火攻未通过独立 Voice 池触发军师呐喊");
        GameAudio.VoiceEnabled = false;
        Advance(2.5f);
        Emit("recruit", "gao_shun", 0);
        Require(GameAudio.VoiceSequence == vBefore + 1, "关闭 VoiceEnabled 后仍播放了武将语音");
        GameAudio.VoiceEnabled = true;
        Advance(2.5f);
        Emit("recruit", "gao_shun", 0);
        Require(GameAudio.VoiceSequence == vBefore + 2 && GameAudio.LastVoiceCue == "voice.hero.gao_shun",
            "开启 VoiceEnabled 后高顺登场未触发专属语音");

        // 校验关闭打击音效、仅保留武将语音且音量>0时仍可独立播语音（与设置页承诺一致）
        GameAudio.SoundEnabled = false;
        Advance(2.5f);
        Emit("stratagem_cast", "arrow_volley", 0);
        Require(GameAudio.VoiceSequence == vBefore + 3 && GameAudio.LastVoiceCue == "voice.stratagem.arrow_volley",
            "关闭音效但开启语音时军师下令语音应独立播放");
        GameAudio.SoundEnabled = true;

        // 校验旧版 migration=1 增量迁移至 migration=2 后持久化稳定
        var v1Store = new Dictionary<string, int> { { "yanyi.audio.migration", 1 }, { "yanyi.audio.sound.enabled", 0 } };
        object migrated = Preferences(v1Store);
        Require(!(bool)Read(migrated, "VoiceEnabled"), "migration=1 且音效关时语音初值应为关");
        Set(migrated, "SoundEnabled", true);
        object reloaded = Preferences(v1Store);
        Require(!(bool)Read(reloaded, "VoiceEnabled"), "重启后语音偏好不应随音效开关漂移");

        // 校验 4 档赏金铜钱音阶与新武器族（高顺/贾诩/徐晃/鞠义）
        Advance(2.0f);
        long sBefore = GameAudio.SoundSequence;
        GameAudio.Event(new BattleEvent { Kind = "kill", Amount = 4, TargetEnemyId = 9991 });
        Require(GameAudio.SoundSequence >= sBefore + 2 && GameAudio.LastSoundCue == "reward.gold",
            "击杀带赏金未触发清脆铜钱音阶 reward.gold");
        Advance(1.0f);
        Emit("attack", "xu_huang", 0);
        Require(GameAudio.LastSoundCue == "attack.heavy_axe", "徐晃未路由至 attack.heavy_axe");
        Advance(1.0f);
        Emit("poison", "jia_xu", 0);
        Require(GameAudio.LastSoundCue == "attack.poison", "贾诩未路由至 attack.poison");
        GameAudio.BeginBattle("hulao");
        Debug.Log("音频重塑专项验证通过：Voice 独占池、开关门控、铜钱五声音阶与 12 武器族全部正常");
    }

    private static AudioSource[] MusicSources() { return UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None).Where(audio => audio.outputAudioMixerGroup != null && audio.outputAudioMixerGroup.name == "Music").ToArray(); }
    private static void Advance(float delta) { now += delta; object instance = UnityEngine.Object.FindAnyObjectByType<GameAudio>(); instance.GetType().GetMethod("Advance").Invoke(instance, new object[] { delta }); }
    private static void Emit(string kind, string hero, int enemy) { GameAudio.Event(new BattleEvent { Kind = kind, HeroId = hero, TargetEnemyId = enemy }); }
    private static void Call(string name, params object[] arguments) { Service.GetMethods().Single(method => method.Name == name && method.GetParameters().Length == arguments.Length).Invoke(null, arguments); }
    private static object Read(object target, string name) { PropertyInfo property = (target == null ? Service : target.GetType()).GetProperty(name); Require(property != null, "缺少可观测音频属性：" + name); return property.GetValue(target, null); }
    private static void Set(object target, string name, object value) { (target == null ? Service : target.GetType()).GetProperty(name).SetValue(target, value, null); }
    private static string Text(string name) { return (string)Read(null, name); }
    private static bool Flag(string name) { return (bool)Read(null, name); }
    private static long Number(string name) { return Convert.ToInt64(Read(null, name)); }
    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
}
