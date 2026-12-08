using Novara.Services;
using System.Net;
using System.Text;
using Xunit;

namespace Novara.Tests;



public class ApiProbeRefactorTests
{


    [Theory]
    [InlineData("https://api.x.com/v1/chat/completions", "https://api.x.com/v1")]
    [InlineData("https://api.x.com/v1/completions", "https://api.x.com/v1")]
    [InlineData("https://api.x.com/v1/Chat/Completions", "https://api.x.com/v1")]
    [InlineData("https://api.x.com/v1", "https://api.x.com/v1")]
    [InlineData("https://api.x.com/", "https://api.x.com/")]
    public void NormalizeBaseUrl_StripsKnownCompletionTails(string input, string expected)
    {
        Assert.Equal(expected, ApiProbeService.NormalizeBaseUrl(input));
    }



    [Theory]
    [InlineData("sk-ant-api03-xxx", "Anthropic")]
    [InlineData("AIzaSyXXX", "Google Gemini")]
    [InlineData("gsk_XXX", "Groq")]
    [InlineData("xai-XXX", "xAI Grok")]
    [InlineData("sk-or-v1-XXX", "OpenRouter")]
    [InlineData("sk-proj-XXX", "OpenAI")]
    [InlineData("sk-svcacct-XXX", "OpenAI")]
    [InlineData("sk-admin-XXX", "OpenAI")]
    [InlineData("bce-v3/ALTAK-XXX", "Qianfan")]
    public void SuggestVendorForKey_KnownPrefixes_MapToVendor(string key, string vendor)
    {
        Assert.Equal(vendor, ApiProbeService.SuggestVendorForKey(key));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("sk-generic-openai-style")]
    [InlineData("sk-antx-not-quite")]
    public void SuggestVendorForKey_UnknownOrMissing_ReturnsNull(string? key)
    {
        Assert.Null(ApiProbeService.SuggestVendorForKey(key));
    }



    [Fact]
    public void IsValidModelsBody_RootArray_IsAccepted()
    {
        Assert.True(ApiProbeService.IsValidModelsBody("""[{"id":"m1"},{"id":"m2"}]""", "data"));
        Assert.True(ApiProbeService.IsValidModelsBody("[]", "data"));
    }

    [Fact]
    public void IsValidModelsBody_NamedFieldArray_IsAccepted_AndNonArrayRejected()
    {
        Assert.True(ApiProbeService.IsValidModelsBody("{\"data\":[{\"id\":\"m\"}]}", "data"));
        Assert.False(ApiProbeService.IsValidModelsBody("{\"error\":{\"message\":\"nope\"}}", "data"));
        Assert.False(ApiProbeService.IsValidModelsBody("not json", "data"));
    }

    [Fact]
    public void ExtractModels_RootArrayObjectsAndStrings_BothExtracted()
    {
        var models = ApiProbeService.ExtractModels("""["a-model",{"id":"b-model"}]""", "data");
        Assert.Equal(new[] { "a-model", "b-model" }, models);
    }



    [Theory]
    [InlineData("https://api.mistral.ai/v1", "Mistral")]
    [InlineData("https://api.x.ai/v1", "xAI Grok")]
    [InlineData("https://api.siliconflow.cn", "SiliconFlow")]
    [InlineData("https://api.stepfun.com/v1", "StepFun")]
    [InlineData("https://api.lingyiwanwu.com/v1", "Yi")]
    [InlineData("https://api.deepinfra.com/v1/openai", "DeepInfra")]
    [InlineData("https://api.fireworks.ai/inference/v1", "Fireworks")]
    [InlineData("https://integrate.api.nvidia.com/v1", "NVIDIA NIM")]
    [InlineData("https://api.cohere.com", "Cohere")]
    [InlineData("https://qianfan.baidubce.com/v2", "Qianfan")]
    public void RecognizeVendor_NewMatrixEntries_Recognized(string url, string vendor)
    {
        var (v, _, endpoint, _) = ApiProbeService.RecognizeVendor(url);
        Assert.Equal(vendor, v);
        Assert.False(string.IsNullOrEmpty(endpoint));
    }

    [Fact]
    public void RecognizeVendor_QianfanBaseWithV2Suffix_DoesNotDuplicatePath()
    {
        var (_, _, endpoint, _) = ApiProbeService.RecognizeVendor("https://qianfan.baidubce.com/v2");
        Assert.Equal("https://qianfan.baidubce.com/v2/models", endpoint);
    }

    [Fact]
    public void RecognizeVendor_ZhipuBaseWithPaasSuffix_DoesNotDuplicatePath()
    {
        var (_, _, endpoint, _) = ApiProbeService.RecognizeVendor("https://open.bigmodel.cn/api/paas/v4");
        Assert.Equal("https://open.bigmodel.cn/api/paas/v4/models", endpoint);
    }



    [Theory]
    [InlineData("localhost:11434", "http://localhost:11434")]
    [InlineData("127.0.0.1", "http://127.0.0.1")]
    [InlineData("[::1]:8080", "http://[::1]:8080")]
    [InlineData("api.openai.com", "https://api.openai.com")]
    [InlineData("api.openai.com/v1", "https://api.openai.com/v1")]
    [InlineData("https://api.x.com", "https://api.x.com")]
    [InlineData("//evil.com", "//evil.com")]
    public void EnsureScheme_LocalHttp_RemoteHttps_ExistingUntouched(string input, string expected)
    {
        Assert.Equal(expected, ApiProbeService.EnsureScheme(input));
    }

    [Fact]
    public void RecognizeVendor_Localhost_ShowsLocalService()
    {
        var (vendor, auth, endpoint, field) = ApiProbeService.RecognizeVendor("http://localhost:11434");
        Assert.Equal("本地服务", vendor);
        Assert.Equal("none", auth);
        Assert.Equal("http://localhost:11434/api/tags", endpoint);
        Assert.Equal("models", field);
    }

    [Fact]
    public void RecognizeVendor_ArkBaseWithApiV3Suffix_DoesNotDuplicatePath()
    {
        var (vendor, _, endpoint, _) = ApiProbeService.RecognizeVendor("https://ark.cn-beijing.volces.com/api/v3");
        Assert.Equal("火山方舟 Ark", vendor);
        Assert.Equal("https://ark.cn-beijing.volces.com/api/v3/models", endpoint);
    }



    [Fact]
    public async Task ProbeAsync_Anthropic_SendsVersionHeader_AndModelListLimit()
    {
        var seen = new List<HttpRequestMessage>();
        var handler = new StubHandler(req =>
        {
            seen.Add(req);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"data":[{"id":"claude-3-5-sonnet"}]}""", Encoding.UTF8, "application/json")
            };
        });

        var report = await ApiProbeService.ProbeAsync("https://api.anthropic.com", "sk-ant-test", handler: handler, recordActivity: false);

        Assert.Equal(ApiProbeStatus.Success, report.Status);
        var req = Assert.Single(seen);
        Assert.True(req.Headers.TryGetValues("anthropic-version", out var version));
        Assert.Equal("2023-06-01", Assert.Single(version));
        Assert.True(req.Headers.Contains("x-api-key"));
        Assert.Contains("limit=1000", req.RequestUri!.Query);
    }

    [Fact]
    public async Task ProbeAsync_OpenAi_DoesNotSendAnthropicHeaderOrLimit()
    {
        var seen = new List<HttpRequestMessage>();
        var handler = new StubHandler(req =>
        {
            seen.Add(req);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"data":[{"id":"gpt-4o"}]}""", Encoding.UTF8, "application/json")
            };
        });

        var report = await ApiProbeService.ProbeAsync("https://api.openai.com", "sk-test", handler: handler, recordActivity: false);

        Assert.Equal(ApiProbeStatus.Success, report.Status);
        var req = Assert.Single(seen);
        Assert.False(req.Headers.Contains("anthropic-version"));
        Assert.DoesNotContain("limit=1000", req.RequestUri!.Query);
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _responder;
        public StubHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) => _responder = responder;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
            => Task.FromResult(_responder(request));
    }
}


public class CsvExportEscapeTests
{
    private static string ExportOne(Novara.Models.MemoEntry entry)
        => CsvImportExportService.ExportMemoEntriesToCsv(
            new List<Novara.Models.MemoEntry> { entry },
            new List<Novara.Models.MemoGroup>());

    [Fact]
    public void LeadingEquals_GetsQuotePrefix()
    {
        var e = new Novara.Models.MemoEntry { Type = "自定义", Name = "=HYPERLINK(\"http://evil\")" };
        var csv = ExportOne(e);
        Assert.Contains("'=HYPERLINK", csv, StringComparison.Ordinal);
        Assert.DoesNotContain("\n=HYPERLINK", csv, StringComparison.Ordinal);
    }

    [Fact]
    public void LeadingAtPlusMinus_AlsoPrefixed()
    {
        foreach (var prefix in new[] { "@cmd", "+1", "-2" })
        {
            var e = new Novara.Models.MemoEntry { Type = "自定义", Name = prefix };
            var csv = ExportOne(e);
            Assert.Contains("'" + prefix, csv, StringComparison.Ordinal);
        }
    }
}
