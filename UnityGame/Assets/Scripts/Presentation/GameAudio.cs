using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    // 表现层统一音频入口；只观察会话，不消费或修改战斗规则。
    public sealed class GameAudio : MonoBehaviour
    {
        private static GameAudio instance;
        private static AudioPreferences preferences;
        private AudioCatalog catalog;
        private AudioMusicPlayer music;
        private AudioVoicePool ui, ordinary, critical, voice;
        private Func<double> clock;
        private readonly Dictionary<string, double> cooldowns = new Dictionary<string, double>();
        private readonly HashSet<int> phases = new HashSet<int>();
        private readonly HashSet<int> waves = new HashSet<int>();
        private readonly Queue<double> ordinaryPlays = new Queue<double>();
        private readonly Dictionary<string, int> representativeSequences = new Dictionary<string, int>();
        private static readonly string[] BurstCues = { "burst.5", "burst.15", "burst.30", "burst.50" };
        private BattleSession session;
        private string levelId = "huangjin";
        private bool battleOpen, battlePaused, applicationPaused, applicationUnfocused, terminal, reliefAudio;
        private float musicIntensity = 1, currentIntensity = 1, duck = 1;
        private double duckUntil, resultEndsAt = -1, lastGoldAt = -10, lastUltVoiceAt = -999;
        private double bossWarningActiveUntil = -1;
        private long soundSequence, voiceSequence;
        private string lastSoundCue, lastVoiceCue;
        private float lastBurstAt = -1;
        private double lastComboCueAt = -999;
        private int goldStepIndex;
        private bool probePlayed;

        private static AudioPreferences Settings
        {
            get
            {
                if (preferences == null) preferences = new AudioPreferences(PlayerPrefs.GetInt, PlayerPrefs.SetInt, PlayerPrefs.Save);
                return preferences;
            }
        }
        public static bool MusicEnabled { get { return Settings.MusicEnabled; } set { Settings.MusicEnabled = value; } }
        public static bool SoundEnabled { get { return Settings.SoundEnabled; } set { Settings.SoundEnabled = value; } }
        public static bool VoiceEnabled { get { return Settings.VoiceEnabled; } set { Settings.VoiceEnabled = value; } }
        public static float MusicVolume { get { return Settings.MusicVolume; } set { Settings.MusicVolume = value; } }
        public static float SoundVolume { get { return Settings.SoundVolume; } set { Settings.SoundVolume = value; } }
        public static string CurrentMusicCue { get { return instance == null ? null : instance.music.CueId; } }
        public static string LastSoundCue { get { return instance == null ? null : instance.lastSoundCue; } }
        public static long SoundSequence { get { return instance == null ? 0 : instance.soundSequence; } }
        public static string LastVoiceCue { get { return instance == null ? null : instance.lastVoiceCue; } }
        public static long VoiceSequence { get { return instance == null ? 0 : instance.voiceSequence; } }
        public static bool MusicPaused { get { return instance != null && instance.music.IsPaused; } }
        public static bool SystemSuspended { get { return instance != null && (instance.applicationPaused || instance.applicationUnfocused); } }

        public static bool Enabled
        {
            get { return MusicEnabled && SoundEnabled; }
            set { MusicEnabled = value; SoundEnabled = value; }
        }

        public static void Initialize(GameObject parent)
        { Initialize(parent, Settings, () => Time.realtimeSinceStartupAsDouble); }

        public static void Initialize(GameObject parent, AudioPreferences settings)
        { Initialize(parent, settings, () => Time.realtimeSinceStartupAsDouble); }

        public static void Initialize(GameObject parent, AudioPreferences settings, Func<double> realTime)
        {
            if (instance != null) return;
            if (parent == null || settings == null || realTime == null) throw new ArgumentNullException("音频初始化参数不能为空");
            preferences = settings;
            instance = parent.AddComponent<GameAudio>();
            instance.clock = realTime;
            instance.catalog = new AudioCatalog();
            AudioMixer mixer = Resources.Load<AudioMixer>("Audio/GameMixer");
            instance.music = new AudioMusicPlayer(parent.transform, Group(mixer, "Music"), instance.catalog);
            instance.ui = new AudioVoicePool(parent.transform, "界面音", 1, Group(mixer, "UI"));
            instance.ordinary = new AudioVoicePool(parent.transform, "战斗音", 6, Group(mixer, "Battle"));
            instance.critical = new AudioVoicePool(parent.transform, "关键提示", 2, Group(mixer, "Critical"));
            instance.voice = new AudioVoicePool(parent.transform, "武将语音", 1, Group(mixer, "Voice") ?? Group(mixer, "Critical"));
            if (UnityEngine.Object.FindAnyObjectByType<AudioListener>() == null) parent.AddComponent<AudioListener>();
            preferences.Changed += instance.ApplyPreferences;
            instance.ApplyPreferences();
        }

        private static AudioMixerGroup Group(AudioMixer mixer, string name)
        {
            if (mixer == null) return null;
            foreach (AudioMixerGroup group in mixer.FindMatchingGroups(name)) if (group.name == name) return group;
            return null;
        }

        public static void ShowMenu()
        {
            if (instance == null) return;
            instance.ResetSession(false); instance.musicIntensity = 1;
            instance.music.Request("music.menu", 1); instance.ApplyMusicGate();
        }

        public static void BeginBattle() { BeginBattle("huangjin"); }
        public static void BeginBattle(string id)
        {
            if (instance == null) return;
            instance.ResetSession(true); instance.levelId = string.IsNullOrEmpty(id) ? "huangjin" : id;
            instance.musicIntensity = .78f;
            string prepCue = !string.IsNullOrEmpty(instance.catalog.MusicPath("music.prep")) ? "music.prep" : "music.menu";
            instance.music.Request(prepCue, 1); instance.ApplyMusicGate();
        }

        private void ResetSession(bool open)
        {
            battleOpen = open; battlePaused = terminal = reliefAudio = false; session = null;
            resultEndsAt = -1; duckUntil = 0; duck = 1; lastGoldAt = -10; goldStepIndex = 0;
            lastBurstAt = -1; lastComboCueAt = -999;
            cooldowns.Clear(); phases.Clear(); waves.Clear(); ordinaryPlays.Clear(); representativeSequences.Clear();
            StopBattleSounds();
        }

        public static void SyncBattle(BattleSession current) { SyncBattle(current, false); }
        public static void SyncBattle(BattleSession current, bool forcePaused)
        {
            if (instance == null || !instance.battleOpen || current == null) return;
            if (instance.session != null && instance.session != current) return;
            instance.session = current;
            instance.reliefAudio = current.StratagemEnabled;
            if (current.State == BattleState.Victory || current.State == BattleState.Defeat)
            { instance.Finish(current.State == BattleState.Victory); return; }
            SetBattlePaused(forcePaused || current.State == BattleState.Paused);
            if (instance.terminal) return;
            bool preparing = current.State == BattleState.Preparation;
            bool boss = current.Enemies.Exists(enemy => enemy.Health > 0 && enemy.Definition != null && enemy.Definition.IsBoss);
            instance.musicIntensity = preparing ? .78f : (!current.IsWaveActive && !boss) ? .75f : 1;
            string prepCue = !string.IsNullOrEmpty(instance.catalog.MusicPath("music.prep")) ? "music.prep" : "music.menu";
            instance.music.Request(preparing ? prepCue : boss ? "music.boss" : "music.battle." + instance.levelId, 1);
        }

        // 博望 PvP 专用 4 态动态配乐同步（备战 -> 夜战交锋 -> 敌将压阵 -> 终局胜负），零改动战役与无尽音频链。
        public static void SyncPvpMusic(bool preparing, bool bossActive, bool terminal, bool won)
        {
            if (instance == null) return;
            if (!instance.battleOpen)
            {
                BeginBattle("chibi");
            }
            if (terminal)
            {
                instance.Finish(won);
                return;
            }
            if (instance.terminal) return;
            instance.battlePaused = false;
            instance.musicIntensity = preparing ? .78f : bossActive ? 1f : .94f;
            string prepCue = !string.IsNullOrEmpty(instance.catalog.MusicPath("music.prep")) ? "music.prep" : "music.menu";
            string battleCue = !string.IsNullOrEmpty(instance.catalog.MusicPath("music.battle.chibi"))
                ? "music.battle.chibi"
                : "music.battle.huangjin";
            instance.music.Request(preparing ? prepCue : bossActive ? "music.boss" : battleCue, 1);
            instance.ApplyMusicGate();
        }

        // 博望 PvP 专用事件短音入口，复用既有声道池、冷却、音量与后台挂起门控。
        public static bool PlayPvpCue(string cueId, bool critical = false, float cooldownSeconds = 0.12f, float gain = 0.9f)
        {
            if (instance == null || string.IsNullOrEmpty(cueId)) return false;
            if (!instance.battleOpen && critical)
            {
                return instance.Play(cueId, instance.ui, false, cooldownSeconds, false, gain);
            }
            return instance.Play(cueId, critical ? instance.critical : instance.ordinary, true, cooldownSeconds, !critical, gain);
        }

        public static void SetBattlePaused(bool paused)
        {
            if (instance == null) return;
            instance.battlePaused = paused;
            if (paused) instance.StopBattleSounds();
            instance.ApplyMusicGate();
        }

        public static void SetApplicationPaused(bool paused)
        { if (instance == null) return; instance.applicationPaused = paused; instance.ApplySystemGate(); }
        public static void SetApplicationFocused(bool focused)
        { if (instance == null) return; instance.applicationUnfocused = !focused; instance.ApplySystemGate(); }

        private void ApplySystemGate()
        {
            if (SystemSuspended)
            {
                ui.Stop(); StopBattleSounds();
                // 离开前台后丢弃过期结果短句；返回页面时只恢复菜单音乐。
                if (terminal) { resultEndsAt = -1; musicIntensity = .5f; music.DiscardResult(); music.Request("music.menu", .25f); }
            }
            ApplyMusicGate();
        }
        private void ApplyMusicGate()
        { music.SetPaused(SystemSuspended || battlePaused || !MusicEnabled || MusicVolume <= 0, SystemSuspended || !MusicEnabled || MusicVolume <= 0); }
        private void ApplyPreferences()
        {
            if (SoundVolume <= 0) { ui.Stop(); StopBattleSounds(); }
            else
            {
                if (!SoundEnabled) { ui.Stop(); ordinary.Stop(); critical.Stop(); }
                if (!VoiceEnabled && voice != null) voice.Stop();
            }
            ApplyMusicGate();
        }
        private void StopBattleSounds() { ordinary.Stop(); critical.Stop(); if (voice != null) voice.Stop(); }

        public static void Button() { if (instance != null) instance.Play("ui.click", instance.ui, false, .04, false); }
        public static void Reject() { if (instance != null) instance.Play("ui.reject", instance.ui, false, .08, false); }
        public static void PlayAwaken()
        {
            if (instance == null || SystemSuspended || !SoundEnabled || SoundVolume <= 0) return;
            instance.Play("action.upgrade", instance.critical, true, .06, false);
        }
        // 研习在暂停的军帐内完成，觉醒声只在回到战场后播放。
        public static bool PlayStudy()
        {
            return instance != null && instance.Play("guijin.study", instance.ui, false, .1, true);
        }

        public static bool PlayGuijinFocus()
        {
            return instance != null && instance.battleOpen && instance.Play("guijin.focus", instance.critical, true, .25, false);
        }

        public static bool PlayGuijinAwakening()
        {
            return instance != null && instance.battleOpen && instance.Play("guijin.awaken", instance.critical, true, .42, false);
        }

        public static bool HasHeroVoice(string heroId)
        {
            string cue = "voice.hero." + heroId;
            return instance != null && !string.IsNullOrEmpty(heroId) && instance.catalog != null && instance.catalog.HasSound(cue) && !instance.catalog.Cue(cue).PendingVoice;
        }
        public static bool PlayHeroVoicePreview(string heroId)
        {
            if (instance == null || string.IsNullOrEmpty(heroId)) return false;
            return instance.PlayVoice("voice.hero." + heroId, instance.clock(), .35, true);
        }

        // V2 暴击/斩杀低频重音层；缺失专用资源时自动以低音调重击音效回退。
        public static bool PlayV2CritHit(bool heavy)
        {
            if (instance == null || SystemSuspended || instance.battlePaused || instance.terminal || !SoundEnabled || SoundVolume <= 0) return false;
            string cue = instance.catalog.HasSound("sfx.v2.crit") ? "sfx.v2.crit" : "attack.heavy_axe";
            float pitch = heavy ? 0.84f : 0.96f + UnityEngine.Random.Range(-0.04f, 0.04f);
            return instance.Play(cue, instance.critical, true, heavy ? 0.09 : 0.14, false, heavy ? 1.0f : 0.78f, pitch);
        }

        // V2 抽卡出珍贵金/绝世红清脆开箱爆音；在研习弹窗内允许播放（忽略战斗暂停门控）。
        public static bool PlayV2CardOpen(EndlessV2Quality q)
        {
            if (instance == null || SystemSuspended || !SoundEnabled || SoundVolume <= 0) return false;
            if (q != EndlessV2Quality.Precious && q != EndlessV2Quality.Mythic) return false;
            string want = q == EndlessV2Quality.Mythic ? "sfx.v2.card.red" : "sfx.v2.card.gold";
            string cue = instance.catalog.HasSound(want) ? want : "action.upgrade";
            return instance.Play(cue, instance.ui, false, 0.08, false, 1.0f, q == EndlessV2Quality.Mythic ? 1.0f : 1.0f);
        }

        // V2 单通道语音优先级门控：觉醒变身(95) > 敌将警告(90) > 绝世/大招喊招(84)，全局大招冷却 4.5s；无配音文件时诚实回退兵器重音。
        public static bool PlayHeroUltVoice(string heroId, int priority = 84, bool bypassCooldown = false)
        {
            if (instance == null || string.IsNullOrEmpty(heroId)) return false;
            if (SystemSuspended || instance.battlePaused || instance.terminal || SoundVolume <= 0) return false;
            double now = instance.clock();
            if (priority < 95 && now < instance.bossWarningActiveUntil) return false;
            if (!bypassCooldown && priority < 95 && now - instance.lastUltVoiceAt < 4.5) return false;
            if (instance.voice != null && instance.voice.ActiveHighestPriority(now) > priority) return false;

            string ultCue = "voice.ult." + heroId;
            string introCue = "voice.hero." + heroId;
            bool playedVoice = false;
            if (VoiceEnabled && instance.catalog.HasSound(ultCue) && !instance.catalog.Cue(ultCue).PendingVoice)
                playedVoice = instance.PlayVoiceWithPriority(ultCue, priority, now, 0.35, true);
            else if (VoiceEnabled && instance.catalog.HasSound(introCue) && !instance.catalog.Cue(introCue).PendingVoice)
                playedVoice = instance.PlayVoiceWithPriority(introCue, priority, now, 0.35, true);

            if (playedVoice)
            {
                instance.lastUltVoiceAt = now;
                return true;
            }
            // 安全诚实降级：未录制语音 WAV 时回退至对应兵器重音，不抛错、不静音冒充配音。
            if (SoundEnabled)
            {
                string skillCue = "skill." + heroId;
                if (!instance.catalog.HasSound(skillCue))
                {
                    string grp = AttackGroup(heroId);
                    skillCue = instance.catalog.HasSound("attack." + grp) ? "attack." + grp : "attack." + FallbackAttackGroup(grp);
                }
                if (instance.Play(skillCue, instance.critical, true, 0.18, true, priority >= 95 ? 0.92f : 0.72f))
                {
                    instance.lastUltVoiceAt = now;
                    return true;
                }
            }
            return false;
        }

        // 无尽连破：仅由纯 C# 反馈状态在最高新档处请求一次，冷却内不排队补播。
        public static bool ComboCue(int tier)
        {
            if (instance == null) return false;
            GameAudio self = instance;
            if (self.terminal || self.battlePaused || SystemSuspended || !SoundEnabled || SoundVolume <= 0) return false;
            double now = self.clock();
            if (now - self.lastComboCueAt < .75) return false;
            int index = tier < 1 ? 1 : tier > 4 ? 4 : tier;
            string cue = BurstCues[index - 1];
            if (!self.catalog.HasSound(cue)) cue = "enemy.defeat";
            if (self.Play(cue, self.critical, true, .2, false))
            {
                self.lastComboCueAt = now;
                return true;
            }
            return false;
        }
        public static void Event(BattleEvent item) { TryEvent(item); }
        public static bool TryEvent(BattleEvent item) { string reason; return TryEvent(item, out reason); }
        public static bool TryEvent(BattleEvent item, out string reason)
        {
            reason = "blocked";
            if (instance == null) { reason = "noaudio"; return false; }
            if (item == null || !instance.battleOpen) { reason = "closed"; return false; }
            if (item.Kind == "victory" || item.Kind == "defeat") { instance.Finish(item.Kind == "victory"); reason = "played"; return true; }
            if (instance.terminal || instance.battlePaused || SystemSuspended) { reason = "blocked"; return false; }
            if (SoundVolume <= 0 || (!SoundEnabled && !VoiceEnabled)) { reason = "muted"; return false; }
            instance.probePlayed = false;
            instance.HandleEvent(item);
            reason = instance.probePlayed ? "played" : "budget";
            return instance.probePlayed;
        }
        // 三将普通起手的轻风声：不占主重音，空挥也不会播出重击声；命中主音由真实 hit 请求承担。
        public static bool Telegraph(BattleEvent item)
        {
            if (instance == null || item == null || !instance.battleOpen) return false;
            if (instance.terminal || instance.battlePaused || SystemSuspended || SoundVolume <= 0 || !SoundEnabled) return false;
            string cue = item.HeroId == "zhou_yu" ? "attack.tactic" : item.HeroId == "zhao_yun" ? "attack.bow" :
                item.HeroId == "zhang_fei" ? "attack.command" : item.HeroId == "sun_ce" ? "attack.phalanx" : "attack.melee";
            float gain = item.HeroId == "zhou_yu" ? .28f : item.HeroId == "zhao_yun" ? .32f : .30f;
            return instance.Play(cue, instance.ordinary, true, .09, true, gain);
        }
        // 与图形共用一次聚合结果；同批最高档替代击退声，不把历史短音排队补播。
        public static void EventBatch(IList<BattleEvent> items, IList<BattleFeedbackResult> feedback, float now)
        {
            if (items == null || feedback == null || items.Count != feedback.Count) return;
            BattleFeedbackResult burst = new BattleFeedbackResult();
            for (int index = 0; index < items.Count; index++)
            {
                BattleFeedbackResult result = feedback[index];
                if (result.CrossedTier && now - result.At < .2f && result.Tier >= burst.Tier) burst = result;
                // 普攻事件常排在同帧技能之前。先分配技能主声，避免被普通命中耗尽预算。
                BattleEvent cast = items[index];
                if (cast != null && cast.Kind == "skill_cast" && now - cast.OccurredAt < .25f) Event(cast);
            }
            for (int index = 0; index < items.Count; index++)
            {
                BattleEvent item = items[index];
                if (item == null || item.Kind == "skill_cast") continue;
                // 张飞的眩晕先于同目标的攻击，且眩晕本身不带武将标识。
                if (item.Kind == "stun" && index + 1 < items.Count)
                {
                    BattleEvent next = items[index + 1];
                    if (next != null && next.Kind == "attack" && next.HeroId == "zhang_fei" &&
                        next.TargetEnemyId == item.TargetEnemyId && next.AttackSequenceId > 0) continue;
                }
                // 在进入角色、技能组与Cue冷却前丢弃过期短音，避免旧事件吞掉后续新鲜反馈。
                if (now - item.OccurredAt >= .25f && (item.Kind == "attack" || item.Kind == "basic_attack" ||
                    item.Kind == "hit" || item.Kind == "fire" || item.Kind == "stun" || item.Kind == "slow" || item.Kind == "faction_hit")) continue;
                if (item.Kind == "kill" && (burst.Tier > 0 || !feedback[index].Accepted || now - item.OccurredAt >= .25f)) continue;
                Event(item);
            }
            if (burst.Tier == 0 || instance == null || !instance.battleOpen || instance.terminal || instance.battlePaused ||
                SystemSuspended || !SoundEnabled || SoundVolume <= 0 || now - instance.lastBurstAt < .2f) return;
            if (instance.reliefAudio)
            {
                string cue = BurstCues[Math.Min(burst.Tier, BurstCues.Length) - 1];
                if (!instance.catalog.HasSound(cue)) cue = "enemy.defeat";
                if (instance.Play(cue, instance.critical, true, .2, false))
                {
                    instance.lastBurstAt = now;
                    if (burst.Tier >= 3)
                        instance.duckUntil = Math.Max(instance.duckUntil, instance.clock() + .55);
                }
            }
            else if (instance.Play("enemy.defeat", instance.ordinary, true, .2, false, burst.Tier == 3 ? 1 : burst.Tier == 2 ? .95f : .8f))
            {
                instance.lastBurstAt = now;
            }
        }

        private void HandleEvent(BattleEvent item)
        {
            double now = clock();
            switch (item.Kind)
            {
                // 无尽仅用出手事件发声，多段伤害、视觉副段和新招提示不再重复触发。
                case "v2_attack":
                    if (!Ready("guijin.attack", .12, now)) break;
                    string weapon = item.ActionKey == "v2.guan.slash" ? "guijin.blade"
                        : item.ActionKey == "v2.zhao.thrust" ? "guijin.spear" : null;
                    if (weapon == null || !catalog.HasSound(weapon)) weapon = "attack." + AttackGroup(item.HeroId);
                    Play(weapon, ordinary, true, .25, true, .32f);
                    break;
                case "v2_synergy":
                    Play("faction.combo", critical, true, .65, false, .68f);
                    break;
                case "v2_wave_clear":
                    Play("guijin.river", ordinary, true, 10, false);
                    // 无损守波偶尔回应两短一长的锅声，间隔由音效表控制。
                    if (item.Phase == "flawless") Play("guijin.reply", ordinary, true, 0, false);
                    break;
                case "rc11_order_guard": PlayAlert("guijin.guard", now, .42); break;
                case "rc11_order_volley": PlayAlert("guijin.volley", now, .55); break;
                case "rc11_guard_block": Play("combat.hit", ordinary, true, .28, true, .46f); break;
                case "stratagem_cast":
                    PlayAlert("stratagem.cast", now, .85);
                    if (!string.IsNullOrEmpty(item.HeroId))
                        PlayVoice("voice.stratagem." + item.HeroId, now, .6, true);
                    break;
                case "faction_combo":
                    Play("faction.combo", critical, true, .35, false);
                    break;
                case "recruit":
                    string identity = item.HeroId == "lv_bu" || item.HeroId == "zhang_fei" || item.HeroId == "zhuge_liang" ? "identity." + item.HeroId : "action.recruit";
                    Play(identity, critical, true, .06, false);
                    if (!string.IsNullOrEmpty(item.HeroId))
                        PlayVoice("voice.hero." + item.HeroId, now, 1.8, false);
                    break;
                case "trio_cut": case "trio_dragon":
                    Play("attack.heavy_axe",ordinary,true,.24,true,.95f);break;
                case "trio_cleave":
                    Play("attack.heavy_axe",ordinary,true,.15,true,.82f);break;
                case "trio_back":
                    Play("attack.heavy_axe",ordinary,true,.2,true,.8f);break;
                case "trio_spear": case "trio_return": case "trio_echo":
                    Play("attack.twin_blade",ordinary,true,.12,true,.77f);break;
                case "trio_dash":
                    Play("attack.twin_blade",ordinary,true,.085,true,.85f);break;
                case "trio_ember": Play("attack.fire",ordinary,true,.45,true,.76f);break;
                case "trio_surge": Play("attack.fire",ordinary,true,.17,true,.74f);break;
                case "trio_mark": Play("combat.hit",ordinary,true,.1,true,.9f);break;
                case "trio_blast":
                    if(item.HeroId=="zhou_yu") Play("skill.zhou_yu",ordinary,true,.7,true,.6f);
                    else if(item.HeroId=="zhao_yun") Play("attack.twin_blade",ordinary,true,.28,true,.72f);
                    else Play("attack.heavy_axe",ordinary,true,.3,true,.64f);
                    break;
                case "trio_finish":
                    Play("faction.combo",ordinary,true,.55,true,.56f);break;
                case "trio_crescent":
                    Play("attack.heavy_axe",ordinary,true,.16,true,.86f);break;
                case "trio_wanyue":
                    Play("attack.heavy_axe",ordinary,true,.24,true,.74f);break;
                case "trio_petal":
                    Play("attack.twin_blade",ordinary,true,.08,true,.86f);break;
                case "trio_cross":
                    Play("attack.twin_blade",ordinary,true,.14,true,.74f);break;
                case "trio_wave":
                    Play("attack.twin_blade",ordinary,true,.1,true,.8f);break;
                case "trio_spark":
                    Play("attack.fire",ordinary,true,.28,true,.72f);break;
                case "trio_chain":
                    Play("attack.fire",ordinary,true,.2,true,.64f);break;
                case "endless_cut": case "endless_back": case "endless_collide": case "endless_fan": case "endless_slash":
                    Play("attack.heavy_axe",ordinary,true,.2,true,.8f);break;
                case "endless_dragon": case "endless_duel": case "endless_echo":
                    Play("attack.heavy_axe",ordinary,true,.28,true,.7f);break;
                case "endless_pierce": case "endless_dash": case "endless_return":
                    Play("attack.twin_blade",ordinary,true,.12,true,.76f);break;
                case "endless_fire": case "endless_surge":
                    Play("attack.fire",ordinary,true,.45,true,.7f);break;
                case "endless_roar": Play("skill.zhang_fei",ordinary,true,.48,true,.52f);break;
                case "endless_rush": Play("skill.sun_ce",ordinary,true,.48,true,.52f);break;
                case "endless_charge":
                    Play("skill.zhou_yu",ordinary,true,.42,true,.56f);break;
                case "endless_arrow": case "endless_volley":
                    Play("attack.bow",ordinary,true,.22,false,.7f);break;
                case "endless_spin": case "endless_leap": case "endless_land": case "endless_whirl": case "endless_double":
                    Play("attack.twin_blade",ordinary,true,.16,true,.72f);break;
                case "endless_counter": case "endless_tremor": case "endless_rift": case "endless_overlord_thrust": case "endless_overlord_land": case "endless_bleed": case "endless_bloodsplash":
                    Play("attack.heavy_axe",ordinary,true,.32,true,.66f);break;
                case "endless_shadow": case "endless_shadowburst": case "endless_seed":
                    Play("attack.tactic",ordinary,true,.55,false,.36f);break;
                case "endless_frost": case "endless_shatter": case "endless_shatter_ring":
                    Play("attack.tactic",ordinary,true,.42,true,.46f);break;
                case "endless_bomb": case "endless_burn":
                    Play("attack.fire",ordinary,true,.32,true,.7f);break;
                case "endless_blast": case "endless_thunder":
                    Play("skill.zhou_yu",ordinary,true,.75,true,.58f);break;
                case "endless_flag":
                    Play("combat.hit",ordinary,true,.1,true,.8f);break;
                case "upgrade": Play("action.upgrade", critical, true, .06, false); break;
                case "faction_hit":
                    if (Ready("faction.hero." + item.HeroId, .8, now)) Play("attack.tactic", ordinary, true, .8, false, .26f);
                    break;
                case "basic_attack":
                    if (!Ready("basic.hero." + (item.HeroId ?? "basic"), .3, now)) return;
                    Play("combat.hit", ordinary, true, .18, true, .65f); break;
                case "skill_cast":
                    if (!IsRepresentativeId(item.HeroId) || item.AttackSequenceId <= 0) break;
                    int lastSequence;
                    if (representativeSequences.TryGetValue(item.HeroId, out lastSequence) && lastSequence >= item.AttackSequenceId) break;
                    representativeSequences[item.HeroId] = item.AttackSequenceId;
                    // 每个真实序列只尝试一次主声，多目标命中不再次重播。
                    string skillCue = "skill." + item.HeroId;
                    if (!catalog.HasSound(skillCue))
                    {
                        string mapped = AttackGroup(item.HeroId);
                        skillCue = catalog.HasSound("attack." + mapped) ? "attack." + mapped : "attack." + FallbackAttackGroup(mapped);
                    }
                    Play(skillCue, ordinary, true, .18, true);
                    string skillVoiceKey = "voice.skill." + item.HeroId;
                    if (IsReady(skillVoiceKey, now) && PlayVoice("voice.hero." + item.HeroId, now, 2.5, false))
                        CommitCooldown(skillVoiceKey, 10.0, now);
                    break;
                case "attack": case "fire": case "stun": case "slow": case "poison": case "poison_spread": case "barricade": case "shockwave": case "vendetta":
                    if (IsRepresentativeId(item.HeroId) && (item.AttackSequenceId > 0 || representativeSequences.ContainsKey(item.HeroId))) return;
                    string group = item.Kind == "fire" ? "fire"
                        : item.Kind == "poison" || item.Kind == "poison_spread" ? "poison"
                        : item.Kind == "barricade" ? "phalanx"
                        : item.Kind == "shockwave" ? "heavy_axe"
                        : item.Kind == "vendetta" ? "command"
                        : item.Kind == "stun" || item.Kind == "slow" ? "control"
                        : AttackGroup(item.HeroId);
                    string heroKey = "cast.hero." + (item.HeroId ?? "control");
                    if (!Ready(heroKey, .1, now) || !Ready("cast.group." + group, .08, now)) return;
                    string attackCue = "attack." + group;
                    if (!catalog.HasSound(attackCue)) attackCue = "attack." + FallbackAttackGroup(group);
                    Play(attackCue, ordinary, true, .08, true); break;
                case "hit":
                    if (item.HeroId == "zhang_fei" && item.AttackSequenceId > 0 && !string.IsNullOrEmpty(item.ActionKey))
                        Play("skill.zhang_fei", ordinary, true, .58, true, .54f);
                    else if (item.HeroId == "sun_ce" && item.AttackSequenceId > 0 && !string.IsNullOrEmpty(item.ActionKey))
                        Play("skill.sun_ce", ordinary, true, .48, true, .52f);
                    else if (!string.IsNullOrEmpty(item.ActionKey) && item.ActionKey.StartsWith("guan.", StringComparison.Ordinal))
                    {
                        bool final = item.ActionKey == "guan.dragon_shock" || item.ActionKey == "guan.qi" || item.ActionKey == "guan.aftershock";
                        Play("attack.heavy_axe", ordinary, true, final ? .18 : .10, true, final ? .9f : .74f);
                    }
                    else if (!string.IsNullOrEmpty(item.ActionKey) && item.ActionKey.StartsWith("zhao.", StringComparison.Ordinal))
                        Play("attack.twin_blade", ordinary, true, .09, true, .78f);
                    else if (!string.IsNullOrEmpty(item.ActionKey) && item.ActionKey.StartsWith("zhou.", StringComparison.Ordinal))
                        Play("attack.fire", ordinary, true, .16, true, .66f);
                    else Play("combat.hit", ordinary, true, .12, true);
                    break;
                case "kill":
                    Play("enemy.defeat", ordinary, true, .25, false);
                    if (item.Amount > 0 && catalog.HasSound("reward.gold") && IsReady("reward.gold.step", now))
                    {
                        int nextStep = (now - lastGoldAt > 1.2) ? 0 : goldStepIndex;
                        if (PlayAt("reward.gold", nextStep, ordinary, true, .08, false, .68f))
                        {
                            goldStepIndex = nextStep + 1;
                            lastGoldAt = now;
                            CommitCooldown("reward.gold.step", .14, now);
                        }
                    }
                    break;
                case "leak": PlayAlert("castle.leak", now, .26, .4); break;
                case "wave":
                    if (!waves.Add((int)item.Amount)) break;
                    if (reliefAudio) Play("field." + levelId, ordinary, true, 3.2, false);
                    Play("wave.start", critical, true, 0, false);
                    break;
                case "boss_warning":
                    if (!Ready("warning.enemy." + item.TargetEnemyId, .15, now)) return;
                    bossWarningActiveUntil = Math.Max(bossWarningActiveUntil, now + 1.2);
                    PlayAlert("boss.warning", now, .8, .15);
                    break;
                case "boss_phase":
                    if (phases.Add(item.TargetEnemyId)) PlayAlert("boss.phase", now, .8);
                    break;
            }
        }

        private bool PlayVoice(string cueId, double now, double cooldown, bool bypassGlobalCooldown)
        {
            AudioCue cue = catalog.Cue(cueId);
            return PlayVoiceWithPriority(cueId, cue.Priority, now, cooldown, bypassGlobalCooldown);
        }

        private bool PlayVoiceWithPriority(string cueId, int priorityOverride, double now, double cooldown, bool bypassGlobalCooldown)
        {
            if (voice == null || !VoiceEnabled || SoundVolume <= 0 || SystemSuspended || battlePaused || terminal) return false;
            if (!catalog.HasSound(cueId)) return false;
            AudioCue cue = catalog.Cue(cueId);
            if (cue.PendingVoice) return false;
            if (!bypassGlobalCooldown && !IsReady("voice.global", now)) return false;
            AudioClip clip = catalog.Sound(cueId);
            int prio = priorityOverride > 0 ? priorityOverride : cue.Priority;
            if (!voice.Play(clip, cue.Gain, prio, false, now, SoundVolume, 0f)) return false;
            probePlayed = true;
            CommitCooldown("voice.global", cooldown, now);
            voiceSequence++;
            lastVoiceCue = cueId;
            duckUntil = Math.Max(duckUntil, now + .95);
            return true;
        }

        private bool IsReady(string key, double now)
        {
            double next;
            return !cooldowns.TryGetValue(key, out next) || now + .00001 >= next;
        }

        private void CommitCooldown(string key, double seconds, double now)
        {
            cooldowns[key] = now + seconds;
        }

        private bool PlayAt(string id, int variantIndex, AudioVoicePool pool, bool battle, double minimumCooldown, bool variedPitch, float gain = 1)
        {
            if (SystemSuspended || !SoundEnabled || SoundVolume <= 0 || (battle && (battlePaused || terminal))) return false;
            double now = clock();
            bool normal = pool == ordinary;
            if (normal && !HasOrdinaryBudget(now)) return false;
            string key = "cue." + id;
            double next;
            if (cooldowns.TryGetValue(key, out next) && now + .00001 < next) return false;
            AudioCue cue = catalog.Cue(id);
            AudioClip clip = catalog.SoundAt(id, variantIndex);
            if (!pool.Play(clip, cue.Gain * gain, cue.Priority, variedPitch, now, SoundVolume * (normal ? duck : 1), 0f)) return false;
            probePlayed = true;
            cooldowns[key] = now + Math.Max(minimumCooldown, cue.Cooldown);
            if (normal) ordinaryPlays.Enqueue(now);
            soundSequence++; lastSoundCue = id; return true;
        }

        private void PlayAlert(string id, double now, double duration, double cooldown = 0)
        {
            // 较短的城防提示不能截断先前军令或预警的让位时间。
            if (Play(id, critical, true, cooldown, false)) { probePlayed = true; duckUntil = Math.Max(duckUntil, now + duration); }
        }

        private static bool IsRepresentativeId(string id)
        {
            return id == "lv_bu" || id == "zhou_yu" || id == "zhuge_liang" || id == "zhang_fei" || id == "huang_zhong"
                || id == "gao_shun" || id == "jia_xu" || id == "dian_wei" || id == "sun_ce" || id == "ju_yi" || id == "liu_bei" || id == "sun_quan";
        }

        private bool Ready(string key, double seconds, double now)
        {
            double next;
            if (cooldowns.TryGetValue(key, out next) && now + .00001 < next) return false;
            cooldowns[key] = now + seconds; return true;
        }

        private bool HasOrdinaryBudget(double now)
        {
            while (ordinaryPlays.Count > 0 && ordinaryPlays.Peek() <= now - 1) ordinaryPlays.Dequeue();
            if (ordinaryPlays.Count >= 16) return false;
            // 同一帧多将齐射时限制瞬态叠加，保留后续节拍的预算。
            int recent = 0;
            foreach (double at in ordinaryPlays)
                if (at > now - .08 && ++recent >= 3) return false;
            return true;
        }

        private bool Play(string id, AudioVoicePool pool, bool battle, double minimumCooldown, bool variedPitch, float gain = 1, float pitchOverride = 0f)
        {
            if (SystemSuspended || !SoundEnabled || SoundVolume <= 0 || (battle && (battlePaused || terminal))) return false;
            double now = clock();
            bool normal = pool == ordinary;
            if (normal && !HasOrdinaryBudget(now)) return false;
            string key = "cue." + id;
            double next;
            if (cooldowns.TryGetValue(key, out next) && now + .00001 < next) return false;
            AudioCue cue = catalog.Cue(id);
            AudioClip clip = catalog.Sound(id);
            if (!pool.Play(clip, cue.Gain * gain, cue.Priority, variedPitch, now, SoundVolume * (normal ? duck : 1), pitchOverride)) return false;
            probePlayed = true;
            cooldowns[key] = now + Math.Max(minimumCooldown, cue.Cooldown);
            if (normal) ordinaryPlays.Enqueue(now);
            soundSequence++; lastSoundCue = id; return true;
        }

        private void Finish(bool victory)
        {
            if (terminal) return;
            terminal = true; battlePaused = false; resultEndsAt = -1;
            ui.Stop(); StopBattleSounds(); cooldowns.Clear(); ordinaryPlays.Clear(); duckUntil = 0; duck = 1;
            musicIntensity = 1; music.Request(victory ? "music.victory" : "music.defeat", .2f); ApplyMusicGate();
            if (SystemSuspended) ApplySystemGate();
        }

        private static string AttackGroup(string id)
        {
            switch (id)
            {
                case "huang_zhong": case "taishi_ci": case "yuan_shao": case "xun_yu": case "sun_shangxiang": return "bow";
                case "zhou_yu": case "lu_xun": return "fire";
                case "zhang_fei": case "zhuge_liang": case "zhang_jiao": case "sima_yi": return "control";
                case "guo_jia": case "cao_cao": case "diao_chan": case "pang_tong": return "tactic";
                case "hua_tuo": case "lu_su": return "support";
                case "xu_huang": case "yan_liang": case "wei_yan": return "heavy_axe";
                case "dian_wei": case "gan_ning": case "zhou_tai": case "sun_ce": case "xiahou_dun": return "twin_blade";
                case "ju_yi": case "zhang_he": case "gongsun_zan": return "heavy_crossbow";
                case "jia_xu": return "poison";
                case "gao_shun": case "yu_jin": return "phalanx";
                case "liu_bei": case "sun_quan": case "fa_zheng": case "lu_kang": case "chen_gong": return "command";
                default: return "melee";
            }
        }

        private static string FallbackAttackGroup(string group)
        {
            switch (group)
            {
                case "heavy_axe":
                case "twin_blade": return "melee";
                case "heavy_crossbow": return "bow";
                case "poison": return "fire";
                case "phalanx": return "control";
                case "command": return "tactic";
                default: return group;
            }
        }

        private void Update() { Advance(Time.unscaledDeltaTime); }
        public void Advance(float unscaledDeltaTime)
        {
            if (music == null || float.IsNaN(unscaledDeltaTime) || float.IsInfinity(unscaledDeltaTime)) return;
            float delta = Mathf.Max(0, unscaledDeltaTime); double now = clock();
            float targetDuck = now < duckUntil ? .501f : 1;
            duck = Mathf.MoveTowards(duck, targetDuck, delta * (targetDuck < duck ? .499f / .06f : .499f / .35f));
            currentIntensity = Mathf.MoveTowards(currentIntensity, musicIntensity, delta / .3f);
            music.Advance(delta, MusicEnabled ? MusicVolume : 0, currentIntensity * duck);
            ui.Advance(now, SoundEnabled && !SystemSuspended ? SoundVolume : 0);
            ordinary.Advance(now, SoundEnabled && !SystemSuspended && !battlePaused ? SoundVolume * duck : 0);
            critical.Advance(now, SoundEnabled && !SystemSuspended && !battlePaused ? SoundVolume : 0);
            if (voice != null) voice.Advance(now, VoiceEnabled && !SystemSuspended && !battlePaused ? SoundVolume : 0);
            if (terminal && !SystemSuspended && (music.CueId == "music.victory" || music.CueId == "music.defeat"))
            {
                if (resultEndsAt < 0) resultEndsAt = now + music.ClipLength;
                else if (now >= resultEndsAt) { resultEndsAt = -1; musicIntensity = .5f; music.Request("music.menu", 1); }
            }
        }

        private void OnDestroy()
        {
            if (instance != this) return;
            if (preferences != null) preferences.Changed -= ApplyPreferences;
            if (music != null) music.Dispose();
            if (catalog != null) catalog.Dispose();
            preferences = null; instance = null;
        }
    }
}
