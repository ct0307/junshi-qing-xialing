using System;
using System.Collections.Generic;
using YanyiSandpan.Domain;

// 归津志纯规则专项：只依赖 Domain，不读存档、不调用 Unity、不发奖。
internal static class StoryDomainTests
{
    private static int passed;
    private static int failed;
    private static int assertions;
    private static readonly string[] Ids = { "huangjin", "hulao", "guandu", "chibi", "finale" };
    private static int stateCases;
    private static int permutationStepCases;
    private static int priorityCases;

    public static int Main(string[] args)
    {
        Run("243 组三态快照逐位计数与独立预期", TestAllStates);
        Run("判定表最小样例", TestSampleTable);
        Run("120 种五关首胜排列与结局仅第五步新开", TestAllFirstClearPermutations);
        Run("120 种排列末战完美与前四完美同局双解锁优先级", TestPerfectPriorityForAllPermutations);
        Run("预览模式抑制整卷且只允许黄巾", TestPreviewOnly);
        Run("未知 ID、临时回信、败局回看、重复回调", TestUnknownTemporaryAndReplay);
        Run("输入复制、去重、孤条与只读缺项", TestBuildHygiene);
        Run("帅帐进入固定优先与新信", TestHubResolution);
        Console.WriteLine("StoryDomain 规则测试：通过 " + passed + "，失败 " + failed +
            "（断言 " + assertions + "，三态 " + stateCases + "，首胜步骤 " + permutationStepCases +
            "，完美优先 " + priorityCases + "）");
        return failed == 0 ? 0 : 1;
    }

    private static void Run(string name, Action body)
    {
        try
        {
            body();
            passed++;
            Console.WriteLine("通过：" + name);
        }
        catch (Exception ex)
        {
            failed++;
            Console.WriteLine("失败：" + name + " -> " + ex.Message);
        }
    }

    private static void Require(bool condition, string message)
    {
        assertions++;
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void Same(string actual, string expected, string message)
    {
        Require(actual == expected, message + "（预期 " + (expected ?? "<null>") + "，实际 " + (actual ?? "<null>") + "）");
    }

    private static void SameReason(StoryReason actual, StoryReason expected, string message)
    {
        Require(actual == expected, message + "（预期 " + expected + "，实际 " + actual + "）");
    }

    private static void Expect(StoryDestination destination, StoryPage page, string levelId, StoryReason reason,
        bool temporary, bool perfectAddendum, bool offersExtra, bool allowsReturn, string context)
    {
        Require(destination != null, context + "：落点不能为空");
        Require(destination.Page == page, context + "：Page 预期 " + page + "，实际 " + destination.Page);
        Same(destination.LevelId, levelId, context + "：LevelId");
        SameReason(destination.Reason, reason, context + "：Reason");
        Require(destination.IsTemporary == temporary, context + "：IsTemporary 应为 " + temporary);
        Require(destination.HasPerfectAddendum == perfectAddendum, context + "：HasPerfectAddendum 应为 " + perfectAddendum);
        Require(destination.OffersExtra == offersExtra, context + "：OffersExtra 应为 " + offersExtra);
        Require(destination.AllowsReturnToChapter == allowsReturn, context + "：AllowsReturnToChapter 应为 " + allowsReturn);
    }

    private static StorySnapshot SnapshotOf(string code)
    {
        Require(code != null && code.Length == 5, "样例串必须恰好五位：" + code);
        var cleared = new List<string>();
        var perfect = new List<string>();
        for (int i = 0; i < 5; i++)
        {
            char c = code[i];
            Require(c == '0' || c == '1' || c == '2', "样例串只能含 0/1/2：" + code);
            if (c == '1' || c == '2') cleared.Add(Ids[i]);
            if (c == '2') perfect.Add(Ids[i]);
        }
        return StoryProgress.Build(cleared, perfect);
    }

    private static StorySnapshot SnapshotFromFlags(bool[] clearedFlags, bool[] perfectFlags)
    {
        var cleared = new List<string>();
        var perfect = new List<string>();
        for (int i = 0; i < 5; i++)
        {
            if (clearedFlags[i]) cleared.Add(Ids[i]);
            if (perfectFlags[i]) perfect.Add(Ids[i]);
        }
        return StoryProgress.Build(cleared, perfect);
    }

    private static bool SameSequence(IList<string> actual, params string[] expected)
    {
        if (actual == null || actual.Count != expected.Length) return false;
        for (int i = 0; i < expected.Length; i++)
            if (actual[i] != expected[i]) return false;
        return true;
    }

    private static void TestAllStates()
    {
        int finaleUnwon = 0;
        int interimCount = 0;
        int endingCount = 0;
        int extraCount = 0;
        int[] digits = new int[5];
        for (int code = 0; code < 243; code++)
        {
            int value = code;
            for (int i = 4; i >= 0; i--)
            {
                digits[i] = value % 3;
                value /= 3;
            }
            var cleared = new List<string>();
            var perfect = new List<string>();
            for (int i = 0; i < 5; i++)
            {
                if (digits[i] >= 1) cleared.Add(Ids[i]);
                if (digits[i] == 2) perfect.Add(Ids[i]);
            }
            StorySnapshot snapshot = StoryProgress.Build(cleared, perfect);

            // 独立按位计数造预期，不调用被测方法推导。
            int k = 0;
            var expectedMissingTokens = new List<string>();
            var expectedMissingPerfects = new List<string>();
            bool allPerfect = true;
            for (int i = 0; i < 4; i++)
            {
                if (digits[i] >= 1) k++;
                else expectedMissingTokens.Add(Ids[i]);
            }
            for (int i = 0; i < 5; i++)
            {
                if (digits[i] != 2)
                {
                    expectedMissingPerfects.Add(Ids[i]);
                    allPerfect = false;
                }
            }
            bool expectedInterim = digits[4] >= 1 && k < 4;
            bool expectedEnding = digits[4] >= 1 && k == 4;
            bool expectedExtra = expectedEnding && allPerfect;

            Require(snapshot.TokenCount == k, "三态 " + code + "：TokenCount 预期 " + k + "，实际 " + snapshot.TokenCount);
            Require(snapshot.HasInterim == expectedInterim, "三态 " + code + "：HasInterim 预期 " + expectedInterim);
            Require(snapshot.HasEnding == expectedEnding, "三态 " + code + "：HasEnding 预期 " + expectedEnding);
            Require(snapshot.HasExtra == expectedExtra, "三态 " + code + "：HasExtra 预期 " + expectedExtra);
            Require(SameSequence(snapshot.MissingTokenIds, expectedMissingTokens.ToArray()),
                "三态 " + code + "：MissingTokenIds 不符");
            Require(SameSequence(snapshot.MissingPerfectIds, expectedMissingPerfects.ToArray()),
                "三态 " + code + "：MissingPerfectIds 不符");
            for (int i = 0; i < 5; i++)
            {
                Require(snapshot.HasClear(Ids[i]) == (digits[i] >= 1), "三态 " + code + "：HasClear(" + Ids[i] + ") 不符");
                Require(snapshot.HasPerfect(Ids[i]) == (digits[i] == 2), "三态 " + code + "：HasPerfect(" + Ids[i] + ") 不符");
            }

            if (digits[4] == 0)
            {
                finaleUnwon++;
            }
            else if (k < 4)
            {
                interimCount++;
            }
            else
            {
                endingCount++;
                if (expectedExtra) extraCount++;
            }
            stateCases++;
        }
        Require(stateCases == 243, "三态总数应为 243");
        Require(finaleUnwon == 81, "终局未胜应为 81，实际 " + finaleUnwon);
        Require(interimCount == 130, "暂篇应为 130，实际 " + interimCount);
        Require(endingCount == 32, "正篇应为 32，实际 " + endingCount);
        Require(extraCount == 1, "正篇中番外应为 1，实际 " + extraCount);
    }

    private static void TestSampleTable()
    {
        // 00000 | 黄巾失守 | 00000
        Expect(StoryProgress.ResolveResult(SnapshotOf("00000"), SnapshotOf("00000"), "huangjin", false, false, false),
            StoryPage.Before, "huangjin", StoryReason.BeforeOnDefeat, false, false, false, false, "00000 黄巾失守");

        // 00000 | 黄巾首胜即完美 | 20000
        Expect(StoryProgress.ResolveResult(SnapshotOf("00000"), SnapshotOf("20000"), "huangjin", true, false, false),
            StoryPage.After, "huangjin", StoryReason.FirstClearPerfect, false, true, false, false, "00000 黄巾首胜即完美");

        // 10000 | 黄巾第一次完美 | 20000
        Expect(StoryProgress.ResolveResult(SnapshotOf("10000"), SnapshotOf("20000"), "huangjin", true, false, false),
            StoryPage.After, "huangjin", StoryReason.FirstPerfect, false, true, false, false, "10000 黄巾第一次完美");

        // 20000 | 黄巾普通胜 | 20000
        StorySnapshot replayBefore = SnapshotOf("20000");
        StorySnapshot replayAfter = SnapshotOf("20000");
        Expect(StoryProgress.ResolveResult(replayBefore, replayAfter, "huangjin", true, false, false),
            StoryPage.After, "huangjin", StoryReason.ReviewAfter, false, false, false, false, "20000 黄巾普通胜");
        Require(replayAfter.HasPerfect("huangjin"), "20000 重游后原加笔应仍在快照中");

        // 20000 | 黄巾失守 | 20000
        Expect(StoryProgress.ResolveResult(SnapshotOf("20000"), SnapshotOf("20000"), "huangjin", false, false, false),
            StoryPage.After, "huangjin", StoryReason.ReviewAfter, false, false, false, false, "20000 黄巾失守");

        // 00000 | 终局先胜 | 00001
        StorySnapshot interimBefore = SnapshotOf("00000");
        StorySnapshot interimAfter = SnapshotOf("00001");
        Expect(StoryProgress.ResolveResult(interimBefore, interimAfter, "finale", true, false, false),
            StoryPage.Interim, "finale", StoryReason.NewInterim, false, false, false, true, "00000 终局先胜");
        Require(SameSequence(interimAfter.MissingTokenIds, "huangjin", "hulao", "guandu", "chibi"),
            "终局先胜缺项应为四件信物");
        Require(interimAfter.MissingPerfectIds.Count == 5, "终局先胜时缺完美应列出五关");

        // 00001 | 再胜虎牢 | 01001
        StorySnapshot hulaoAfter = SnapshotOf("01001");
        Expect(StoryProgress.ResolveResult(SnapshotOf("00001"), hulaoAfter, "hulao", true, false, false),
            StoryPage.After, "hulao", StoryReason.FirstClear, false, false, false, false, "00001 再胜虎牢");
        Require(SameSequence(hulaoAfter.MissingTokenIds, "huangjin", "guandu", "chibi"),
            "01001 暂篇缺项应为陶碗、量斗、船钉");

        // 11100 | 赤壁普通胜 | 11110
        StorySnapshot nearEnd = SnapshotOf("11110");
        Expect(StoryProgress.ResolveResult(SnapshotOf("11100"), nearEnd, "chibi", true, false, false),
            StoryPage.After, "chibi", StoryReason.FirstClear, false, false, false, false, "11100 赤壁普通胜");
        Require(!nearEnd.HasEnding && !nearEnd.HasInterim && !nearEnd.HasExtra, "11110 终章未开不应转结局");
        Require(nearEnd.TokenCount == 4 && nearEnd.MissingTokenIds.Count == 0, "11110 四物应齐");
        Require(nearEnd.MissingPerfectIds.Count == 5, "11110 尚无完美，缺完美应为五关");

        // 11101 | 赤壁普通胜 | 11111
        Expect(StoryProgress.ResolveResult(SnapshotOf("11101"), SnapshotOf("11111"), "chibi", true, false, false),
            StoryPage.Ending, "chibi", StoryReason.NewEnding, false, false, false, true, "11101 赤壁普通胜");

        // 22202 | 赤壁首胜即完美 | 22222
        Expect(StoryProgress.ResolveResult(SnapshotOf("22202"), SnapshotOf("22222"), "chibi", true, false, false),
            StoryPage.Ending, "chibi", StoryReason.NewEnding, false, false, true, true, "22202 赤壁首胜即完美");

        // 22212 | 赤壁补完美 | 22222
        Expect(StoryProgress.ResolveResult(SnapshotOf("22212"), SnapshotOf("22222"), "chibi", true, false, false),
            StoryPage.Extra, "chibi", StoryReason.NewExtra, false, false, false, true, "22212 赤壁补完美");

        // 11101 | 赤壁胜但普通保存失败 | 临时回信（即使内存可读到已胜也不解锁终章）
        Expect(StoryProgress.ResolveResult(SnapshotOf("11101"), SnapshotOf("11111"), "chibi", true, true, false),
            StoryPage.After, "chibi", StoryReason.TemporaryLetter, true, false, false, false, "11101 赤壁普通保存失败");
        Require(SnapshotOf("11111").HasEnding, "临时回信用例的快照本身应为已开终章，以验证被临时态覆盖");

        // 02222 | 单关预览中黄巾完美 | 22222
        Expect(StoryProgress.ResolveResult(SnapshotOf("02222"), SnapshotOf("22222"), "huangjin", true, false, true),
            StoryPage.After, "huangjin", StoryReason.FirstClearPerfect, false, true, false, false, "02222 预览黄巾完美");
    }

    private static List<int[]> Permutations()
    {
        var result = new List<int[]>();
        var current = new int[5];
        var used = new bool[5];
        FillPermutations(0, current, used, result);
        return result;
    }

    private static void FillPermutations(int depth, int[] current, bool[] used, List<int[]> result)
    {
        if (depth == 5)
        {
            result.Add((int[])current.Clone());
            return;
        }
        for (int i = 0; i < 5; i++)
        {
            if (used[i]) continue;
            used[i] = true;
            current[depth] = i;
            FillPermutations(depth + 1, current, used, result);
            used[i] = false;
        }
    }

    private static void TestAllFirstClearPermutations()
    {
        List<int[]> permutations = Permutations();
        Require(permutations.Count == 120, "五关首胜排列应为 120，实际 " + permutations.Count);
        int newEndingSteps = 0;
        for (int p = 0; p < permutations.Count; p++)
        {
            int[] order = permutations[p];
            var cleared = new bool[5];
            var perfect = new bool[5];
            int endingAtStep = -1;
            for (int step = 0; step < 5; step++)
            {
                int levelIndex = order[step];
                bool[] beforeFlags = (bool[])cleared.Clone();
                cleared[levelIndex] = true;
                StorySnapshot before = SnapshotFromFlags(beforeFlags, perfect);
                StorySnapshot after = SnapshotFromFlags(cleared, perfect);
                string levelId = Ids[levelIndex];
                string context = "排列 " + p + " 第 " + (step + 1) + " 步 " + levelId;
                StoryDestination destination = StoryProgress.ResolveResult(before, after, levelId, true, false, false);
                permutationStepCases++;

                if (step < 4)
                {
                    if (levelIndex == 4)
                    {
                        // 终局先胜且前四关未齐：只开暂篇。
                        Expect(destination, StoryPage.Interim, "finale", StoryReason.NewInterim,
                            false, false, false, true, context);
                    }
                    else
                    {
                        Expect(destination, StoryPage.After, levelId, StoryReason.FirstClear,
                            false, false, false, false, context);
                    }
                    Require(destination.Page != StoryPage.Ending && destination.Page != StoryPage.Extra,
                        context + "：前四步不得新开终章或番外");
                }
                else
                {
                    // 第五步补齐全部五关，正篇只在这里新开一次。
                    Expect(destination, StoryPage.Ending, levelId, StoryReason.NewEnding,
                        false, false, false, true, context);
                    endingAtStep = step;
                    newEndingSteps++;
                }
            }
            Require(endingAtStep == 4, "排列 " + p + "：结局仅应在第五步新开");
        }
        Require(permutationStepCases == 600, "首胜排列步骤检查应为 600，实际 " + permutationStepCases);
        Require(newEndingSteps == 120, "每种排列应恰好新开一次正篇");
    }

    private static void TestPerfectPriorityForAllPermutations()
    {
        List<int[]> permutations = Permutations();
        for (int p = 0; p < permutations.Count; p++)
        {
            int[] order = permutations[p];
            var beforeCleared = new bool[5];
            var beforePerfect = new bool[5];
            for (int step = 0; step < 4; step++)
            {
                int levelIndex = order[step];
                beforeCleared[levelIndex] = true;
                beforePerfect[levelIndex] = true;
            }
            var afterCleared = new bool[5];
            var afterPerfect = new bool[5];
            for (int i = 0; i < 5; i++)
            {
                afterCleared[i] = true;
                afterPerfect[i] = true;
            }
            int lastIndex = order[4];
            StorySnapshot before = SnapshotFromFlags(beforeCleared, beforePerfect);
            StorySnapshot after = SnapshotFromFlags(afterCleared, afterPerfect);
            Require(!before.HasEnding && !before.HasExtra, "排列 " + p + "：前四关完美不应提前开正篇或番外");
            Require(after.HasEnding && after.HasExtra, "排列 " + p + "：五关完美应同时具备正篇与番外");
            StoryDestination destination = StoryProgress.ResolveResult(before, after, Ids[lastIndex], true, false, false);
            Expect(destination, StoryPage.Ending, Ids[lastIndex], StoryReason.NewEnding,
                false, false, true, true, "排列 " + p + " 同局完美补最后一关");
            priorityCases++;
        }
        Require(priorityCases == 120, "完美优先检查应为 120，实际 " + priorityCases);
    }

    private static void TestPreviewOnly()
    {
        StorySnapshot full = SnapshotOf("22222");
        Expect(StoryProgress.ResolveResult(full, full, "huangjin", true, false, true),
            StoryPage.After, "huangjin", StoryReason.ReviewAfter, false, false, false, false, "预览已过黄巾重游");
        Expect(StoryProgress.ResolveResult(SnapshotOf("02222"), full, "huangjin", true, false, true),
            StoryPage.After, "huangjin", StoryReason.FirstClearPerfect, false, true, false, false, "预览黄巾完美首胜");
        Expect(StoryProgress.ResolveResult(SnapshotOf("00000"), SnapshotOf("00000"), "huangjin", false, false, true),
            StoryPage.Before, "huangjin", StoryReason.BeforeOnDefeat, false, false, false, false, "预览黄巾失守");
        for (int i = 1; i < 5; i++)
        {
            Expect(StoryProgress.ResolveResult(SnapshotOf("00000"), full, Ids[i], true, false, true),
                StoryPage.None, null, StoryReason.None, false, false, false, false, "预览拒绝 " + Ids[i]);
        }
        Expect(StoryProgress.ResolveResult(SnapshotOf("00000"), SnapshotOf("20000"), "huangjin", true, true, true),
            StoryPage.After, "huangjin", StoryReason.TemporaryLetter, true, false, false, false, "预览黄巾临时回信");
        Expect(StoryProgress.ResolveResult(SnapshotOf("00000"), full, "hulao", true, true, true),
            StoryPage.None, null, StoryReason.None, false, false, false, false, "预览拒绝他关临时回信");

        // 预览模式帅帐只认黄巾，不暴露整卷结局。
        Expect(StoryProgress.ResolveHub(full, "finale", true),
            StoryPage.After, "huangjin", StoryReason.PreviewChapter, false, false, false, false, "预览帅帐全通也只到黄巾");
        Expect(StoryProgress.ResolveHub(SnapshotOf("02222"), null, true),
            StoryPage.Prologue, null, StoryReason.PrologueNewGame, false, false, false, false, "预览其他关成绩不露出黄巾");
    }

    private static void TestUnknownTemporaryAndReplay()
    {
        StorySnapshot all = SnapshotOf("22222");
        string[] unknown = { null, "", "boss_lv_bu", "Huangjin", "finale2", "drill" };
        for (int i = 0; i < unknown.Length; i++)
        {
            Expect(StoryProgress.ResolveResult(all, all, unknown[i], true, false, false),
                StoryPage.None, null, StoryReason.None, false, false, false, false, "未知 ID " + (unknown[i] ?? "<null>"));
            Expect(StoryProgress.ResolveResult(all, all, unknown[i], true, true, false),
                StoryPage.None, null, StoryReason.None, false, false, false, false, "未知 ID 不接受临时态");
        }

        // 重复回调：同一对前后态重复判定结果相同；用已解锁后的状态再回调不会重复解锁。
        StoryDestination first = StoryProgress.ResolveResult(SnapshotOf("22202"), all, "chibi", true, false, false);
        StoryDestination second = StoryProgress.ResolveResult(SnapshotOf("22202"), all, "chibi", true, false, false);
        Expect(second, first.Page, first.LevelId, first.Reason, false, false, true, true, "同局重复回调");
        Expect(StoryProgress.ResolveResult(all, all, "chibi", true, false, false),
            StoryPage.After, "chibi", StoryReason.ReviewAfter, false, false, false, false, "已解锁后重复回调");
        Expect(StoryProgress.ResolveResult(all, all, "finale", true, false, false),
            StoryPage.After, "finale", StoryReason.ReviewAfter, false, false, false, false, "终章后再胜终局只回看");
        Expect(StoryProgress.ResolveResult(all, all, "huangjin", false, false, false),
            StoryPage.After, "huangjin", StoryReason.ReviewAfter, false, false, false, false, "全通后败局回看");

        // 败局：过去未通过看旧事，过去通过看旧信；已有完美未被覆盖。
        Expect(StoryProgress.ResolveResult(SnapshotOf("00000"), SnapshotOf("00000"), "guandu", false, false, false),
            StoryPage.Before, "guandu", StoryReason.BeforeOnDefeat, false, false, false, false, "未胜败局看旧事");
        Expect(StoryProgress.ResolveResult(SnapshotOf("02000"), SnapshotOf("02000"), "hulao", false, false, false),
            StoryPage.After, "hulao", StoryReason.ReviewAfter, false, false, false, false, "已胜败局回看旧信");
    }

    private static void TestBuildHygiene()
    {
        StorySnapshot empty = StoryProgress.Build(null, null);
        Require(empty.TokenCount == 0 && empty.MissingTokenIds.Count == 4 && empty.MissingPerfectIds.Count == 5,
            "空输入应得到空快照与固定缺项");
        Require(!empty.HasClear(null) && !empty.HasClear("") && !empty.HasClear("unknown"), "空快照不识别未知 ID");
        Require(!empty.HasPerfect(null) && !empty.HasPerfect("huangjin"), "空快照无完美");

        var cleared = new List<string> { "huangjin", "huangjin", "unknown", null, "finale", "Huangjin" };
        var perfect = new List<string> { "huangjin", "huangjin", "hulao", "unknown", null };
        StorySnapshot built = StoryProgress.Build(cleared, perfect);
        Require(built.HasClear("huangjin") && built.HasClear("finale"), "应保留有效通关 ID");
        Require(!built.HasClear("unknown") && !built.HasClear("Huangjin") && !built.HasClear(null), "未知与空 ID 应忽略");
        Require(built.HasPerfect("huangjin"), "已通关且列出的完美应保留");
        Require(!built.HasPerfect("hulao"), "完美孤条（未通关）应被过滤");
        Require(built.TokenCount == 1, "四件信物只计前四关，终局通关不计信物");
        Require(built.HasInterim && !built.HasEnding && !built.HasExtra, "仅通关终局应进入暂篇");
        Require(SameSequence(built.MissingTokenIds, "hulao", "guandu", "chibi"), "缺信物顺序应为固定顺序");
        Require(SameSequence(built.MissingPerfectIds, "hulao", "guandu", "chibi", "finale"), "缺完美应为五关中未完美者");

        cleared.Clear();
        cleared.Add("chibi");
        perfect.Clear();
        perfect.Add("finale");
        Require(!built.HasClear("chibi") && built.HasPerfect("huangjin"),
            "构造后修改外部列表不应改变快照");

        string[] clearedArray = { "guandu" };
        string[] perfectArray = { "guandu" };
        StorySnapshot fromArray = StoryProgress.Build(clearedArray, perfectArray);
        clearedArray[0] = "chibi";
        perfectArray[0] = "chibi";
        Require(fromArray.HasClear("guandu") && fromArray.HasPerfect("guandu") && !fromArray.HasClear("chibi"),
            "构造后修改外部数组不应改变快照");

        bool tokenListReadOnly = false;
        IList<string> tokenList = built.MissingTokenIds;
        try { tokenList[0] = "x"; }
        catch (NotSupportedException) { tokenListReadOnly = true; }
        catch (InvalidOperationException) { tokenListReadOnly = true; }
        Require(tokenListReadOnly, "MissingTokenIds 必须为只读集合");
        Require(SameSequence(built.MissingTokenIds, "hulao", "guandu", "chibi"), "尝试改写缺项失败后列表应保持不变");

        bool perfectListReadOnly = false;
        IList<string> perfectList = built.MissingPerfectIds;
        try { perfectList.Clear(); }
        catch (NotSupportedException) { perfectListReadOnly = true; }
        catch (InvalidOperationException) { perfectListReadOnly = true; }
        Require(perfectListReadOnly, "MissingPerfectIds 必须为只读集合");
        Require(built.MissingPerfectIds.Count == 4, "尝试清空缺完美失败后列表应保持不变");
    }

    private static void TestHubResolution()
    {
        Expect(StoryProgress.ResolveHub(null, null, false),
            StoryPage.Prologue, null, StoryReason.PrologueNewGame, false, false, false, false, "空档开书");
        Expect(StoryProgress.ResolveHub(SnapshotOf("00000"), "huangjin", false),
            StoryPage.Prologue, null, StoryReason.PrologueNewGame, false, false, false, false, "空档忽略未通关新信");

        Expect(StoryProgress.ResolveHub(SnapshotOf("10100"), null, false),
            StoryPage.After, "guandu", StoryReason.LastClearedChapter, false, false, false, false, "重启读固定顺序最后通关");
        Expect(StoryProgress.ResolveHub(SnapshotOf("10100"), "huangjin", false),
            StoryPage.After, "huangjin", StoryReason.LatestNewChapter, false, false, false, false, "本次新信优先于固定顺序");
        Expect(StoryProgress.ResolveHub(SnapshotOf("10100"), "hulao", false),
            StoryPage.After, "guandu", StoryReason.LastClearedChapter, false, false, false, false, "未通关新信应忽略");
        Expect(StoryProgress.ResolveHub(SnapshotOf("10100"), "unknown", false),
            StoryPage.After, "guandu", StoryReason.LastClearedChapter, false, false, false, false, "未知新信应忽略");

        Expect(StoryProgress.ResolveHub(SnapshotOf("10001"), "huangjin", false),
            StoryPage.Interim, "finale", StoryReason.InterimChapter, false, false, false, true, "终局已胜优先暂篇");
        Expect(StoryProgress.ResolveHub(SnapshotOf("11111"), "huangjin", false),
            StoryPage.Ending, "finale", StoryReason.EndingChapter, false, false, false, true, "五关已胜优先终章");
        Expect(StoryProgress.ResolveHub(SnapshotOf("22222"), "huangjin", false),
            StoryPage.Ending, "finale", StoryReason.EndingChapter, false, false, true, true, "全完美终章可另读番外");
        Expect(StoryProgress.ResolveHub(SnapshotOf("11110"), "chibi", false),
            StoryPage.After, "chibi", StoryReason.LatestNewChapter, false, false, false, false, "未到终局本次新信");
        Expect(StoryProgress.ResolveHub(SnapshotOf("11110"), null, false),
            StoryPage.After, "chibi", StoryReason.LastClearedChapter, false, false, false, false, "未到终局重启最后通关");

        // 回看读取不改变快照，重复调用一致。
        StorySnapshot fixedSnapshot = SnapshotOf("11110");
        StoryDestination a = StoryProgress.ResolveHub(fixedSnapshot, null, false);
        StoryDestination b = StoryProgress.ResolveHub(fixedSnapshot, null, false);
        Expect(b, a.Page, a.LevelId, a.Reason, false, false, false, false, "帅帐重复进入");
        Require(fixedSnapshot.HasClear("chibi") && fixedSnapshot.TokenCount == 4, "帅帐解析不应改写快照");
    }
}
