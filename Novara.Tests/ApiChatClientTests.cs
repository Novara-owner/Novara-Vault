using Novara.Services;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using Xunit;

namespace Novara.Tests;


public class ApiChatClientTests
{


    [Theory]
    [InlineData("https://api.x.com/v1", true)]
    [InlineData("http://localhost:11434", true)]
    [InlineData("https://api.xiaomimimo.com/anthropic", true)]
    [InlineData("api.openai.com", true)]
    [InlineData("localhost:11434", true)]
    [InlineData("//evil.com/v1", false)]
    [InlineData("ftp://api.x.com", false)]
    [InlineData("file:///etc/passwd", false)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void ValidateUrl_OnlyHttpHttpsAllowed(string? url, bool expected)
    {
        Assert.Equal(expected, ApiChatClient.ValidateUrl(url));
    }



    [Theory]
    [InlineData("Anthropic", null, ApiChatProtocol.Anthropic)]
    [InlineData("Google Gemini", null, ApiChatProtocol.Gemini)]
    [InlineData("OpenAI", null, ApiChatProtocol.OpenAI)]
    [InlineData("DeepSeek", null, ApiChatProtocol.OpenAI)]
    [InlineData(null, "https://api.x.com/v1", ApiChatProtocol.OpenAI)]
    public void DetectProtocol_VendorMapsToProtocol(string? vendor, string? baseUrl, ApiChatProtocol expected)
    {
        Assert.Equal(expected, ApiChatClient.DetectProtocol(vendor, baseUrl));
    }

    [Fact]
    public void DetectProtocol_XiaomiAnthropicBase_UsesAnthropic()
    {
        Assert.Equal(ApiChatProtocol.Anthropic, ApiChatClient.DetectProtocol("Xiaomi MiMo", "https://api.xiaomimimo.com/anthropic"));
    }

    [Fact]
    public void DetectProtocol_XiaomiOpenAiBase_UsesOpenAi()
    {
        Assert.Equal(ApiChatProtocol.OpenAI, ApiChatClient.DetectProtocol("Xiaomi MiMo", "https://api.xiaomimimo.com/v1"));
    }

    [Fact]
    public void DetectProtocol_ReverseProxyContainingAnthropic_NotMisclassified()
    {



        Assert.Equal(ApiChatProtocol.OpenAI, ApiChatClient.DetectProtocol("OpenAI", "https://my-relay.com/anthropic-compat/v1"));
        Assert.Equal(ApiChatProtocol.OpenAI, ApiChatClient.DetectProtocol("DeepSeek", "https://relay.example/anthropic/v1"));

        Assert.Equal(ApiChatProtocol.Anthropic, ApiChatClient.DetectProtocol("Xiaomi MiMo", "https://api.xiaomimimo.com/anthropic"));
        Assert.Equal(ApiChatProtocol.Anthropic, ApiChatClient.DetectProtocol(null, "https://relay.example/anthropic"));
        Assert.Equal(ApiChatProtocol.Anthropic, ApiChatClient.DetectProtocol("generic", "https://relay.example/anthropic"));
    }



    [Theory]
    [InlineData("https://api.x.com/v1/models", "https://api.x.com/v1/chat/completions")]
    [InlineData("https://open.bigmodel.cn/api/paas/v4/models", "https://open.bigmodel.cn/api/paas/v4/chat/completions")]
    [InlineData("https://openrouter.ai/api/v1/models", "https://openrouter.ai/api/v1/chat/completions")]
    [InlineData("https://api.groq.com/openai/v1/models", "https://api.groq.com/openai/v1/chat/completions")]
    [InlineData("https://qianfan.baidubce.com/v2/models", "https://qianfan.baidubce.com/v2/chat/completions")]
    [InlineData("https://dashscope.aliyuncs.com/compatible-mode/v1/models", "https://dashscope.aliyuncs.com/compatible-mode/v1/chat/completions")]
    public void DeriveChatFromModels_ParentDirPlusChatCompletions(string modelsEndpoint, string expected)
    {
        Assert.Equal(expected, ApiChatClient.DeriveChatFromModels(modelsEndpoint));
    }

    [Fact]
    public void ResolveChatEndpoint_Anthropic_AppendsMessages()
    {
        Assert.Equal("https://api.anthropic.com/v1/messages",
            ApiChatClient.ResolveChatEndpoint("https://api.anthropic.com", "Anthropic", "https://api.anthropic.com/v1/models", ApiChatProtocol.Anthropic, "claude-x"));
    }

    [Fact]
    public void ResolveChatEndpoint_Gemini_EmbedsModel()
    {
        Assert.Equal("https://generativelanguage.googleapis.com/v1beta/models/gemini-2.0-flash:generateContent",
            ApiChatClient.ResolveChatEndpoint("https://generativelanguage.googleapis.com", "Google Gemini", "https://generativelanguage.googleapis.com/v1beta/models", ApiChatProtocol.Gemini, "gemini-2.0-flash"));
    }

    [Fact]
    public void ResolveChatEndpoint_Ollama_UsesV1Chat()
    {

        Assert.Equal("http://localhost:11434/v1/chat/completions",
            ApiChatClient.ResolveChatEndpoint("http://localhost:11434", "Ollama", "http://localhost:11434/api/tags", ApiChatProtocol.OpenAI, "llama3"));
    }

    [Fact]
    public void ResolveChatEndpoint_Cohere_UsesCompatibilityV1()
    {


        Assert.Equal("https://api.cohere.com/compatibility/v1/chat/completions",
            ApiChatClient.ResolveChatEndpoint("https://api.cohere.com", "Cohere", "https://api.cohere.com/v1/models", ApiChatProtocol.OpenAI, "command-r"));
    }



    [Theory]
    [InlineData("Ollama", "http://localhost:11434/v1", "http://localhost:11434/v1/chat/completions")]
    [InlineData("Cohere", "https://api.cohere.com/compatibility/v1", "https://api.cohere.com/compatibility/v1/chat/completions")]
    public void ResolveChatEndpoint_SpecialCasedVendor_BaseAlreadyCarriesPrefix_NoDuplicate(string vendor, string baseUrl, string expected)
    {


        Assert.Equal(expected,
            ApiChatClient.ResolveChatEndpoint(baseUrl, vendor, baseUrl + "/models", ApiChatProtocol.OpenAI, "m"));
    }



    [Fact]
    public async System.Threading.Tasks.Task ChatAsync_StreamWithNewlines_FusesAtTheByteCap()
    {



        var stream = new InfiniteByteStream(newlineEvery: 4096);
        var handler = new OneShotContentHandler(new StreamContent(stream));
        var result = await ApiChatClient.ChatAsync("https://api.example.com", "sk-test-key-1234567890",
            new ApiChatRequest { Model = "m", Prompt = "p", Stream = true }, default, handler);

        Assert.False(result.Ok);
        Assert.Equal(ApiProbeStatus.NetworkError, result.Status);
        Assert.Equal("network", result.Detail);
        Assert.True(stream.BytesEmitted > 32 * 1024 * 1024,
            $"应在 32MB 字节上限处熔断，实际只吐出 {stream.BytesEmitted} 字节（说明是单行上限先触发）");
    }

    [Fact]
    public async System.Threading.Tasks.Task ChatAsync_StreamWithNoNewlines_FusesAtTheSingleLineCap()
    {




        var stream = new InfiniteByteStream(newlineEvery: 0);
        var handler = new OneShotContentHandler(new StreamContent(stream));
        var result = await ApiChatClient.ChatAsync("https://api.example.com", "sk-test-key-1234567890",
            new ApiChatRequest { Model = "m", Prompt = "p", Stream = true }, default, handler);

        Assert.False(result.Ok);
        Assert.Equal(ApiProbeStatus.NetworkError, result.Status);
        Assert.True(stream.BytesEmitted > 8 * 1024 * 1024, $"应在约 8MB 处熔断，实际只吐出 {stream.BytesEmitted} 字节");
        Assert.True(stream.BytesEmitted < 20 * 1024 * 1024, $"不应撑到字节上限，实际吐出 {stream.BytesEmitted} 字节");
    }

    [Fact]
    public void BuildChatRequestBody_OpenAi_SwitchesToMaxCompletionTokens()
    {
        var normal = ApiChatClient.BuildChatRequestBody(
            new ApiChatRequest { Model = "gpt-4o", Prompt = "hi", MaxTokens = 5 }, ApiChatProtocol.OpenAI);
        Assert.Contains("\"max_tokens\":5", normal);
        Assert.DoesNotContain("max_completion_tokens", normal);

        var switched = ApiChatClient.BuildChatRequestBody(
            new ApiChatRequest { Model = "o3-mini", Prompt = "hi", MaxTokens = 5, UseMaxCompletionTokens = true }, ApiChatProtocol.OpenAI);
        Assert.Contains("\"max_completion_tokens\":5", switched);
        Assert.DoesNotContain("\"max_tokens\"", switched);
    }

    [Theory]
    [InlineData("o1", true)]
    [InlineData("o1-mini", true)]
    [InlineData("o3-mini", true)]
    [InlineData("o4-mini", true)]
    [InlineData("gpt-5", true)]
    [InlineData("gpt-5-mini", true)]
    [InlineData("deepseek-reasoner", true)]
    [InlineData("qwq-32b", true)]
    [InlineData("qwen-thinking", true)]
    [InlineData("gpt-4o", false)]
    [InlineData("claude-3-5-sonnet", false)]
    [InlineData("qwen2.5-7b", false)]
    [InlineData("", false)]
    public void IsReasoningModel_RecognizesStrongMarkers(string model, bool expected)
    {
        Assert.Equal(expected, ApiChatClient.IsReasoningModel(model));
    }

    [Fact]
    public void ExtractFinishReason_OpenAiLength_AndOtherProtocolsIgnored()
    {
        Assert.Equal("length", ApiChatClient.ExtractFinishReason("""{"choices":[{"finish_reason":"length"}]}""", ApiChatProtocol.OpenAI));
        Assert.Equal("stop", ApiChatClient.ExtractFinishReason("""{"choices":[{"finish_reason":"stop"}]}""", ApiChatProtocol.OpenAI));
        Assert.Equal("", ApiChatClient.ExtractFinishReason("""{"choices":[]}""", ApiChatProtocol.OpenAI));
        Assert.Equal("", ApiChatClient.ExtractFinishReason("""{"stop_reason":"max_tokens"}""", ApiChatProtocol.Anthropic));
    }

    [Fact]
    public async System.Threading.Tasks.Task ChatAsync_MaxTokensRejected_RetriesOnceWithMaxCompletionTokens()
    {
        var bodies = new System.Collections.Generic.List<string>();
        var handler = new RecordingHandler((_, body) =>
        {
            bodies.Add(body);
            if (bodies.Count == 1)
                return new HttpResponseMessage(HttpStatusCode.BadRequest)
                {
                    Content = new StringContent("{\"error\":{\"message\":\"Unsupported parameter: 'max_tokens' is not supported with this model. Use 'max_completion_tokens' instead.\"}}", Encoding.UTF8, "application/json")
                };
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"model\":\"o3-mini\",\"choices\":[{\"message\":{\"content\":\"ok\"},\"finish_reason\":\"stop\"}]}", Encoding.UTF8, "application/json")
            };
        });

        var result = await ApiChatClient.ChatAsync("https://api.example.com", "sk-test-key-1234567890",
            new ApiChatRequest { Model = "o3-mini", Prompt = "hi", MaxTokens = 16 }, default, handler);

        Assert.True(result.Ok);
        Assert.Equal("stop", result.FinishReason);
        Assert.Equal(2, handler.Calls);
        Assert.Contains("\"max_tokens\":16", bodies[0]);
        Assert.Contains("\"max_completion_tokens\":16", bodies[1]);
        Assert.DoesNotContain("\"max_tokens\"", bodies[1]);
    }

    [Fact]
    public async System.Threading.Tasks.Task ChatAsync_MaxTokensRejectedForever_RetriesOnlyOnce()
    {
        var handler = new RecordingHandler((_, _) => new HttpResponseMessage(HttpStatusCode.BadRequest)
        {
            Content = new StringContent("{\"error\":{\"message\":\"max_tokens is not supported\"}}", Encoding.UTF8, "application/json")
        });

        var result = await ApiChatClient.ChatAsync("https://api.example.com", "sk-test-key-1234567890",
            new ApiChatRequest { Model = "o3-mini", Prompt = "hi", MaxTokens = 16 }, default, handler);

        Assert.False(result.Ok);
        Assert.Equal(2, handler.Calls);
    }



    [Fact]
    public async System.Threading.Tasks.Task ChatAsync_RateLimited_RetriesOnceWhenEnabled()
    {
        RecordingHandler? handler = null;
        handler = new RecordingHandler((_, _) => handler!.Calls == 1
            ? RateLimitedResponse()
            : new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"model\":\"m\",\"choices\":[{\"message\":{\"content\":\"ok\"}}]}", Encoding.UTF8, "application/json"),
            });

        var result = await ApiChatClient.ChatAsync("https://api.example.com", "sk-test-key-1234567890",
            new ApiChatRequest { Model = "m", Prompt = "hi", RetryOnRateLimit = true }, default, handler);

        Assert.True(result.Ok);
        Assert.Equal(2, handler.Calls);
    }

    [Fact]
    public async System.Threading.Tasks.Task ChatAsync_RateLimited_NoRetryWithoutTheFlag()
    {
        var handler = new RecordingHandler((_, _) => RateLimitedResponse());

        var result = await ApiChatClient.ChatAsync("https://api.example.com", "sk-test-key-1234567890",
            new ApiChatRequest { Model = "m", Prompt = "hi" }, default, handler);

        Assert.False(result.Ok);
        Assert.Equal(ApiProbeStatus.RateLimited, result.Status);
        Assert.Equal(1, handler.Calls);
    }

    [Fact]
    public async System.Threading.Tasks.Task ChatAsync_RateLimited_RetriesOnlyOnce()
    {
        var handler = new RecordingHandler((_, _) => RateLimitedResponse());
        var result = await ApiChatClient.ChatAsync("https://api.example.com", "sk-test-key-1234567890",
            new ApiChatRequest { Model = "m", Prompt = "hi", RetryOnRateLimit = true }, default, handler);

        Assert.Equal(ApiProbeStatus.RateLimited, result.Status);
        Assert.Equal(2, handler.Calls);
    }

    [Fact]
    public void ParseRateLimitDelay_PrefersRetryAfter_ThenResetHeader_ThenDefault()
    {
        var result = new ApiChatResult();
        result.Headers["retry-after"] = "3";
        Assert.Equal(3, ApiChatClient.ParseRateLimitDelay(result).TotalSeconds);

        result.Headers.Clear();
        result.Headers["x-ratelimit-reset-requests"] = "45s";
        Assert.Equal(45, ApiChatClient.ParseRateLimitDelay(result).TotalSeconds);

        result.Headers.Clear();
        Assert.Equal(60, ApiChatClient.ParseRateLimitDelay(result).TotalSeconds);

        result.Headers["retry-after"] = "3600";
        Assert.Equal(60, ApiChatClient.ParseRateLimitDelay(result).TotalSeconds);
    }

    private static HttpResponseMessage RateLimitedResponse()
    {
        var resp = new HttpResponseMessage((HttpStatusCode)429);
        resp.Headers.TryAddWithoutValidation("Retry-After", "0");
        resp.Content = new StringContent(
            "{\"error\":{\"message\":\"Channel rate limit reached for model\",\"code\":\"rate_limit_exceeded\"}}",
            Encoding.UTF8, "application/json");
        return resp;
    }

    private sealed class RecordingHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, string, HttpResponseMessage> _responder;
        public int Calls { get; private set; }
        public RecordingHandler(Func<HttpRequestMessage, string, HttpResponseMessage> responder) => _responder = responder;
        protected override async System.Threading.Tasks.Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, System.Threading.CancellationToken cancellationToken)
        {
            Calls++;
            var body = request.Content == null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);
            return _responder(request, body);
        }
    }

    private sealed class OneShotContentHandler : HttpMessageHandler
    {
        private readonly HttpContent _content;
        public OneShotContentHandler(HttpContent content) => _content = content;
        protected override System.Threading.Tasks.Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, System.Threading.CancellationToken cancellationToken)
            => System.Threading.Tasks.Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = _content });
    }




    private sealed class InfiniteByteStream : System.IO.Stream
    {
        private readonly int _newlineEvery;
        private long _emitted;
        public InfiniteByteStream(int newlineEvery) => _newlineEvery = newlineEvery;

        public long BytesEmitted => _emitted;
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => 0; set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count)
        {
            for (var i = 0; i < count; i++)
                buffer[offset + i] = _newlineEvery > 0 && (_emitted + i + 1) % _newlineEvery == 0 ? (byte)'\n' : (byte)'a';
            _emitted += count;
            return count;
        }
        public override System.Threading.Tasks.Task<int> ReadAsync(byte[] buffer, int offset, int count, System.Threading.CancellationToken cancellationToken)
            => System.Threading.Tasks.Task.FromResult(Read(buffer, offset, count));
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    [Fact]
    public void ResolveChatEndpoint_AzureOpenAI_DeploymentUrl()
    {
        Assert.Equal("https://x.openai.azure.com/openai/deployments/gpt-4o/chat/completions?api-version=2024-02-01",
            ApiChatClient.ResolveChatEndpoint("https://x.openai.azure.com", "Azure OpenAI", "https://x.openai.azure.com/openai/deployments?api-version=2024-02-01", ApiChatProtocol.OpenAI, "gpt-4o"));
    }

    [Fact]
    public void ResolveChatEndpoint_Zhipu_DerivesCorrectPath()
    {
        Assert.Equal("https://open.bigmodel.cn/api/paas/v4/chat/completions",
            ApiChatClient.ResolveChatEndpoint("https://open.bigmodel.cn/api/paas/v4", "Zhipu", "https://open.bigmodel.cn/api/paas/v4/models", ApiChatProtocol.OpenAI, "glm-4"));
    }



    private static JsonElement Root(string body) => JsonDocument.Parse(body).RootElement;

    [Fact]
    public void BuildChatRequestBody_OpenAi_HasModelMessagesMaxTokens()
    {
        var body = Root(ApiChatClient.BuildChatRequestBody(new ApiChatRequest { Model = "gpt-4o", Prompt = "hi", MaxTokens = 1 }, ApiChatProtocol.OpenAI));
        Assert.Equal("gpt-4o", body.GetProperty("model").GetString());
        Assert.Equal(1, body.GetProperty("max_tokens").GetInt32());
        Assert.False(body.GetProperty("stream").GetBoolean());
        var messages = body.GetProperty("messages");
        Assert.Equal(1, messages.GetArrayLength());
        Assert.Equal("user", messages[0].GetProperty("role").GetString());
        Assert.Equal("hi", messages[0].GetProperty("content").GetString());
    }

    [Fact]
    public void BuildChatRequestBody_OpenAi_StreamIncludesUsageOption_AndSystemFirst()
    {
        var body = Root(ApiChatClient.BuildChatRequestBody(
            new ApiChatRequest { Model = "m", Prompt = "hi", SystemPrompt = "sys", Stream = true }, ApiChatProtocol.OpenAI));
        Assert.True(body.GetProperty("stream").GetBoolean());
        Assert.True(body.TryGetProperty("stream_options", out _));
        var messages = body.GetProperty("messages");
        Assert.Equal(2, messages.GetArrayLength());
        Assert.Equal("system", messages[0].GetProperty("role").GetString());
    }

    [Fact]
    public void BuildChatRequestBody_OpenAi_ToolsPassedThrough()
    {
        var tools = new[] { new { type = "function", function = new { name = "get_weather" } } };
        var body = Root(ApiChatClient.BuildChatRequestBody(
            new ApiChatRequest { Model = "m", Prompt = "hi", Tools = tools }, ApiChatProtocol.OpenAI));
        Assert.True(body.TryGetProperty("tools", out _));
    }

    [Fact]
    public void BuildChatRequestBody_Anthropic_SystemTopLevel()
    {
        var body = Root(ApiChatClient.BuildChatRequestBody(
            new ApiChatRequest { Model = "claude", Prompt = "hi", MaxTokens = 2, SystemPrompt = "sys" }, ApiChatProtocol.Anthropic));
        Assert.Equal("claude", body.GetProperty("model").GetString());
        Assert.Equal(2, body.GetProperty("max_tokens").GetInt32());
        Assert.Equal("sys", body.GetProperty("system").GetString());
        var messages = body.GetProperty("messages");
        Assert.Equal(1, messages.GetArrayLength());
        Assert.Equal("user", messages[0].GetProperty("role").GetString());
    }

    [Fact]
    public void BuildChatRequestBody_Gemini_ContentsAndGenerationConfig()
    {
        var body = Root(ApiChatClient.BuildChatRequestBody(
            new ApiChatRequest { Model = "gemini-2.0-flash", Prompt = "hi", MaxTokens = 3, SystemPrompt = "sys" }, ApiChatProtocol.Gemini));
        var contents = body.GetProperty("contents");
        Assert.Equal(1, contents.GetArrayLength());
        Assert.Equal("hi", contents[0].GetProperty("parts")[0].GetProperty("text").GetString());
        Assert.Equal(3, body.GetProperty("generationConfig").GetProperty("maxOutputTokens").GetInt32());
        Assert.True(body.TryGetProperty("systemInstruction", out _));
    }



    [Fact]
    public void ParseUsage_OpenAi_MapsPromptCompletionTotal()
    {
        var u = ApiChatClient.ParseUsage("""{"usage":{"prompt_tokens":10,"completion_tokens":3,"total_tokens":13}}""", ApiChatProtocol.OpenAI);
        Assert.True(u.HasUsage);
        Assert.Equal(10, u.PromptTokens);
        Assert.Equal(3, u.CompletionTokens);
        Assert.Equal(13, u.TotalTokens);
    }

    [Fact]
    public void ParseUsage_OpenAi_CacheReadInputTokens()
    {
        var u = ApiChatClient.ParseUsage("""{"usage":{"cache_read_input_tokens":500}}""", ApiChatProtocol.OpenAI);
        Assert.Equal(500, u.CacheReadInputTokens);
    }

    [Fact]
    public void ParseUsage_Anthropic_SumInputOutput()
    {
        var u = ApiChatClient.ParseUsage("""{"usage":{"input_tokens":10,"output_tokens":2}}""", ApiChatProtocol.Anthropic);
        Assert.True(u.HasUsage);
        Assert.Equal(10, u.PromptTokens);
        Assert.Equal(2, u.CompletionTokens);
        Assert.Equal(12, u.TotalTokens);
    }

    [Fact]
    public void ParseUsage_Gemini_CamelCaseFields()
    {
        var u = ApiChatClient.ParseUsage("""{"usageMetadata":{"promptTokenCount":3,"candidatesTokenCount":1,"totalTokenCount":4}}""", ApiChatProtocol.Gemini);
        Assert.True(u.HasUsage);
        Assert.Equal(3, u.PromptTokens);
        Assert.Equal(1, u.CompletionTokens);
        Assert.Equal(4, u.TotalTokens);
    }

    [Fact]
    public void ParseUsage_NonJson_NoCrash()
    {
        var u = ApiChatClient.ParseUsage("not json", ApiChatProtocol.OpenAI);
        Assert.False(u.HasUsage);
    }

    [Fact]
    public void ParseUsage_OutOfRangeOrNegative_ClampedInsteadOfDroppingTheBlock()
    {


        var u = ApiChatClient.ParseUsage("""{"usage":{"prompt_tokens":99999999999,"completion_tokens":-5,"total_tokens":13}}""", ApiChatProtocol.OpenAI);
        Assert.True(u.HasUsage);
        Assert.Equal(int.MaxValue, u.PromptTokens);
        Assert.Equal(0, u.CompletionTokens);

        var a = ApiChatClient.ParseUsage("""{"usage":{"input_tokens":2147483647,"output_tokens":2147483647}}""", ApiChatProtocol.Anthropic);
        Assert.True(a.HasUsage);
        Assert.Equal(int.MaxValue, a.TotalTokens);
    }



    [Theory]
    [InlineData("""{"choices":[{"message":{"content":"hi"}}]}""", ApiChatProtocol.OpenAI, "hi")]
    [InlineData("""{"content":[{"type":"text","text":"hello"}]}""", ApiChatProtocol.Anthropic, "hello")]
    [InlineData("""{"candidates":[{"content":{"parts":[{"text":"yo"}]}}]}""", ApiChatProtocol.Gemini, "yo")]
    public void ExtractContent_AllProtocols(string body, ApiChatProtocol protocol, string expected)
    {
        Assert.Equal(expected, ApiChatClient.ExtractContent(body, protocol));
    }

    [Fact]
    public void ExtractModel_ReturnsModelField()
    {
        Assert.Equal("gpt-4o-2024-08-06", ApiChatClient.ExtractModel("""{"model":"gpt-4o-2024-08-06"}""", ApiChatProtocol.OpenAI));
    }



    [Fact]
    public void ParseOpenAiStreamChunk_ExtractsDeltaModelUsage()
    {
        var (delta, model, usage) = ApiChatClient.ParseOpenAiStreamChunk(
            """{"model":"gpt-4o","choices":[{"delta":{"content":"He"}}],"usage":{"completion_tokens":5,"prompt_tokens":9,"total_tokens":14}}""");
        Assert.Equal("He", delta);
        Assert.Equal("gpt-4o", model);
        Assert.True(usage.HasUsage);
        Assert.Equal(5, usage.CompletionTokens);
    }

    [Fact]
    public void ParseOpenAiStreamChunk_NonJson_Safe()
    {
        var (delta, model, usage) = ApiChatClient.ParseOpenAiStreamChunk("garbage");
        Assert.Equal("", delta);
        Assert.Equal("", model);
        Assert.False(usage.HasUsage);
    }



    [Theory]
    [InlineData("https://api.xiaomimimo.com/v1")]
    [InlineData("https://token-plan-cn.xiaomimimo.com/v1")]
    public void RecognizeVendor_XiaomiMiMo_ApiKeyAuth(string url)
    {
        var (vendor, authKind, endpoint, _) = ApiProbeService.RecognizeVendor(url);
        Assert.Equal("Xiaomi MiMo", vendor);
        Assert.Equal("api-key", authKind);
        Assert.False(string.IsNullOrEmpty(endpoint));
    }



    [Theory]
    [InlineData("https://api.example.com/v1")]
    [InlineData("https://api.example.com/v1/")]
    [InlineData("https://api.example.com")]
    public void GenericRelay_BaseWithV1_NoDuplicateV1(string baseUrl)
    {
        var (vendor, _, modelsEndpoint, _) = ApiProbeService.RecognizeVendor(baseUrl);
        Assert.Equal("generic", vendor);

        Assert.Equal("https://api.example.com/v1/models", modelsEndpoint);
        Assert.Equal("https://api.example.com/v1/chat/completions",
            ApiChatClient.ResolveChatEndpoint(baseUrl.TrimEnd('/'), vendor, modelsEndpoint, ApiChatProtocol.OpenAI, "gpt-4o"));
    }



    [Fact]
    public void SaturatingAdd_ClampsInsteadOfWrapping()
    {
        Assert.Equal(int.MaxValue, ApiChatClient.SaturatingAdd(int.MaxValue, int.MaxValue));
        Assert.Equal(int.MaxValue, ApiChatClient.SaturatingAdd(1, int.MaxValue));
        Assert.Equal(12, ApiChatClient.SaturatingAdd(5, 7));
        Assert.Equal(0, ApiChatClient.SaturatingAdd(5, -7));
    }
}
