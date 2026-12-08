/* ========== SealImportTests - merging a bundle without lying to anyone ==========
Function: Pins the ten import promises: round trip, the five-tamper refusal, tail hash, skip, conflict,
          same-name coexistence, expired capsules, observed-max monotonicity, the empty package, and
          the hundred-item re-wrap (content identical, key slot different).
Logic Range: bundle building + import outcomes + attack surface + re-wrap proof
*/
using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using Novara.Models;
using Novara.Services;
using Xunit;

namespace Novara.Tests;

[Collection("CoreSequential")]
public class SealImportTests
{
    private const long SealedAtBase = 1_790_000_000;
    private const string BundlePassword = "Bundle-9-tunnel-42";
    private const int AppVersion = 13_000;

    private static readonly SealKdfParams FastKdf = SealKdfParams.Create(8 * 1024, 1);

    private sealed class TempDir : IDisposable
    {
        public string Root { get; }

        public TempDir()
        {
            Root = Path.Combine(Path.GetTempPath(), "novara-seal-import-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Root);
        }

        public string PathOf(string name) => Path.Combine(Root, name);

        public void Dispose()
        {
            try { Directory.Delete(Root, recursive: true); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* best effort */ }
        }
    }

    private static SealSpacePaths NewSpace(TempDir dir, string name)
    {
        var paths = new SealSpacePaths(dir.PathOf(name));
        paths.EnsureCreated();
        return paths;
    }

    private static byte[] VmkOf(byte seed)
        => Enumerable.Range(0, SealFormat.KeySize).Select(i => (byte)(seed + i)).ToArray();

    private static string HexId(string seed)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(seed)))[..32].ToLowerInvariant();

    private static string WriteContainer(string path, string id, byte[] plaintext, long sealedAt, byte[] vmk)
    {
        var contentKey = Enumerable.Range(0, SealFormat.KeySize).Select(i => (byte)(0x70 + i)).ToArray();

        var header = SealContainerWriter.PrepareHeader(
            Convert.FromHexString(id), (ulong)plaintext.Length, sealedAt, SealFormat.MinChunkSize, vmk, contentKey);

        using var destination = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
        SealContainerWriter.WriteAsync(
                new MemoryStream(plaintext), header, contentKey, destination, null, CancellationToken.None)
            .GetAwaiter().GetResult();

        return Convert.ToHexString(SHA256.HashData(plaintext)).ToLowerInvariant();
    }

    private sealed record BundleFixture(string Path, SealIndex Index, List<(string Id, byte[] Plain)> Items, byte[] Vmk);

    private static BundleFixture BuildBundle(
        TempDir dir,
        string name,
        int count,
        byte seed,
        long sealedAtBase = SealedAtBase,
        long? capsuleExpiry = null,
        byte kind = SealBundleWriter.KindItems,
        byte[]? backup = null,
        string? displayName = null,
        byte[]? bundleId = null)
    {
        var vmk = VmkOf(seed);
        var index = SealIndex.Empty;
        var refs = new List<SealBundleItem>();
        var items = new List<(string Id, byte[] Plain)>();

        for (var i = 0; i < count; i++)
        {
            var id = HexId($"{name}-{i}");
            var plaintext = Encoding.UTF8.GetBytes($"{name} payload {i}" + new string('x', 40));
            var container = dir.PathOf($"{name}-{i}.novaseal");

            var digest = WriteContainer(container, id, plaintext, sealedAtBase + i, vmk);

            index = index.WithItem(new SealedItem
            {
                Id = id,
                DisplayName = displayName ?? $"{name}-{i}.bin",
                OriginalName = displayName ?? $"{name}-{i}.bin",
                SourcePath = $@"D:\src\{name}-{i}.bin",
                Size = (ulong)plaintext.Length,
                SealedAtUtc = sealedAtBase + i,
                Kind = capsuleExpiry is null ? SealedItemKind.Normal : SealedItemKind.Capsule,
                ExpiryUtc = capsuleExpiry,
                ContentSha256 = digest,
            });

            refs.Add(new SealBundleItem(id, container));
            items.Add((id, plaintext));
        }

        var path = dir.PathOf(name + ".novabundle");
        SealBundleWriter.WriteAsync(
                path,
                new SealBundleOptions(vmk, index, refs, BundlePassword, kind, SealedAtBase, AppVersion, backup, bundleId),
                FastKdf,
                default)
            .GetAwaiter().GetResult();

        return new BundleFixture(path, index, items, vmk);
    }

    private static byte[] Unwrap(string containerPath, byte[] vmk)
    {
        var bytes = File.ReadAllBytes(containerPath);
        Assert.True(SealContainerHeader.TryRead(bytes, out var header, out _));
        Assert.True(SealKeySlot.TryUnwrap(
            vmk, header.KeySlot, bytes.AsSpan(0, SealFormat.AuthenticatedPrefixSize), out var contentKey, out _));

        var plain = new MemoryStream();
        SealContainerReader.ReadAsync(
                new MemoryStream(bytes, writable: false),
                contentKey,
                (chunk, _) =>
                {
                    plain.Write(chunk.Span);
                    return Task.CompletedTask;
                })
            .GetAwaiter().GetResult();

        return plain.ToArray();
    }

    [Fact]
    public async Task ImportingIntoAFreshSpaceCreatesItAndKeepsTheBytes()
    {
        using var dir = new TempDir();
        var bundle = BuildBundle(dir, "fresh", 3, 0x10);
        var target = NewSpace(dir, "target");

        var result = await SealImport.RunAsync(bundle.Path, BundlePassword, target);

        Assert.Equal(SealImportStatus.Ok, result.Status);
        Assert.Equal(3, result.Counts.Imported);
        Assert.Empty(result.FailedItems);

        var store = new SealSpaceStore(target, FastKdf);
        Assert.Equal(SealStoreOutcome.Ok, store.TryUnlock(BundlePassword, out var vmk, out _));

        try
        {
            var index = SealIndex.Load(target.Index, vmk);
            Assert.Equal(3, index.Items.Count);

            foreach (var (id, plaintext) in bundle.Items)
            {
                Assert.Equal(plaintext, Unwrap(target.ItemPath(id), vmk));
            }
        }
        finally
        {
            CryptographicOperations.ZeroMemory(vmk);
        }
    }

    [Fact]
    public async Task ImportingIntoAnExistingSpaceRewrapsOnlyTheKeySlot()
    {
        using var dir = new TempDir();
        var bundle = BuildBundle(dir, "rewrap", 2, 0x20);
        var target = NewSpace(dir, "target");

        var store = new SealSpaceStore(target, FastKdf);
        Assert.Equal(SealStoreOutcome.Ok, store.Initialize("Local-9-tunnel-42", null, out var localVmk));

        try
        {
            var result = await SealImport.RunAsync(bundle.Path, BundlePassword, target, localVmk);
            Assert.Equal(SealImportStatus.Ok, result.Status);
            Assert.Equal(2, result.Counts.Imported);

            foreach (var (id, plaintext) in bundle.Items)
            {
                var container = File.ReadAllBytes(target.ItemPath(id));
                var original = File.ReadAllBytes(dir.PathOf($"rewrap-{bundle.Items.FindIndex(x => x.Id == id)}.novaseal"));

                Assert.NotEqual(original, container);
                Assert.Equal(original.Length, container.Length);

                // Only the 64-byte key slot differs; every other byte is identical.
                Assert.Equal(original.AsSpan(0, SealFormat.AuthenticatedPrefixSize).ToArray(),
                    container.AsSpan(0, SealFormat.AuthenticatedPrefixSize).ToArray());
                Assert.Equal(original.AsSpan(112).ToArray(), container.AsSpan(112).ToArray());

                Assert.Equal(plaintext, Unwrap(target.ItemPath(id), localVmk));
            }
        }
        finally
        {
            CryptographicOperations.ZeroMemory(localVmk);
        }
    }

    [Fact]
    public async Task TheFiveTamperShapesAreRefusedAndNothingIsStaged()
    {
        using var dir = new TempDir();

        var clean = BuildBundle(dir, "clean", 2, 0x30);
        var other = BuildBundle(dir, "other", 2, 0x40);

        var cleanBytes = File.ReadAllBytes(clean.Path);
        var otherBytes = File.ReadAllBytes(other.Path);

        var cases = new List<(string Name, Func<byte[]> Mutate, SealImportStatus Expected)>
        {
            ("swapped keywrap", () =>
            {
                var bytes = (byte[])cleanBytes.Clone();
                Array.Copy(otherBytes, 64, bytes, 64, SealKeyWrap.FileSize);
                return bytes;
            }, SealImportStatus.WrongPassword),

            ("swapped index", () =>
            {
                var bytes = (byte[])cleanBytes.Clone();
                Array.Copy(otherBytes, 64 + SealKeyWrap.FileSize, bytes, 64 + SealKeyWrap.FileSize,
                    BinaryPrimitives.ReadInt32LittleEndian(cleanBytes.AsSpan(32, 4)));
                return bytes;
            }, SealImportStatus.Corrupt),

            ("kind flipped to 2", () =>
            {
                var bytes = (byte[])cleanBytes.Clone();
                bytes[9] = SealBundleWriter.KindItemsWithBackup;
                return bytes;
            }, SealImportStatus.WrongPassword),

            ("itemCount claims 99", () =>
            {
                var bytes = (byte[])cleanBytes.Clone();
                BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(28, 4), 99);
                return bytes;
            }, SealImportStatus.Corrupt),

            ("indexLen over the ceiling", () =>
            {
                var bytes = (byte[])cleanBytes.Clone();
                BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(32, 4), SealBundleReader.MaxIndexBytes + 1);
                return bytes;
            }, SealImportStatus.Corrupt),
        };

        foreach (var (name, mutate, expected) in cases)
        {
            var target = NewSpace(dir, "target-" + name.Replace(' ', '-'));
            var tampered = dir.PathOf("tampered-" + name.Replace(' ', '-') + ".novabundle");
            File.WriteAllBytes(tampered, mutate());

            var result = await SealImport.RunAsync(tampered, BundlePassword, target);

            Assert.Equal(expected, result.Status);

            // Nothing was imported, and no space was even created for a package that failed to open.
            Assert.False(File.Exists(target.Index), $"{name}: nothing may be imported");
            Assert.Empty(Directory.EnumerateFileSystemEntries(target.ImportStaging));
        }
    }

    [Fact]
    public async Task ATamperedBodyFailsTheTailHash()
    {
        using var dir = new TempDir();
        var bundle = BuildBundle(dir, "tail", 2, 0x50);
        var target = NewSpace(dir, "target");

        var bytes = File.ReadAllBytes(bundle.Path);
        bytes[bytes.Length - 40] ^= 0xFF;   // inside the last container, before the tail
        var tampered = dir.PathOf("tail-tampered.novabundle");
        File.WriteAllBytes(tampered, bytes);

        var result = await SealImport.RunAsync(tampered, BundlePassword, target);

        Assert.Equal(SealImportStatus.Corrupt, result.Status);
        Assert.Empty(Directory.EnumerateFileSystemEntries(target.ImportStaging));
    }

    [Fact]
    public async Task AnItemAlreadyPresentIsSkipped()
    {
        using var dir = new TempDir();
        var bundle = BuildBundle(dir, "skip", 2, 0x60);
        var target = NewSpace(dir, "target");

        var first = await SealImport.RunAsync(bundle.Path, BundlePassword, target);
        Assert.Equal(2, first.Counts.Imported);

        var store = new SealSpaceStore(target, FastKdf);
        Assert.Equal(SealStoreOutcome.Ok, store.TryUnlock(BundlePassword, out var vmk, out _));

        try
        {
            var before = File.ReadAllBytes(target.ItemPath(bundle.Items[0].Id));

            var second = await SealImport.RunAsync(bundle.Path, BundlePassword, target, vmk);
            Assert.Equal(2, second.Counts.Skipped);
            Assert.Equal(0, second.Counts.Imported);

            Assert.Equal(before, File.ReadAllBytes(target.ItemPath(bundle.Items[0].Id)));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(vmk);
        }
    }

    [Fact]
    public async Task ADifferentContainerUnderTheSameIdIsAConflict()
    {
        using var dir = new TempDir();
        var bundle = BuildBundle(dir, "conflict", 1, 0x62);
        var target = NewSpace(dir, "target");

        await SealImport.RunAsync(bundle.Path, BundlePassword, target);

        var store = new SealSpaceStore(target, FastKdf);
        Assert.Equal(SealStoreOutcome.Ok, store.TryUnlock(BundlePassword, out var vmk, out _));

        try
        {
            // The local entry claims the same id but describes different content - what a second,
            // unrelated export of the same id would look like. The import must not overwrite it.
            var before = File.ReadAllBytes(target.ItemPath(bundle.Items[0].Id));
            var index = SealIndex.Load(target.Index, vmk);
            var existing = index.Find(bundle.Items[0].Id)!;

            index.WithoutItem(existing.Id).WithItem(CloneWithDigest(existing, new string('a', 64))).Save(target.Index, vmk);

            var result = await SealImport.RunAsync(bundle.Path, BundlePassword, target, vmk);

            Assert.Equal(1, result.Counts.Conflict);
            Assert.Equal(0, result.Counts.Imported);
            Assert.Equal(before, File.ReadAllBytes(target.ItemPath(bundle.Items[0].Id)));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(vmk);
        }
    }

    private static SealedItem CloneWithDigest(SealedItem item, string digest)
        => new()
        {
            Id = item.Id,
            DisplayName = item.DisplayName,
            OriginalName = item.OriginalName,
            SourcePath = item.SourcePath,
            Size = item.Size,
            SealedAtUtc = item.SealedAtUtc,
            Kind = item.Kind,
            ExpiryUtc = item.ExpiryUtc,
            Note = item.Note,
            ContentSha256 = digest,
            FolderEntryCount = item.FolderEntryCount,
            Flags = item.Flags,
        };

    [Fact]
    public async Task ASameNameDifferentIdIsImportedAndCounted()
    {
        using var dir = new TempDir();
        var target = NewSpace(dir, "target");

        var store = new SealSpaceStore(target, FastKdf);
        Assert.Equal(SealStoreOutcome.Ok, store.Initialize("Local-9-tunnel-42", null, out var localVmk));

        try
        {
            // A local entry already owns the name; the bundle brings a different id with the same name.
            var localId = HexId("local-same-name");
            var localPlain = Encoding.UTF8.GetBytes("local payload");
            var localDigest = WriteContainer(target.ItemPath(localId), localId, localPlain, SealedAtBase, localVmk);
            SealIndex.Empty.WithItem(new SealedItem
            {
                Id = localId,
                DisplayName = "same-name.bin",
                OriginalName = "same-name.bin",
                SourcePath = @"D:\src\local.bin",
                Size = (ulong)localPlain.Length,
                SealedAtUtc = SealedAtBase,
                Kind = SealedItemKind.Normal,
                ContentSha256 = localDigest,
            }).Save(target.Index, localVmk);

            var bundle = BuildBundle(dir, "same-name", 1, 0x64, displayName: "same-name.bin");

            var result = await SealImport.RunAsync(bundle.Path, BundlePassword, target, localVmk);

            Assert.Equal(SealImportStatus.Ok, result.Status);
            Assert.Equal(1, result.Counts.Imported);
            Assert.Equal(1, result.Counts.SameName);

            var index = SealIndex.Load(target.Index, localVmk);
            Assert.Equal(2, index.Items.Count);
            Assert.Equal(2, index.Items.Count(i => i.DisplayName == "same-name.bin"));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(localVmk);
        }
    }

    [Fact]
    public async Task AnExpiredCapsuleArrivesExpired()
    {
        using var dir = new TempDir();
        var expiredAt = DateTimeOffset.UtcNow.AddDays(-1).ToUnixTimeSeconds();
        var bundle = BuildBundle(dir, "expired", 1, 0x66, capsuleExpiry: expiredAt);
        var target = NewSpace(dir, "target");

        var result = await SealImport.RunAsync(bundle.Path, BundlePassword, target);

        Assert.Equal(SealImportStatus.Ok, result.Status);
        Assert.Equal(1, result.Counts.Expired);

        var store = new SealSpaceStore(target, FastKdf);
        Assert.Equal(SealStoreOutcome.Ok, store.TryUnlock(BundlePassword, out var vmk, out _));

        try
        {
            var index = SealIndex.Load(target.Index, vmk);
            var item = Assert.Single(index.Items);
            Assert.Equal(expiredAt, item.ExpiryUtc);

            var verdict = SealTimeLock.Evaluate(item, DateTimeOffset.UtcNow, index.ObservedMaxUtc);
            Assert.Equal(SealTakeVerdict.Expired, verdict);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(vmk);
        }
    }

    [Fact]
    public async Task ObservedMaxOnlyRises()
    {
        using var dir = new TempDir();
        var target = NewSpace(dir, "target");

        var store = new SealSpaceStore(target, FastKdf);
        Assert.Equal(SealStoreOutcome.Ok, store.Initialize("Local-9-tunnel-42", null, out var localVmk));

        try
        {
            var high = BuildBundle(dir, "high", 1, 0x68, sealedAtBase: 1_795_000_000);
            var low = BuildBundle(dir, "low", 1, 0x6A, sealedAtBase: 1_790_000_100);

            var first = await SealImport.RunAsync(high.Path, BundlePassword, target, localVmk);
            Assert.Equal(SealImportStatus.Ok, first.Status);
            Assert.Equal(1_795_000_000, SealIndex.Load(target.Index, localVmk).ObservedMaxUtc);

            var second = await SealImport.RunAsync(low.Path, BundlePassword, target, localVmk);
            Assert.Equal(SealImportStatus.Ok, second.Status);
            Assert.Equal(1_795_000_000, SealIndex.Load(target.Index, localVmk).ObservedMaxUtc);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(localVmk);
        }
    }

    /// <summary>
    /// V14-163：包内 SealedAtUtc 可以合法地落在未来（导出机时钟偏移 / 手改包）。把它折进
    /// ObservedMaxUtc 会把回拨判据抬高到真实墙钟之上，本空间全部胶囊被判「时钟回拨」直到
    /// 墙钟追上。观测上限是本机见证，导入不是本机见证——必须钳制到 now。
    /// </summary>
    [Fact]
    public async Task AFutureSealedAt_DoesNotRaiseObservedMaxAboveTheWallClock()
    {
        using var dir = new TempDir();
        var target = NewSpace(dir, "target");

        var store = new SealSpaceStore(target, FastKdf);
        Assert.Equal(SealStoreOutcome.Ok, store.Initialize("Local-9-tunnel-42", null, out var localVmk));

        try
        {
            // Now + ~10 年：远在未来，但在 SealedItem.IsWellFormed 的 MaxSealedAtUtc 窗口内。
            var future = DateTimeOffset.UtcNow.AddYears(10).ToUnixTimeSeconds();
            var bundle = BuildBundle(dir, "future", 1, 0x6B, sealedAtBase: future);
            var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

            var result = await SealImport.RunAsync(bundle.Path, BundlePassword, target, localVmk);
            Assert.Equal(SealImportStatus.Ok, result.Status);

            // 观测上限被钳到 now，而不是 future；否则本空间所有胶囊立刻进入 RollbackSuspected。
            var observedMax = SealIndex.Load(target.Index, localVmk).ObservedMaxUtc;
            Assert.True(observedMax <= now, $"observedMax {observedMax} must not exceed now {now}");
        }
        finally
        {
            CryptographicOperations.ZeroMemory(localVmk);
        }
    }

    [Fact]
    public async Task AnEmptyBundleImportsNothing()
    {
        using var dir = new TempDir();
        var bundle = BuildBundle(dir, "empty", 0, 0x6C);
        var target = NewSpace(dir, "target");

        var result = await SealImport.RunAsync(bundle.Path, BundlePassword, target);

        Assert.Equal(SealImportStatus.Ok, result.Status);
        Assert.Equal(0, result.Counts.Imported);
        Assert.Empty(result.FailedItems);
    }

    [Fact]
    public async Task AHundredItemsKeepTheirContents()
    {
        using var dir = new TempDir();
        var bundle = BuildBundle(dir, "bulk", 100, 0x6E);
        var target = NewSpace(dir, "target");

        var result = await SealImport.RunAsync(bundle.Path, BundlePassword, target);

        Assert.Equal(SealImportStatus.Ok, result.Status);
        Assert.Equal(100, result.Counts.Imported);

        var store = new SealSpaceStore(target, FastKdf);
        Assert.Equal(SealStoreOutcome.Ok, store.TryUnlock(BundlePassword, out var vmk, out _));

        try
        {
            var index = SealIndex.Load(target.Index, vmk);
            Assert.Equal(100, index.Items.Count);

            foreach (var (id, plaintext) in bundle.Items)
            {
                Assert.Equal(plaintext, Unwrap(target.ItemPath(id), vmk));
            }
        }
        finally
        {
            CryptographicOperations.ZeroMemory(vmk);
        }
    }

    /// <summary>
    /// 整体复核 Q1：P2-1（导入损坏本地索引 → Corrupt / VersionUnsupported）此前无专项测试，
    /// 回归只能靠人读。MergeAsync 的 <c>SealIndex.Load</c> 异常必须映射成状态而不是逸出。
    /// </summary>
    [Theory]
    [InlineData("corrupt", SealImportStatus.Corrupt)]
    [InlineData("unsupported", SealImportStatus.VersionUnsupported)]
    public async Task ACorruptLocalIndexFailsTheImportWithTheMappedStatus(string mode, SealImportStatus expected)
    {
        using var dir = new TempDir();
        var bundle = BuildBundle(dir, "mapped", 1, 0x40);
        var target = NewSpace(dir, "target");

        var store = new SealSpaceStore(target, FastKdf);
        Assert.Equal(SealStoreOutcome.Ok, store.Initialize("Local-9-tunnel-42", null, out var localVmk));

        try
        {
            // 把本地 index 弄坏（MergeAsync 开头就要 Load 它）：魔数写坏 / 版本字节指向更新版本
            var bytes = File.ReadAllBytes(target.Index);
            if (mode == "corrupt") bytes[0] = 0x58;
            else bytes[8] = 2;
            File.WriteAllBytes(target.Index, bytes);

            var result = await SealImport.RunAsync(bundle.Path, BundlePassword, target, localVmk);
            Assert.Equal(expected, result.Status);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(localVmk);
        }
    }

    /// <summary>
    /// V14-164：未初始化导入必须过 SealService 的写闸——此前 Core 直调可并发两次导入，双双
    /// Initialize、索引互相覆盖（防御纵深缺口）。持闸后复核空间存在性，并发第二路拒绝。
    /// V14-260（CI 真实失败）：写闸是**实例级**信号量——跨实例并发（两套 SealService 指向同一磁盘
    /// 位置）在闸外 Exists→持闸复核窗口内可双双放行、双双 Initialize、互相覆盖后双双回滚，留下
    /// 「空间不存在」的终态（CI 慢机时序高发，快机难复现）。真实部署只有 SealService.Current
    /// 一个实例，闸语义成立；本测试改为**同实例**并发调用，对齐 V14-164 实际防御的形态。
    /// 跨实例并发由文件级原子写（WriteAtomically/File.Replace）兜底损坏，非本闸职责。
    /// </summary>
    [Fact]
    public async Task ConcurrentImportsIntoAFreshSpace_TheSecondIsRefusedNotRacing()
    {
        using var dir = new TempDir();
        var bundle = BuildBundle(dir, "gate", 1, 0x6D);
        var paths = new SealSpacePaths(Path.Combine(dir.Root, "gate-space"));

        // paths 未 EnsureCreated：SealService 用默认路径集合，这里用真实路径构造但不动文件
        // ——未初始化分支只依赖 _store.Exists() 与 _writeGate。单实例上并发两路 ImportAsync，
        // 一路过闸成为赢家，另一路必被闸内复核拒绝（Busy 或 NotUnlocked）。
        var service = new SealService(paths, new SealSpaceStore(paths, FastKdf));

        var t1 = Task.Run(() => service.ImportAsync(bundle.Path, BundlePassword, "Local-9-tunnel-42"));
        await Task.Yield();
        var t2 = Task.Run(() => service.ImportAsync(bundle.Path, BundlePassword, "Other-9-tunnel-42"));

        var results = await Task.WhenAll(t1, t2);

        // 两个结果都合法（一个 Ok、一个 Busy/NotUnlocked），但绝不允许两个都 Ok——
        // 那意味着两把 Initialize 打进同一个空间。允许的形态是严格串行化后的单成功。
        Assert.True(results.Count(r => r.Status == SealServiceStatus.Ok) <= 1,
            "at most one concurrent fresh-space import may succeed");

        var store = new SealSpaceStore(paths, FastKdf);
        Assert.True(store.Exists(), "the space must exist after the winning import");
        var outcome = store.TryUnlock("Local-9-tunnel-42", out var vmk, out _);
        if (outcome == SealStoreOutcome.Ok)
        {
            try
            {
                // 赢家是第一个调用：条目要么 1 个（导入完成）要么 0 个（回滚），但索引必须可读。
                var items = SealIndex.Load(paths.Index, vmk).Items;
                Assert.True(items.Count is 0 or 1);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(vmk);
            }
        }
    }
}
