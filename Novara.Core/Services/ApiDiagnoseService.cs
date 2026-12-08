using System.Diagnostics;
using System.Net.Http;

namespace Novara.Services;

public enum ApiDiagItemStatus { Pass, Warn, Fail, Skip }

public sealed class ApiDiagItem
{
    public string Key { get; set; } = "";
    public ApiDiagItemStatus Status { get; set; }
    public string Summary { get; set; } = "";
    public string Evidence { get; set; } = "";
}

public sealed class ApiDiagnoseReport
{
    public bool Reachable { get; set; }
    public ApiProbeStatus ReachabilityStatus { get; set; } = ApiProbeStatus.Unknown;
    public string Vendor { get; set; } = "generic";
    public string Protocol { get; set; } = "";
    public string Endpoint { get; set; } = "";
    public string ReachabilityDetail { get; set; } = "";
    public string Model { get; set; } = "";
    public string? ModelReturned { get; set; }
    public System.Collections.Generic.Dictionary<string, string> MetadataHeaders { get; set; } = new();
    public string? BalanceInfer { get; set; }
    public string? BalanceError { get; set; }
    public string? RawErrorBody { get; set; }
    public long LatencyMs { get; set; }
    public long? TtftMs { get; set; }
    public double? TokensPerSecond { get; set; }
    public int TokensConsumed { get; set; }
    public System.Collections.Generic.List<ApiDiagItem> Items { get; set; } = new();
}

public static class ApiDiagnoseService
{
    public const string ItemReachability = "reachability";
    public const string ItemBalance = "balance";
    public const string ItemMetadata = "metadata";
    public const string ItemLatency = "latency";






    public static bool ShouldShortCircuit(ApiProbeStatus status, string? detail)
    {



        if (status == ApiProbeStatus.InvalidKey) return true;

        if (status == ApiProbeStatus.NetworkError && !string.Equals(detail, "timeout", System.StringComparison.Ordinal)) return true;
        return false;
    }


    public static string? InferBalanceFromChat(ApiChatResult chat)
    {
        if (chat.Ok) return "ok";
        if (chat.Status == ApiProbeStatus.InsufficientQuota) return "quota";

        return "unknown";
    }


    public static string? FirstModelOrNull(string[]? models)
    {
        if (models == null) return null;
        foreach (var m in models)
            if (!string.IsNullOrWhiteSpace(m)) return m.Trim();
        return null;
    }





    public static async System.Threading.Tasks.Task<ApiDiagnoseReport> DiagnoseAsync(
        string? url, string? key, string? model,
        System.Threading.CancellationToken ct = default, HttpMessageHandler? handler = null)
    {
        var activity = NetworkActivityService.Begin("NetActivity_Kind_Diagnose", url ?? "");
        bool activityOk = false;
        try { var r = await DiagnoseAsyncCore(url, key, model, ct, handler); activityOk = r.Reachable; return r; }
        finally { NetworkActivityService.End(activity, activityOk); }
    }

    private static async System.Threading.Tasks.Task<ApiDiagnoseReport> DiagnoseAsyncCore(
        string? url, string? key, string? model,
        System.Threading.CancellationToken ct = default, HttpMessageHandler? handler = null)
    {
        var sw = Stopwatch.StartNew();
        var report = new ApiDiagnoseReport();


        if (!ApiChatClient.ValidateUrl(url))
        {
            report.ReachabilityDetail = "invalid-url";
            FillShortCircuit(report, ApiProbeStatus.Unknown, "invalid-url", sw);
            return report;
        }
        if (string.IsNullOrWhiteSpace(key))
        {
            report.ReachabilityDetail = "missing-key";
            FillShortCircuit(report, ApiProbeStatus.Unknown, "missing-key", sw);
            return report;
        }


        var probe = await ApiProbeService.ProbeAsync(url, key, ct, handler, recordActivity: false);
        report.Vendor = probe.Vendor;
        report.Protocol = probe.Protocol;
        report.Endpoint = probe.Endpoint;

        if (ShouldShortCircuit(probe.Status, probe.Detail))
        {
            report.ReachabilityDetail = probe.Detail;
            FillShortCircuit(report, probe.Status, probe.Detail, sw);
            return report;
        }


        report.Model = !string.IsNullOrWhiteSpace(model) ? model.Trim() : FirstModelOrNull(probe.Models) ?? "";
        var modelsOk = probe.Status == ApiProbeStatus.Success;

        if (report.Model.Length == 0)
        {

            if (IsReachableStatus(probe.Status))
            {
                FillReachableBlocked(report, probe.Status, probe.Detail);
                report.LatencyMs = probe.LatencyMs;
                return report;
            }

            report.Reachable = modelsOk;
            report.ReachabilityStatus = modelsOk ? ApiProbeStatus.Success : probe.Status;
            report.ReachabilityDetail = modelsOk ? "" : probe.Detail;
            report.Items.Add(new ApiDiagItem { Key = ItemReachability, Status = modelsOk ? ApiDiagItemStatus.Pass : ApiDiagItemStatus.Fail, Summary = modelsOk ? "ok" : "unreachable", Evidence = probe.Detail });
            report.Items.Add(new ApiDiagItem { Key = ItemBalance, Status = ApiDiagItemStatus.Skip, Summary = "no-model" });
            report.Items.Add(new ApiDiagItem { Key = ItemMetadata, Status = ApiDiagItemStatus.Skip, Summary = "no-model" });
            report.Items.Add(new ApiDiagItem { Key = ItemLatency, Status = ApiDiagItemStatus.Skip, Summary = "no-model" });
            report.LatencyMs = probe.LatencyMs;
            return report;
        }






        var minimalMaxTokens = ApiChatClient.IsReasoningModel(report.Model) ? 16 : 1;
        var chatReq = new ApiChatRequest { Model = report.Model, Prompt = "hi", MaxTokens = minimalMaxTokens, Stream = false, ModelsEndpoint = modelsOk ? probe.Endpoint : null };
        var chat = await ApiChatClient.ChatAsync(url, key, chatReq, ct, handler);

        if (chat.Ok)
        {
            report.Reachable = true;
            report.ReachabilityStatus = ApiProbeStatus.Success;
            report.BalanceInfer = "ok";
            report.ModelReturned = chat.ModelReturned;
            report.MetadataHeaders = chat.Headers;
            report.TokensConsumed = ApiChatClient.SaturatingAdd(report.TokensConsumed, chat.Usage.HasUsage ? chat.Usage.TotalTokens : 0);
            report.Items.Add(new ApiDiagItem { Key = ItemReachability, Status = ApiDiagItemStatus.Pass, Summary = "ok", Evidence = modelsOk ? "models+chat" : "chat" });
            report.Items.Add(new ApiDiagItem { Key = ItemBalance, Status = ApiDiagItemStatus.Pass, Summary = "ok" });
        }
        else if (chat.Status == ApiProbeStatus.InsufficientQuota)
        {
            report.Reachable = true;
            report.ReachabilityStatus = ApiProbeStatus.Success;
            report.BalanceInfer = "quota";
            report.BalanceError = chat.Detail;
            report.RawErrorBody = chat.RawBody;
            report.Items.Add(new ApiDiagItem { Key = ItemReachability, Status = ApiDiagItemStatus.Pass, Summary = "ok" });
            report.Items.Add(new ApiDiagItem { Key = ItemBalance, Status = ApiDiagItemStatus.Warn, Summary = "quota", Evidence = chat.Detail });
        }
        else if (modelsOk)
        {

            report.Reachable = true;
            report.ReachabilityStatus = ApiProbeStatus.Success;
            report.BalanceInfer = "unknown";
            report.BalanceError = chat.Detail;
            report.RawErrorBody = chat.RawBody;
            report.Items.Add(new ApiDiagItem { Key = ItemReachability, Status = ApiDiagItemStatus.Pass, Summary = "ok" });
            report.Items.Add(new ApiDiagItem { Key = ItemBalance, Status = ApiDiagItemStatus.Warn, Summary = "unknown", Evidence = chat.Detail });
        }
        else
        {

            ApiProbeStatus? blockedStatus = IsReachableStatus(probe.Status) ? probe.Status
                                          : IsReachableStatus(chat.Status) ? chat.Status
                                          : (ApiProbeStatus?)null;
            if (blockedStatus.HasValue)
            {
                report.ReachabilityDetail = !string.IsNullOrEmpty(probe.Detail) ? probe.Detail : chat.Detail;
                FillReachableBlocked(report, blockedStatus.Value, report.ReachabilityDetail);
                report.LatencyMs = chat.LatencyMs;
                return report;
            }

            report.ReachabilityDetail = chat.Detail;
            FillShortCircuit(report, chat.Status, chat.Detail, sw);
            return report;
        }


        bool hasMeta = !string.IsNullOrEmpty(report.ModelReturned) || report.MetadataHeaders.Count > 0;
        report.Items.Add(new ApiDiagItem
        {
            Key = ItemMetadata,
            Status = hasMeta ? ApiDiagItemStatus.Pass : ApiDiagItemStatus.Warn,
            Summary = hasMeta ? "ok" : "missing",
            Evidence = report.ModelReturned ?? ""
        });


        var protocol = ApiChatClient.DetectProtocol(report.Vendor, url);
        report.LatencyMs = chat.LatencyMs;
        if (protocol == ApiChatProtocol.OpenAI)
        {
            var streamReq = new ApiChatRequest { Model = report.Model, Prompt = "hi", MaxTokens = minimalMaxTokens, Stream = true, ModelsEndpoint = modelsOk ? probe.Endpoint : null };
            var s = await ApiChatClient.ChatAsync(url, key, streamReq, ct, handler);
            if (s.Ok)
            {
                report.TtftMs = s.TtftMs;
                report.TokensPerSecond = s.TokensPerSecond;
                report.LatencyMs = s.LatencyMs;
                report.TokensConsumed = ApiChatClient.SaturatingAdd(report.TokensConsumed, s.Usage.HasUsage ? s.Usage.TotalTokens : 0);
                report.Items.Add(new ApiDiagItem { Key = ItemLatency, Status = ApiDiagItemStatus.Pass, Summary = "ok" });
            }
            else
            {
                report.Items.Add(new ApiDiagItem { Key = ItemLatency, Status = ApiDiagItemStatus.Skip, Summary = "stream-failed", Evidence = s.Detail });
            }
        }
        else
        {

            report.Items.Add(new ApiDiagItem { Key = ItemLatency, Status = ApiDiagItemStatus.Warn, Summary = "no-ttft" });
        }

        return report;
    }

    private static void FillShortCircuit(ApiDiagnoseReport report, ApiProbeStatus status, string detail, Stopwatch sw)
    {
        report.Reachable = false;
        report.ReachabilityStatus = status;
        report.Items.Add(new ApiDiagItem { Key = ItemReachability, Status = ApiDiagItemStatus.Fail, Summary = "unreachable", Evidence = detail });
        report.Items.Add(new ApiDiagItem { Key = ItemBalance, Status = ApiDiagItemStatus.Skip, Summary = "unreachable" });
        report.Items.Add(new ApiDiagItem { Key = ItemMetadata, Status = ApiDiagItemStatus.Skip, Summary = "unreachable" });
        report.Items.Add(new ApiDiagItem { Key = ItemLatency, Status = ApiDiagItemStatus.Skip, Summary = "unreachable" });
        report.LatencyMs = sw.ElapsedMilliseconds;
    }


    public static bool IsReachableStatus(ApiProbeStatus status)
        => status is ApiProbeStatus.RateLimited or ApiProbeStatus.InsufficientQuota or ApiProbeStatus.Permission;

    private static string ReachableSummary(ApiProbeStatus status) => status switch
    {
        ApiProbeStatus.RateLimited => "rate-limited",
        ApiProbeStatus.InsufficientQuota => "quota",
        ApiProbeStatus.Permission => "permission",
        _ => "reachable",
    };



    private static void FillReachableBlocked(ApiDiagnoseReport report, ApiProbeStatus status, string detail)
    {
        report.Reachable = true;
        report.ReachabilityStatus = status;
        report.ReachabilityDetail = detail;
        report.BalanceInfer = "unknown";
        report.BalanceError = detail;
        report.Items.Add(new ApiDiagItem { Key = ItemReachability, Status = ApiDiagItemStatus.Warn, Summary = ReachableSummary(status), Evidence = detail });
        report.Items.Add(new ApiDiagItem { Key = ItemBalance, Status = ApiDiagItemStatus.Warn, Summary = "unknown", Evidence = detail });
        report.Items.Add(new ApiDiagItem { Key = ItemMetadata, Status = ApiDiagItemStatus.Skip, Summary = "blocked" });
        report.Items.Add(new ApiDiagItem { Key = ItemLatency, Status = ApiDiagItemStatus.Skip, Summary = "blocked" });
    }
}
