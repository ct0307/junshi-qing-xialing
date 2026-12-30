using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using YanyiSandpan.Domain;

// 复现 2.2 的首发、南北路和配对种子。只读本方快照，整局走正式的指令入口。
internal static class BowangMatchups
{
    private static readonly string[] Teams = {
        "zhang_liao zhao_yun lv_meng zhou_yu cao_cao zhuge_liang",
        "guan_yu zhang_fei lv_bu zhao_yun zhang_liao huang_zhong",
        "xu_chu huang_zhong hua_tuo zhuge_liang guan_yu cao_cao"
    };
    private static readonly string[] Names = { "奇袭", "斗将", "护卫" };
    private static readonly string[] Skills = { "camp_fire_chain", "camp_forced_rally", "camp_eight_mist" };

    private sealed class Codec : IPvpJsonCodec
    {
        private readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = 8388608 };
        public string Serialize<T>(T obj) { return json.Serialize(obj); }
        public T Deserialize<T>(string s) { return json.Deserialize<T>(s); }
    }

    private sealed class Player
    {
        private readonly int Team;
        private readonly PvpCampaignBot bot;
        private readonly CampaignSide side;
        private readonly string front, back, camp, lane, other, hideout;
        private int previous;

        public Player(PvpCampaignCatalog catalog, int team, CampaignSide side, int game, PvpAiTier tier)
        {
            Team = team;
            this.side = side;
            bool west = side == CampaignSide.West, north = game / 3 % 2 == 0;
            front = west ? "pass_east_mid" : "pass_west_mid";
            back = west ? "pass_west_mid" : "pass_east_mid";
            camp = west ? "camp_east" : "camp_west";
            lane = north ? "pass_north" : "pass_south";
            other = north ? "pass_south" : "pass_north";
            hideout = north ? (west ? "amb_sw" : "amb_se") : (west ? "amb_nw" : "amb_ne");
            bot = new PvpCampaignBot(catalog, side, tier, (uint)(984659 + game * 13967 + team * 8453));
        }

        private string Deploy(string hero, CampaignSnapshot snap)
        {
            if (snap.Outposts.Any(x => x.NodeId == back && (x.Owner != side || x.UnderContest))) return back;
            if (Team == 0)
            {
                if (hero == "zhang_liao") return lane;
                if (hero == "zhao_yun") return other;
                if (hero == "lv_meng") return hideout;
            }
            if (Team == 1)
            {
                if (hero == "zhao_yun") return lane;
                if (hero == "zhang_liao") return other;
                if (hero == "lv_bu") return front;
            }
            if (Team == 2)
            {
                if (hero == "zhuge_liang") return lane;
                if (hero == "cao_cao") return other;
            }
            return "pass_center";
        }

        public List<CampaignCommand> Decide(CampaignSnapshot snap, string mode)
        {
            var orders = bot.Decide(snap);
            if (mode == "Bot") return orders;
            // 压力组复现双方无论中路归属都积极绕路的打法。
            if (mode == "Both")
            {
                foreach (var cmd in orders)
                {
                    if (cmd.Kind != CampaignCommandKind.DispatchAuxUnit || cmd.AuxUnitId != "aux_siege") continue;
                    foreach (var id in new[] { lane, other })
                        if (snap.Outposts.Any(x => x.NodeId == id && x.Owner == side && !x.UnderContest))
                        { cmd.TargetNodeId = id; break; }
                }
            }
            if (snap.MatchTimeSeconds >= 75) return orders;
            orders.RemoveAll(c => c.Kind == CampaignCommandKind.IssueSquadOrder && c.OrderKind != CampaignOrderKind.Retreat);
            foreach (var cmd in orders)
            {
                if (cmd.Kind != CampaignCommandKind.DeploySquad) continue;
                string goal = Deploy(cmd.HeroId, snap);
                if (goal == hideout && !snap.OwnSquads.Any(q => !string.IsNullOrEmpty(q.AmbushSpotId)))
                {
                    cmd.TargetNodeId = "";
                    cmd.TargetAmbushId = goal;
                    cmd.OrderKind = CampaignOrderKind.SetAmbush;
                }
                else cmd.TargetNodeId = goal == hideout ? other : goal;
            }
            int turn = (int)(snap.MatchTimeSeconds / 3);
            if (previous == turn) return orders;
            previous = turn;
            bool center = snap.Outposts.Any(x => x.NodeId == "pass_center" && x.Owner == side && !x.UnderContest);
            bool advance = snap.Outposts.Any(x => x.NodeId == front && x.Owner == side);
            foreach (var q in snap.OwnSquads)
            {
                string id = q.HeroId;
                if (q.State != SquadState.Garrisoned || q.Health < q.MaxHealth * .5f || orders.Any(x => x.HeroId == id)) continue;
                string goal = "";
                if (Team == 0 && id == "zhao_yun" && q.TargetNodeId == other &&
                    snap.Outposts.Any(x => x.NodeId == other && x.Owner == side)) goal = front;
                if (Team == 0 && id == "zhang_liao" && q.TargetNodeId == lane &&
                    snap.Outposts.Any(x => x.NodeId == lane && x.Owner == side)) goal = camp;
                if (center && Team == 1 && (id == "guan_yu" || id == "zhang_fei" || id == "huang_zhong" || id == "lv_bu"))
                    goal = advance ? camp : front;
                if (center && Team == 2 && snap.MatchTimeSeconds > 48 &&
                    (id == "guan_yu" || id == "xu_chu" || id == "hua_tuo" || id == "huang_zhong"))
                    goal = advance ? camp : front;
                if (goal != "" && goal != q.TargetNodeId)
                    orders.Add(new CampaignCommand { HeroId = id, Side = side, Kind = CampaignCommandKind.IssueSquadOrder,
                        TargetNodeId = goal, OrderKind = CampaignOrderKind.Advance });
            }
            return orders;
        }
    }

    private static CampaignMatchResult Play(GameDatabase db, PvpCampaignCatalog catalog, int west, int east,
        int game, PvpAiTier tier, string mode)
    {
        var w = new Player(catalog, west, CampaignSide.West, game, tier);
        var e = new Player(catalog, east, CampaignSide.East, game, tier);
        string skill = Skills[game % 3];
        var session = new PvpCampaignSession(db, catalog, "pvp_bowang", Teams[west].Split(' '), Teams[east].Split(' '),
            skill, skill, (uint)(71200 + game * 577));
        for (int t = 0; t < 2200 && session.Phase != CampaignPhase.MatchResult; t++)
        {
            var left = w.Decide(session.BuildSnapshot(CampaignSide.West, false, t), mode);
            var right = e.Decide(session.BuildSnapshot(CampaignSide.East, false, t), mode);
            foreach (var cmd in left) session.Execute(cmd);
            foreach (var cmd in right) session.Execute(cmd);
            session.Tick(.3f);
        }
        if (session.Result == null) throw new InvalidOperationException("对局超时 " + game);
        return session.Result;
    }

    private static void Main(string[] args)
    {
        string path = Path.Combine(args[0], "UnityGame/Assets/Resources/Game");
        int start = int.Parse(args[1]), pairs = int.Parse(args[2]);
        var tier = (PvpAiTier)Enum.Parse(typeof(PvpAiTier), args[3], true);
        string mode = CultureInfo.InvariantCulture.TextInfo.ToTitleCase(args[4].ToLowerInvariant());
        var results = new CampaignMatchResult[pairs * 6];
        var rows = new string[results.Length + 1];
        rows[0] = "tier,mode,pair,game,flip,skill,west,east,winner,seconds,reason,westCuts,eastCuts,westRaids,eastRaids";
        // 每个分片独立加载配置，同一组分别从东西两侧开战。
        int chunks = Math.Min(pairs, 4);
        Parallel.For(0, 3 * chunks, new ParallelOptions { MaxDegreeOfParallelism = 10 }, part =>
        {
            int a = part / chunks, b = (a + 1) % 3;
            var codec = new Codec();
            var db = codec.Deserialize<GameDatabase>(File.ReadAllText(Path.Combine(path, "database-meta.json")));
            var catalog = PvpBowangDrill.CreateCatalog(codec.Deserialize<PvpCampaignCatalog>(
                File.ReadAllText(Path.Combine(path, "pvp-campaign-catalog.json"))), codec);
            for (int i = part % chunks; i < pairs; i += chunks)
            for (int flip = 0; flip < 2; flip++)
            {
                int west = flip == 0 ? a : b, east = flip == 0 ? b : a;
                int game = start + i, index = (a * pairs + i) * 2 + flip;
                var r = results[index] = Play(db, catalog, west, east, game, tier, mode);
                var winner = r.Winner == PvpMatchWinner.Host ? Names[west] :
                    r.Winner == PvpMatchWinner.Client ? Names[east] : "平局";
                rows[index + 1] = string.Join(",", new object[] { tier, mode, a, game, flip, Skills[game % 3],
                    Names[west], Names[east], winner, r.DurationSeconds.ToString("F1", CultureInfo.InvariantCulture),
                    r.Reason, r.WestStats.SupplyCutsCaused, r.EastStats.SupplyCutsCaused,
                    r.WestStats.ConvoysRaided, r.EastStats.ConvoysRaided });
            }
        });
        for (int a = 0; a < 3; a++)
        {
            var games = results.Skip(a * pairs * 2).Take(pairs * 2).ToArray();
            int wins = games.Where((r, i) => r.Winner == (i % 2 == 0 ? PvpMatchWinner.Host : PvpMatchWinner.Client)).Count();
            Console.WriteLine("{0} vs {1}   {2}/{3} ({4:P1})", Names[a], Names[(a + 1) % 3], wins, games.Length, (double)wins / games.Length);
        }
        Console.WriteLine("总局数 {0}，破营 {1}，军心溃散 {2}，平均 {3:F1} 秒", results.Length,
            results.Count(x => x.Reason.Contains("攻破")), results.Count(x => x.Reason.Contains("溃散")),
            results.Average(x => x.DurationSeconds));
        string file = Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
            string.Format("Bowang-{0}-{1}-{2}-{3}.csv", tier, mode, start, pairs));
        File.WriteAllLines(file, rows, new UTF8Encoding(true));
        Console.WriteLine(file);
    }
}
