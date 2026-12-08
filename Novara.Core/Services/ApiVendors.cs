using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace Novara.Services;

public sealed class ApiVendorEntry
{
    public IReadOnlyList<string> Hosts { get; init; } = Array.Empty<string>();
    public string Name { get; init; } = "";
    public string Auth { get; init; } = "bearer";
    public string Endpoint { get; init; } = "/v1/models";
    public string SuccessField { get; init; } = "data";
}

public sealed class ApiVendorTable
{
    public IReadOnlyList<ApiVendorEntry> Entries { get; }
    public string Source { get; }
    public int Version { get; }
    public IReadOnlyList<string> Errors { get; }

    internal ApiVendorTable(IReadOnlyList<ApiVendorEntry> entries, string source, int version,
        IReadOnlyList<string>? errors = null)
    {
        Entries = entries;
        Source = source;
        Version = version;
        Errors = errors ?? Array.Empty<string>();
    }


    public ApiVendorEntry? Resolve(string? host)
    {
        if (string.IsNullOrWhiteSpace(host)) return null;
        foreach (var entry in Entries)
            foreach (var h in entry.Hosts)
                if (host.Equals(h, StringComparison.OrdinalIgnoreCase)
                    || host.EndsWith("." + h, StringComparison.OrdinalIgnoreCase))
                    return entry;
        return null;
    }
}

public static class ApiVendors
{
    public const int BuiltinVersion = 1;
    public const int MaxEntries = 200;
    public const int MaxHostsPerEntry = 20;

    private static readonly string[] AuthKinds = { "bearer", "x-api-key", "api-key", "query", "none" };

    public static ApiVendorTable Builtin { get; } =
        new(BuildBuiltin(), "builtin", BuiltinVersion);

    private static readonly Lazy<ApiVendorTable> _current = new(LoadDefault, isThreadSafe: true);


    public static ApiVendorTable Current => _current.Value;

    public static string DefaultPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        CoreEnv.DataDirName, "ApiVendors.json");

    public static ApiVendorTable LoadDefault()
    {
        try
        {
            if (!File.Exists(DefaultPath)) return Builtin;
            return Load(File.ReadAllText(DefaultPath));
        }
        catch (Exception ex)
        {
            return WithErrors("file:" + ex.GetType().Name);
        }
    }


    public static ApiVendorTable Load(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return Builtin;

        JsonDocument doc;
        try { doc = JsonDocument.Parse(json); }
        catch (Exception ex) { return WithErrors("json:" + ex.GetType().Name); }

        using (doc)
        {
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return WithErrors("root:object-required");
            var version = root.TryGetProperty("version", out var v) && v.TryGetInt32(out var n) && n > 0
                ? n : BuiltinVersion;
            if (!root.TryGetProperty("vendors", out var vendors) || vendors.ValueKind != JsonValueKind.Array)
                return WithErrors("vendors:array-required");

            var errors = new List<string>();
            var user = new List<ApiVendorEntry>();
            var index = 0;
            foreach (var item in vendors.EnumerateArray())
            {
                index++;
                if (user.Count >= MaxEntries) { errors.Add("vendors:cap-" + MaxEntries); break; }
                var entry = ParseEntry(item, index, errors);
                if (entry != null) user.Add(entry);
            }
            if (user.Count == 0) return new ApiVendorTable(Builtin.Entries, "builtin", version, errors);
            return new ApiVendorTable(Merge(Builtin.Entries, user), "mixed", version, errors);
        }
    }

    private static ApiVendorTable WithErrors(params string[] errors)
        => new(Builtin.Entries, "builtin", BuiltinVersion, errors);

    private static ApiVendorEntry? ParseEntry(JsonElement item, int index, List<string> errors)
    {
        if (item.ValueKind != JsonValueKind.Object) { errors.Add($"#{index}:object-required"); return null; }

        var name = GetString(item, "name").Trim();
        var auth = GetString(item, "auth").Trim().ToLowerInvariant();
        var endpoint = GetString(item, "endpoint").Trim();
        var field = GetString(item, "successField").Trim();

        if (name.Length == 0 || name.Length > 80) { errors.Add($"#{index}:name"); return null; }
        if (Array.IndexOf(AuthKinds, auth) < 0) { errors.Add($"#{index}:auth"); return null; }
        if (!IsSafeEndpoint(endpoint)) { errors.Add($"#{index}:endpoint"); return null; }
        if (field.Length == 0 || field.Length > 40) { errors.Add($"#{index}:successField"); return null; }
        if (!item.TryGetProperty("hosts", out var hostsEl) || hostsEl.ValueKind != JsonValueKind.Array)
        { errors.Add($"#{index}:hosts"); return null; }

        var hosts = new List<string>();
        foreach (var h in hostsEl.EnumerateArray())
        {
            if (h.ValueKind != JsonValueKind.String) continue;
            var host = (h.GetString() ?? "").Trim().ToLowerInvariant();
            if (!IsSafeHost(host)) { errors.Add($"#{index}:host({host})"); continue; }
            if (!hosts.Contains(host, StringComparer.OrdinalIgnoreCase)) hosts.Add(host);
            if (hosts.Count >= MaxHostsPerEntry) break;
        }
        if (hosts.Count == 0) { errors.Add($"#{index}:hosts-empty"); return null; }

        return new ApiVendorEntry
        {
            Hosts = hosts,
            Name = name,
            Auth = auth,
            Endpoint = endpoint,
            SuccessField = field,
        };
    }


    private static bool IsSafeHost(string host)
    {
        if (host.Length == 0 || host.Length > 253) return false;
        if (host.StartsWith('.') || host.EndsWith('.')) return false;
        foreach (var c in host)
            if (!((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '-' || c == '.'))
                return false;
        return true;
    }


    private static bool IsSafeEndpoint(string endpoint)
    {
        if (endpoint.Length == 0 || endpoint.Length > 300) return false;
        if (!endpoint.StartsWith('/') || endpoint.StartsWith("//", StringComparison.Ordinal)) return false;
        if (endpoint.Contains("://", StringComparison.Ordinal)) return false;
        if (endpoint.Contains('\\')) return false;
        foreach (var c in endpoint)
            if (char.IsWhiteSpace(c)) return false;
        return true;
    }

    private static string GetString(JsonElement e, string name)
        => e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";


    private static List<ApiVendorEntry> Merge(IReadOnlyList<ApiVendorEntry> builtin, IReadOnlyList<ApiVendorEntry> user)
    {
        var map = new Dictionary<string, ApiVendorEntry>(StringComparer.OrdinalIgnoreCase);
        var order = new List<string>();
        foreach (var entry in builtin)
            foreach (var host in entry.Hosts)
            {
                if (!map.ContainsKey(host)) order.Add(host);
                map[host] = entry;
            }
        foreach (var entry in user)
            foreach (var host in entry.Hosts)
            {
                if (!map.ContainsKey(host)) order.Add(host);
                map[host] = entry;
            }

        var result = new List<ApiVendorEntry>(order.Count);
        foreach (var host in order)
        {
            var e = map[host];
            result.Add(new ApiVendorEntry
            {
                Hosts = new[] { host },
                Name = e.Name,
                Auth = e.Auth,
                Endpoint = e.Endpoint,
                SuccessField = e.SuccessField,
            });
        }
        return result;
    }

    private static ApiVendorEntry Entry(string name, string auth, string endpoint, string field, params string[] hosts)
        => new() { Hosts = hosts, Name = name, Auth = auth, Endpoint = endpoint, SuccessField = field };

    private static List<ApiVendorEntry> BuildBuiltin() => new()
    {
        Entry("OpenAI", "bearer", "/v1/models", "data", "api.openai.com"),
        Entry("OpenRouter", "bearer", "/api/v1/models", "data", "openrouter.ai"),
        Entry("Anthropic", "x-api-key", "/v1/models", "data", "api.anthropic.com"),
        Entry("Google Gemini", "query", "/v1beta/models", "models", "generativelanguage.googleapis.com"),
        Entry("Azure OpenAI", "api-key", "/openai/deployments?api-version=2024-02-01", "data", "openai.azure.com"),
        Entry("Groq", "bearer", "/openai/v1/models", "data", "api.groq.com"),
        Entry("Together", "bearer", "/v1/models", "data", "api.together.xyz"),
        Entry("Perplexity", "bearer", "/v1/models", "data", "api.perplexity.ai"),
        Entry("Zhipu", "bearer", "/api/paas/v4/models", "data", "bigmodel.cn"),
        Entry("Qwen", "bearer", "/compatible-mode/v1/models", "data", "dashscope.aliyuncs.com"),
        Entry("DeepSeek", "bearer", "/v1/models", "data", "api.deepseek.com"),
        Entry("Moonshot", "bearer", "/v1/models", "data", "api.moonshot.cn"),
        Entry("本地服务", "none", "/api/tags", "models", "localhost", "127.0.0.1", "[::1]"),        Entry("Mistral", "bearer", "/v1/models", "data", "api.mistral.ai"),
        Entry("xAI Grok", "bearer", "/v1/models", "data", "api.x.ai"),
        Entry("SiliconFlow", "bearer", "/v1/models", "data", "api.siliconflow.cn"),
        Entry("StepFun", "bearer", "/v1/models", "data", "api.stepfun.com"),
        Entry("Yi", "bearer", "/v1/models", "data", "api.lingyiwanwu.com"),
        Entry("DeepInfra", "bearer", "/v1/models", "data", "api.deepinfra.com"),
        Entry("Fireworks", "bearer", "/v1/models", "data", "api.fireworks.ai"),
        Entry("NVIDIA NIM", "bearer", "/v1/models", "data", "integrate.api.nvidia.com"),
        Entry("Cohere", "bearer", "/v1/models", "models", "api.cohere.com"),
        Entry("Qianfan", "bearer", "/v2/models", "data", "qianfan.baidubce.com"),
        Entry("Xiaomi MiMo", "api-key", "/v1/models", "data", "api.xiaomimimo.com", "token-plan-cn.xiaomimimo.com"),

        Entry("火山方舟 Ark", "bearer", "/api/v3/models", "data", "ark.cn-beijing.volces.com"),
        Entry("腾讯混元", "bearer", "/v1/models", "data", "api.hunyuan.cloud.tencent.com"),
        Entry("MiniMax", "bearer", "/v1/models", "data", "api.minimax.cn", "api.minimax.io"),
        Entry("百川", "bearer", "/v1/models", "data", "api.baichuan-ai.com"),
        Entry("商汤日日新", "bearer", "/compatible-mode/v2/models", "data", "api.sensenova.cn"),
        Entry("讯飞星火", "bearer", "/v1/models", "data", "spark-api-open.xf-yun.com"),
        Entry("Cerebras", "bearer", "/v1/models", "data", "api.cerebras.ai"),
        Entry("SambaNova", "bearer", "/v1/models", "data", "api.sambanova.ai"),
        Entry("Novita", "bearer", "/openai/v1/models", "data", "api.novita.ai"),
        Entry("Nebius", "bearer", "/v1/models", "data", "api.studio.nebius.com", "api.studio.nebius.ai"),
        Entry("Hyperbolic", "bearer", "/inference/v1/models", "data", "api.hyperbolic.ai"),
        Entry("Hyperbolic（旧域名）", "bearer", "/v1/models", "data", "api.hyperbolic.xyz"),
        Entry("Lambda", "bearer", "/v1/models", "data", "api.lambdalabs.com", "api.lambda.ai"),
        Entry("ModelScope", "bearer", "/v1/models", "data", "api-inference.modelscope.cn"),
        Entry("Gitee AI", "bearer", "/v1/models", "data", "ai.gitee.com"),
        Entry("PPIO", "bearer", "/openai/v1/models", "data", "api.ppio.com"),
        Entry("LongCat", "bearer", "/openai/v1/models", "data", "api.longcat.chat"),
    };
}
