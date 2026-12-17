using UnityEngine;
using UnityEngine.UI;
using YanyiSandpan.Domain;

namespace YanyiSandpan.Presentation
{
    public sealed partial class GameFlow
    {
        private const string DrillKey = "yanyi.drill.huangjin.endless.v1.";
        public bool InDrill { get; private set; }
        private IMetaStorage drillStore;

        private int Record(string key, int value = 0)
        {
            int best;
            int.TryParse(drillStore.ReadString(DrillKey + key), out best);
            if (value <= best) return best;
            drillStore.WriteString(DrillKey + key, value.ToString());
            return value;
        }

        public void ShowDrill()
        {
            RectTransform entry = NewPage("Drill");
            if (drillStore == null) drillStore = Application.isPlaying ? (IMetaStorage)new PlayerPrefsMetaStorage() : new InMemoryMetaStorage();
            string json = drillStore.ReadString(DrillKey + "save");
            DrillSave saved = null;
            if (!string.IsNullOrEmpty(json))
            {
                try { saved = JsonUtility.FromJson<DrillSave>(json); }
                catch (System.ArgumentException) { saved = null; }
                if (saved != null && !saved.Valid(database.FindLevel("huangjin").RecommendedRoster.Count)) saved = null;
            }
            StageBleed.Attach(ui.Box(entry, "演武墨底", 0, 0, 1920, 1080, UiFactory.Hex("102928"), false), true);
            var art = ui.Rect(entry, "凤鸣九天", 940, 0, 980, 1080).gameObject.AddComponent<RawImage>();
            art.texture = Resources.Load<Texture2D>("Game/MobileB2/cards");
            art.rectTransform.sizeDelta = new Vector2(SafeAreaLayout.ScreenRight - 940, 1080);
            art.uvRect = new Rect(.67f, .09f, .33f, .86f);
            InkWash.Fade(ui, entry, "底墨", 770, 1920, 310, false, true);
            AppTheme.Button(ui, entry, "返回帅帐", 54, 44, 230, 96, ShowMainMenu, InkWash.Glass, 28).Label.color = InkWash.Silk;
            AppTheme.Title(ui, entry, "黄 巾 古 道　 ·　 无 尽 演 武", 0, 216, 940, 68, 32, InkWash.Gold, TextAnchor.MiddleCenter);
            AppTheme.Title(ui, entry, "一 令 破 千 军", 0, 305, 940, 125, 82, InkWash.Silk, TextAnchor.MiddleCenter);
            AppTheme.Label(ui, entry, "十将自动布阵、升阶、下令，每六波迎战敌将。\n击破敌军，习得连斩、箭雨与连营烈火。\n轻点流派优先修习，按住战场集火。", 0, 452, 940, 180, 30, InkWash.Silk, TextAnchor.MiddleCenter);
            string record = Record("seconds") > 0 ? "最长坚守 " + BattleResultView.FormatTime(Record("seconds")) + "　最高击破 " + Record("kills") : "一战到底　·　中途可保存退出";
            AppTheme.Label(ui, entry, record, 0, 652, 940, 64, 26, InkWash.Gold, TextAnchor.MiddleCenter);
            var go = AppTheme.Button(ui, entry, saved == null ? "开始演武" : "续守　第 " + (saved.Wave + 1) + " 波", 168, 770, 604, 140,
                () => BeginDrill(saved), BattlePalette.Danger, 38);
            UiSkin.ApplyButtonSkin(ui, go, UiSkin.BtnCrimson9Slice, 1f);
            go.Rect.name = "开始演武";
        }

        private void BeginDrill(DrillSave save)
        {
            var level = JsonUtility.FromJson<LevelDefinition>(JsonUtility.ToJson(database.FindLevel("huangjin")));
            BattleSession.BuildDrill(level);
            level.Name = "黄巾无尽";
            InDrill = true;
            BeginRecommended(level);
            battle.Session.StartDrill(save);
            battle.RefreshRaceHud();
        }

        private void PauseDrill(BattleSession session)
        {
            var panel = ShowModal("演武暂歇", "保存后从第 " + (session.Checkpoint.Wave + 1) + " 波开头续守，本波内的进度不保留。\n收兵将结算本局并结束演武。", "Pause");
            AppTheme.Button(ui, panel, "继续守关", 44, 259, 224, 114, ResumeBattle, BattlePalette.Jade, 29);
            AppTheme.Button(ui, panel, "保存退出", 288, 259, 224, 114, () =>
            {
                drillStore.WriteString(DrillKey + "save", JsonUtility.ToJson(session.Checkpoint));
                drillStore.Save();
                ShowMainMenu();
            }, BattlePalette.Jade, 29).Rect.name = "保存退出";
            AppTheme.Button(ui, panel, "收兵结算", 532, 259, 224, 114, () => FinishDrill(session), BattlePalette.Danger, 29).Rect.name = "收兵结算";
        }

        private void FinishDrill(BattleSession session)
        {
            completedSession = session;
            int seconds = Record("seconds", (int)session.Time);
            int kills = Record("kills", session.DefeatedCount);
            int chain = Record("chain", session.PeakChain);
            int damage = Record("damage", (int)session.ChiefDamage);
            drillStore.WriteString(DrillKey + "save", "");
            drillStore.Save();
            string headline = session.State == BattleState.Defeat ? "城破 · 奋战至第 " : "收兵 · 坚守至第 ";
            var panel = ShowModal(headline + Mathf.Max(1, session.IsWaveActive ? session.CurrentWave : session.CurrentWave + 1) + " 波",
                "坚守 " + BattleResultView.FormatTime(session.Time) + "　击破 " + session.DefeatedCount +
                "　最高连破 " + session.PeakChain + "\n敌将伤害 " + (int)session.ChiefDamage + "　下令 " + session.StratagemCastCount + " 次", "Result", 580);
            AppTheme.Label(ui, panel, "历次最佳　 " + BattleResultView.FormatTime(seconds) + "　击破 " + kills +
                "\n连破 " + chain + "　敌将伤害 " + damage, 40, 226, 720, 112, 26, BattlePalette.Muted, TextAnchor.MiddleCenter);
            AppTheme.Button(ui, panel, "收兵回帐", 62, 373, 316, 112, ShowMainMenu, BattlePalette.Jade, 30);
            AppTheme.Button(ui, panel, "再战一局", 420, 373, 316, 112, () => BeginDrill(null), BattlePalette.Danger, 30).Rect.name = "再战一局";
        }
    }
}
