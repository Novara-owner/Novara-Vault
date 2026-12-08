using Novara.Services;
using Xunit;

namespace Novara.Tests;


public class ApiVendorsTests
{
    [Fact]
    public void Builtin_HasLegacyEntries_AndResolvesThem()
    {
        Assert.Equal(41, ApiVendors.Builtin.Entries.Count);

        var openai = ApiVendors.Builtin.Resolve("api.openai.com");
        Assert.NotNull(openai);
        Assert.Equal("OpenAI", openai!.Name);
        Assert.Equal("bearer", openai.Auth);
        Assert.Equal("/v1/models", openai.Endpoint);
        Assert.Equal("data", openai.SuccessField);

        var anthropic = ApiVendors.Builtin.Resolve("api.anthropic.com");
        Assert.Equal("x-api-key", anthropic!.Auth);
        Assert.Equal("Anthropic", anthropic.Name);

        var ollama = ApiVendors.Builtin.Resolve("127.0.0.1");
        Assert.Equal("本地服务", ollama!.Name);
        Assert.Equal("none", ollama.Auth);
        Assert.Equal("/api/tags", ollama.Endpoint);
        Assert.Equal("models", ollama.SuccessField);
        Assert.Equal("本地服务", ApiVendors.Builtin.Resolve("[::1]")!.Name);

        var mimo = ApiVendors.Builtin.Resolve("token-plan-cn.xiaomimimo.com");
        Assert.Equal("Xiaomi MiMo", mimo!.Name);
        Assert.Equal("api-key", mimo.Auth);
    }

    [Theory]
    [InlineData("ark.cn-beijing.volces.com", "火山方舟 Ark", "/api/v3/models")]
    [InlineData("api.hunyuan.cloud.tencent.com", "腾讯混元", "/v1/models")]
    [InlineData("api.minimax.cn", "MiniMax", "/v1/models")]
    [InlineData("api.baichuan-ai.com", "百川", "/v1/models")]
    [InlineData("api.cerebras.ai", "Cerebras", "/v1/models")]
    [InlineData("api.sambanova.ai", "SambaNova", "/v1/models")]
    [InlineData("api.novita.ai", "Novita", "/openai/v1/models")]
    [InlineData("api.studio.nebius.com", "Nebius", "/v1/models")]
    [InlineData("api.hyperbolic.ai", "Hyperbolic", "/inference/v1/models")]
    [InlineData("api-inference.modelscope.cn", "ModelScope", "/v1/models")]
    [InlineData("ai.gitee.com", "Gitee AI", "/v1/models")]
    [InlineData("api.ppio.com", "PPIO", "/openai/v1/models")]
    [InlineData("api.longcat.chat", "LongCat", "/openai/v1/models")]
    public void Builtin_NewVendors_Resolve(string host, string name, string endpoint)
    {
        var entry = ApiVendors.Builtin.Resolve(host);
        Assert.NotNull(entry);
        Assert.Equal(name, entry!.Name);
        Assert.Equal(endpoint, entry.Endpoint);
        Assert.Equal("bearer", entry.Auth);
    }

    [Fact]
    public void Builtin_SuffixMatch_StillWorks()
    {
        var zhipu = ApiVendors.Builtin.Resolve("open.bigmodel.cn");
        Assert.Equal("Zhipu", zhipu!.Name);
        Assert.Null(ApiVendors.Builtin.Resolve("notbigmodel.cn"));
    }

    [Fact]
    public void Load_UserOverride_ReplacesOneHost_AndKeepsTheRest()
    {
        var table = ApiVendors.Load("""
            {"version":2,"vendors":[{"hosts":["api.openai.com"],"name":"MyOpenAI","auth":"api-key","endpoint":"/custom/models","successField":"models"}]}
            """);

        Assert.Equal("mixed", table.Source);
        Assert.Equal(2, table.Version);
        var mine = table.Resolve("api.openai.com");
        Assert.Equal("MyOpenAI", mine!.Name);
        Assert.Equal("api-key", mine.Auth);
        Assert.Equal("/custom/models", mine.Endpoint);
        Assert.Equal("models", mine.SuccessField);

        var anthropic = table.Resolve("api.anthropic.com");
        Assert.Equal("Anthropic", anthropic!.Name);
    }

    [Fact]
    public void Load_InvalidJson_FallsBackToBuiltin_WithErrors()
    {
        var table = ApiVendors.Load("{not json");

        Assert.Equal("builtin", table.Source);
        Assert.NotEmpty(table.Errors);
        Assert.Equal("OpenAI", table.Resolve("api.openai.com")!.Name);
    }

    [Fact]
    public void Load_InvalidEntries_Skipped_ValidOnesKept()
    {
        var table = ApiVendors.Load("""
            {"version":1,"vendors":[
              {"hosts":["api.good.com"],"name":"Good","auth":"bearer","endpoint":"/v1/models","successField":"data"},
              {"hosts":["api.bad-endpoint.com"],"name":"Bad1","auth":"bearer","endpoint":"https://evil.com/x","successField":"data"},
              {"hosts":["api.bad-auth.com"],"name":"Bad2","auth":"token","endpoint":"/v1/models","successField":"data"},
              {"hosts":["https://api.bad-host.com"],"name":"Bad3","auth":"bearer","endpoint":"/v1/models","successField":"data"},
              {"hosts":["api.bad-field.com"],"name":"Bad4","auth":"bearer","endpoint":"/v1/models","successField":""}
            ]}
            """);

        Assert.Equal("mixed", table.Source);
        Assert.Equal("Good", table.Resolve("api.good.com")!.Name);
        Assert.Null(table.Resolve("api.bad-endpoint.com"));
        Assert.Null(table.Resolve("api.bad-auth.com"));
        Assert.Null(table.Resolve("api.bad-host.com"));
        Assert.Null(table.Resolve("api.bad-field.com"));
        Assert.True(table.Errors.Count >= 4);
    }

    [Theory]
    [InlineData("https://evil.com/x")]
    [InlineData("//evil.com/x")]
    [InlineData("v1/models")]
    [InlineData("/v1 models")]
    [InlineData("/v1\\models")]
    public void Load_AbsoluteOrMalformedEndpoint_Rejected(string endpoint)
    {
        var json = "{\"vendors\":[{\"hosts\":[\"api.bad.com\"],\"name\":\"Bad\",\"auth\":\"bearer\",\"endpoint\":\""
                 + endpoint.Replace("\\", "\\\\") + "\",\"successField\":\"data\"}]}";
        var table = ApiVendors.Load(json);

        Assert.Null(table.Resolve("api.bad.com"));
        Assert.NotEmpty(table.Errors);
    }

    [Fact]
    public void Load_LaterUserEntry_WinsForSameHost()
    {
        var table = ApiVendors.Load("""
            {"vendors":[
              {"hosts":["api.dup.com"],"name":"First","auth":"bearer","endpoint":"/a","successField":"data"},
              {"hosts":["api.dup.com"],"name":"Second","auth":"bearer","endpoint":"/b","successField":"data"}
            ]}
            """);

        var entry = table.Resolve("api.dup.com");
        Assert.Equal("Second", entry!.Name);
        Assert.Equal("/b", entry.Endpoint);
    }

    [Fact]
    public void Load_EmptyVendors_KeepsBuiltin()
    {
        var table = ApiVendors.Load("""{"version":1,"vendors":[]}""");

        Assert.Equal("builtin", table.Source);
        Assert.Equal("OpenAI", table.Resolve("api.openai.com")!.Name);
    }
}
