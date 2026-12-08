using Novara.Services;
using Xunit;

namespace Novara.Tests;

public class ModelIdListTests
{
    [Theory]
    [InlineData("DeepSeek V4.1 Flash 1017", "deepseekv41flash")]
    [InlineData("deepseek v4.1 flash 1017", "deepseekv41flash")]
    [InlineData("deepseek v4.1 flash", "deepseekv41flash")]
    [InlineData("DeepSeek-V4.1-Flash", "deepseekv41flash")]
    [InlineData("DeepSeek-V4.1-Flash-1017", "deepseekv41flash")]
    [InlineData("deepseek_v4_1_flash_1017", "deepseekv41flash")]
    [InlineData("deepseek-ai/DeepSeek-V4.1-Flash-1017", "deepseekv41flash")]
    [InlineData("DeepSeek-V4.1-Flash-2025-10-17", "deepseekv41flash")]
    [InlineData("gpt-4o", "gpt4o")]
    [InlineData("gpt-4o-2024-08-06", "gpt4o")]
    [InlineData("gpt-4-0613", "gpt4")]
    [InlineData("claude-3-5-sonnet", "claude35sonnet")]
    [InlineData("claude-3-5-sonnet-20241022", "claude35sonnet")]
    [InlineData("gemini-2.5-flash", "gemini25flash")]
    [InlineData("gemini-2.5-flash-001", "gemini25flash")]
    [InlineData("models/gemini-2.5-pro", "gemini25pro")]
    [InlineData("openai/gpt-4o", "gpt4o")]
    [InlineData("ＧＰＴ－４Ｏ", "gpt4o")]
    public void Canonical_Aliases_AreEqual(string raw, string expected)
        => Assert.Equal(expected, ModelIdList.Canonical(raw));

    [Theory]
    [InlineData("gpt-4o-mini", "gpt-4o")]
    [InlineData("o1-preview", "o1")]
    [InlineData("llama-3-70b-8192", "llama-3-70b-4096")]
    [InlineData("llama-3-70b-4096", "llama-3-70b-8192")]
    [InlineData("qwen2.5-7b", "qwen2.5-7b-instruct")]
    [InlineData("qwen2.5-7b-instruct", "qwen2.5-7b")]
    [InlineData("model-2024", "model")]
    [InlineData("model-8192", "model")]
    [InlineData("model-2023-02-29", "model")]
    public void Canonical_DistinctVariants_StayDistinct(string raw, string different)
        => Assert.NotEqual(ModelIdList.Canonical(different), ModelIdList.Canonical(raw));

    [Fact]
    public void Canonical_DateSuffix_StripsOnlyWhenItIsARealSnapshot()
    {
        Assert.Equal("model", ModelIdList.Canonical("model-2024-02-29"));
        Assert.Equal("model", ModelIdList.Canonical("model-0613"));
        Assert.Equal("model", ModelIdList.Canonical("model-001"));
        Assert.Equal("model2024", ModelIdList.Canonical("model-2024"));
        Assert.Equal("model20230229", ModelIdList.Canonical("model-2023-02-29"));
        Assert.Equal("model8192", ModelIdList.Canonical("model-8192"));
    }

    [Fact]
    public void Parse_ExplicitSeparators_SplitAllForms()
    {
        var parsed = ModelIdList.Parse("a,b，c;d；e\nf");
        Assert.Equal(new[] { "a", "b", "c", "d", "e", "f" }, parsed.Items.ToArray());
        Assert.True(parsed.HadExplicitSeparator);
        Assert.False(parsed.AmbiguousWhitespace);
    }

    [Fact]
    public void Parse_SpacedSingleId_StaysOneAndFlagsAmbiguity()
    {
        var parsed = ModelIdList.Parse("DeepSeek V4.1 Flash 1017");
        Assert.Single(parsed.Items);
        Assert.Equal("DeepSeek V4.1 Flash 1017", parsed.Items[0]);
        Assert.True(parsed.AmbiguousWhitespace);
        Assert.False(parsed.HadExplicitSeparator);
    }

    [Fact]
    public void Parse_PaddedSingleId_IsNotAmbiguous()
    {
        var parsed = ModelIdList.Parse("  gpt-4o  ");
        Assert.Single(parsed.Items);
        Assert.Equal("gpt-4o", parsed.Items[0]);
        Assert.False(parsed.AmbiguousWhitespace);
    }

    [Fact]
    public void Parse_EmptyOrWhitespace_ReturnsEmpty()
    {
        Assert.Empty(ModelIdList.Parse("").Items);
        Assert.Empty(ModelIdList.Parse("   ").Items);
        Assert.False(ModelIdList.Parse("   ").AmbiguousWhitespace);
    }

    [Fact]
    public void Parse_CrLfAndBlankLines_AreIgnored()
    {
        var parsed = ModelIdList.Parse("a\r\n\r\nb\n");
        Assert.Equal(new[] { "a", "b" }, parsed.Items.ToArray());
        Assert.True(parsed.HadExplicitSeparator);
    }

    [Fact]
    public void Distinct_PrefersProviderQualifiedSpelling()
    {
        var result = ModelIdList.Distinct(new[] { "gpt-4o", "openai/gpt-4o", "gpt-4o-2024-08-06" });
        Assert.Single(result);
        Assert.Equal("openai/gpt-4o", result[0]);
    }

    [Fact]
    public void Distinct_KeepsGenuinelyDifferentModels()
    {
        var result = ModelIdList.Distinct(new[] { "gpt-4o", "gpt-4o-mini", "o1", "o1-preview" });
        Assert.Equal(4, result.Count);
    }

    [Fact]
    public void Merge_ExistingSpellingWins_AndOnlyNewKeysAreAppended()
    {
        var result = ModelIdList.Merge(
            new[] { "gpt-4o", "DeepSeek V4.1 Flash 1017" },
            new[] { "openai/gpt-4o", "deepseek-v4.1-flash", "gpt-4o-mini" });

        Assert.Equal(new[] { "gpt-4o", "DeepSeek V4.1 Flash 1017", "gpt-4o-mini" }, result.ToArray());
    }

    [Fact]
    public void Merge_DedupesExistingAliases_KeepingFirstSpelling()
    {
        var result = ModelIdList.Merge(
            new[] { "gpt-4o", "gpt-4o-2024-08-06" },
            Array.Empty<string>());

        Assert.Single(result);
        Assert.Equal("gpt-4o", result[0]);
    }

    [Fact]
    public void Format_WritesOnePerLine_AndDedupes()
    {
        var text = ModelIdList.Format(new[] { "gpt-4o", "gpt-4o-2024-08-06", "claude-3" });
        Assert.Equal("gpt-4o\nclaude-3", text);
        Assert.Equal("", ModelIdList.Format(Array.Empty<string>()));
    }

    [Fact]
    public void IsSameModel_UsesCanonicalKey()
    {
        Assert.True(ModelIdList.IsSameModel("DeepSeek V4.1 Flash 1017", "deepseek-v4.1-flash"));
        Assert.False(ModelIdList.IsSameModel("gpt-4o", "gpt-4o-mini"));
        Assert.False(ModelIdList.IsSameModel("", "gpt-4o"));
    }
}
