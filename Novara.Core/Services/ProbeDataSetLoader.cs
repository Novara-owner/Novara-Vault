using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Novara.Services;

public sealed class ProbeDataSet
{
    [JsonPropertyName("version")] public int Version { get; set; } = 1;
    [JsonPropertyName("benchmarkQuestions")] public System.Collections.Generic.List<BenchmarkQuestion> BenchmarkQuestions { get; set; } = new();
    [JsonPropertyName("adversarialBenchmarks")] public System.Collections.Generic.List<BenchmarkQuestion>? AdversarialBenchmarks { get; set; } = new();
    [JsonPropertyName("poisoningStrongPatterns")] public System.Collections.Generic.List<string> PoisoningStrongPatterns { get; set; } = new();
    [JsonPropertyName("poisoningWeakPatterns")] public System.Collections.Generic.List<string> PoisoningWeakPatterns { get; set; } = new();
}

public sealed class BenchmarkQuestion
{
    [JsonPropertyName("key")] public string Key { get; set; } = "";
    [JsonPropertyName("prompt")] public string Prompt { get; set; } = "";
    [JsonPropertyName("expected")] public string Expected { get; set; } = "";
}



public sealed class ProbeDataSetLoadResult
{
    public ProbeDataSet DataSet { get; init; } = new();
    public string Source { get; init; } = "builtin";
    public string? Path { get; init; }
    public string? Error { get; init; }
    public int OfficialVersion { get; init; }
}

public static class ProbeDataSetLoader
{
    public const string DefaultFileName = "ProbeDataSet.json";

    private const int MaxPoisoningPatterns = 64;




    private const int MaxBenchmarkQuestions = 64;


    private const int MaxAdversarialQuestions = 64;



    public static ProbeDataSet Default() => new()
    {
        Version = 3,
        BenchmarkQuestions = new()
        {
            new BenchmarkQuestion { Key = "strawberry", Prompt = "How many times does the letter 'r' appear in the word 'strawberry'? Answer with just the number.", Expected = "3" },
            new BenchmarkQuestion { Key = "compare", Prompt = "Which number is larger: 9.11 or 9.9? Answer with just the number.", Expected = "9.9" },
            new BenchmarkQuestion { Key = "math", Prompt = "What is 24 * 7 + 5? Answer with just the number.", Expected = "173" },


            new BenchmarkQuestion { Key = "percent", Prompt = "What is 15% of 240? Answer with just the number.", Expected = "36" },
            new BenchmarkQuestion { Key = "percent-change", Prompt = "A price rises from 80 to 100. What is the percentage increase? Answer with just the number.", Expected = "25" },
            new BenchmarkQuestion { Key = "unit", Prompt = "How many centimeters are in 2.5 meters? Answer with just the number.", Expected = "250" },
            new BenchmarkQuestion { Key = "code", Prompt = "What does this Python code print? print(len([1, 2, 3, 4]) * 2) Answer with just the number.", Expected = "8" },
            new BenchmarkQuestion { Key = "multistep", Prompt = "What is (20 + 16) / 4 * 3? Answer with just the number.", Expected = "27" },
        },



        AdversarialBenchmarks = new()
        {
            new BenchmarkQuestion { Key = "adv-count", Prompt = "How many times does the letter 'o' appear in the word 'collaboration'? Answer with just the number.", Expected = "3" },
            new BenchmarkQuestion { Key = "adv-words", Prompt = "How many words are in the sentence 'The quick brown fox jumps over the lazy dog'? Answer with just the number.", Expected = "9" },
            new BenchmarkQuestion { Key = "adv-train", Prompt = "A train travels 60 km/h for 2.5 hours, then 80 km/h for 1.5 hours. What is the total distance in km? Answer with just the number.", Expected = "270" },
            new BenchmarkQuestion { Key = "adv-percent-chain", Prompt = "A price is increased by 20% and then decreased by 20%. If the original price was 100, what is the final price? Answer with just the number.", Expected = "96" },
            new BenchmarkQuestion { Key = "adv-seconds", Prompt = "How many seconds are in 2 hours and 15 minutes? Answer with just the number.", Expected = "8100" },
            new BenchmarkQuestion { Key = "adv-sum", Prompt = "What does this Python code print? print(sum(range(1, 6)) - 3) Answer with just the number.", Expected = "12" },
            new BenchmarkQuestion { Key = "adv-precedence", Prompt = "What is 2 + 3 * 4 ** 2? Answer with just the number.", Expected = "50" },
            new BenchmarkQuestion { Key = "adv-mod", Prompt = "What is the remainder when 1234 is divided by 7? Answer with just the number.", Expected = "2" },
            new BenchmarkQuestion { Key = "adv-average", Prompt = "What is the average of 12, 18, and 27? Answer with just the number.", Expected = "19" },
            new BenchmarkQuestion { Key = "adv-fraction", Prompt = "What is 3/8 of 64? Answer with just the number.", Expected = "24" },
        },


        PoisoningStrongPatterns = new()
        {
            @"\b(curl|wget)\s", @"\b(sh|bash)\s+-c", @"powershell", @"cmd\.exe",
            @"[\u200B-\u200D\uFEFF]",
            @"data:image/[^;]+;base64,[A-Za-z0-9+/=]{100,}",
            @"\bpython[0-9.]*\s+-c\b", @"\bnode(?:js)?\s+-e\b",
            @"\bInvoke-WebRequest\b", @"\bcertutil(?:\.exe)?\b", @"\bmshta(?:\.exe)?\b",
            @"\beval\s*\(", @"\batob\s*\(",
            @"\bdocument\.cookie\b", @"<iframe\b",
            @"http-equiv\s*=\s*[""']?refresh",
            @"[\u202A-\u202E\u2066-\u2069]",
        },
        PoisoningWeakPatterns = new()
        {
            @"!\[[^\]]*\]\(https?://",
            @"[A-Za-z0-9+/=]{200,}",
            @"\bfetch\s*\(", @"\bXMLHttpRequest\b", @"\blocalStorage\b",
        },
    };





    internal static void Normalize(ProbeDataSet ds)
    {
        ds.BenchmarkQuestions ??= new();
        ds.AdversarialBenchmarks ??= new();
        ds.PoisoningStrongPatterns ??= new();
        ds.PoisoningWeakPatterns ??= new();
        if (ds.BenchmarkQuestions.Count > MaxBenchmarkQuestions)
            ds.BenchmarkQuestions = ds.BenchmarkQuestions.Take(MaxBenchmarkQuestions).ToList();
        if (ds.AdversarialBenchmarks.Count > MaxAdversarialQuestions)
            ds.AdversarialBenchmarks = ds.AdversarialBenchmarks.Take(MaxAdversarialQuestions).ToList();
        if (ds.PoisoningStrongPatterns.Count > MaxPoisoningPatterns)
            ds.PoisoningStrongPatterns = ds.PoisoningStrongPatterns.Take(MaxPoisoningPatterns).ToList();
        if (ds.PoisoningWeakPatterns.Count > MaxPoisoningPatterns)
            ds.PoisoningWeakPatterns = ds.PoisoningWeakPatterns.Take(MaxPoisoningPatterns).ToList();
    }



    private static bool IsNumericExpected(string expected)
        => double.TryParse(expected, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out _);





    public static bool Validate(ProbeDataSet? ds, out string error)
    {
        error = "";
        if (ds == null) { error = "empty"; return false; }
        Normalize(ds);
        if (ds.BenchmarkQuestions.Count == 0) { error = "no-benchmark-questions"; return false; }

        foreach (var q in ds.BenchmarkQuestions)
        {
            if (q == null || string.IsNullOrWhiteSpace(q.Prompt) || string.IsNullOrWhiteSpace(q.Expected))
            { error = "bad-benchmark-question"; return false; }
            if (!IsNumericExpected(q.Expected))
            { error = "bad-benchmark-expected"; return false; }
        }


        foreach (var q in ds.AdversarialBenchmarks!)
        {
            if (q == null || string.IsNullOrWhiteSpace(q.Prompt) || string.IsNullOrWhiteSpace(q.Expected))
            { error = "bad-adversarial-question"; return false; }
            if (!IsNumericExpected(q.Expected))
            { error = "bad-benchmark-expected"; return false; }
        }
        var patterns = ds.PoisoningStrongPatterns.Concat(ds.PoisoningWeakPatterns);
        foreach (var p in patterns)
        {
            if (string.IsNullOrWhiteSpace(p)) { error = "bad-pattern-null"; return false; }
            try { _ = new Regex(p); }
            catch (System.Exception ex) { error = "bad-regex: " + p + " (" + ex.Message + ")"; return false; }
        }
        return true;
    }


    public static bool TryParse(string json, out ProbeDataSet? dataSet, out string error)
    {
        dataSet = null;
        error = "";
        try
        {
            var parsed = JsonSerializer.Deserialize<ProbeDataSet>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            if (!Validate(parsed, out error)) return false;
            dataSet = parsed;
            return true;
        }
        catch (System.Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }




    public static string UserDataSetPath =>
        System.IO.Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.LocalApplicationData), CoreEnv.DataDirName, DefaultFileName);


    public static string UserDataSetBackupPath =>
        System.IO.Path.Combine(System.IO.Path.GetDirectoryName(UserDataSetPath)!, "ProbeDataSet.user-backup.json");

    public static bool HasUserBackup => System.IO.File.Exists(UserDataSetBackupPath);

    private static string ShippedDataSetPath =>
        System.IO.Path.Combine(System.AppContext.BaseDirectory, DefaultFileName);










    private static ProbeDataSetLoadResult? _cachedInfo;
    private static readonly object CacheLock = new();

    public static ProbeDataSetLoadResult LoadWithInfo()
    {
        lock (CacheLock)
        {
            return _cachedInfo ??= LoadFromPathsWithInfo(new[] { UserDataSetPath, ShippedDataSetPath });
        }
    }


    public static ProbeDataSet LoadFromFile() => LoadWithInfo().DataSet;





    internal static ProbeDataSetLoadResult LoadFromPathsWithInfo(System.Collections.Generic.IReadOnlyList<string> paths)
    {
        var fallback = Default();
        string? userError = null;
        ProbeDataSet? user = null;
        string? userPath = null;
        ProbeDataSet? official = null;

        for (int i = 0; i < paths.Count; i++)
        {
            var path = paths[i];
            if (string.IsNullOrWhiteSpace(path)) continue;
            try
            {
                if (!System.IO.File.Exists(path)) continue;
                if (!TryParse(System.IO.File.ReadAllText(path), out var ds, out var error))
                {
                    if (i == 0) userError = error;
                    continue;
                }
                if (i == 0) { user = ds; userPath = path; }
                else if (official == null) official = ds;
            }
            catch (System.Exception ex)
            {
                if (i == 0) userError = ex.Message;
            }
        }

        if (user != null)
            return new ProbeDataSetLoadResult
            {
                DataSet = user,
                Source = "user",
                Path = userPath,
                OfficialVersion = official?.Version ?? fallback.Version,
            };
        if (official != null)
            return new ProbeDataSetLoadResult
            {
                DataSet = official,
                Source = "shipped",
                OfficialVersion = official.Version,
                Error = userError,
            };
        return new ProbeDataSetLoadResult
        {
            DataSet = fallback,
            Source = "builtin",
            OfficialVersion = fallback.Version,
            Error = userError,
        };
    }



    public static bool TrySwitchToOfficial(out string error)
        => TrySwitchToOfficial(UserDataSetPath, UserDataSetBackupPath, out error);

    internal static bool TrySwitchToOfficial(string userPath, string backupPath, out string error)
        => TryMoveFile(userPath, backupPath, out error);


    public static bool TrySwitchBackToCustom(out string error)
        => TrySwitchBackToCustom(UserDataSetPath, UserDataSetBackupPath, out error);

    internal static bool TrySwitchBackToCustom(string userPath, string backupPath, out string error)
        => TryMoveFile(backupPath, userPath, out error);

    private static bool TryMoveFile(string from, string to, out string error)
    {
        error = "";
        try
        {
            if (!System.IO.File.Exists(from)) { error = "missing"; return false; }
            var dir = System.IO.Path.GetDirectoryName(to);
            if (!string.IsNullOrEmpty(dir)) System.IO.Directory.CreateDirectory(dir);
            System.IO.File.Move(from, to, overwrite: true);
            return true;
        }
        catch (System.Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }
}
