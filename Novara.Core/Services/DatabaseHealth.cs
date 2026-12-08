using System.IO;
using System.Security.Cryptography;
using Novara.Models;

namespace Novara.Services;

public enum DataFileIntegrity { DigestVerified, EncryptedStructured, Failed }

public static class DatabaseHealth
{




    public static int CountOrphanMemoEntries(NovaraDatabase db)
        => db == null ? 0
            : CountOrphanMemoEntries(db.MemoGroups.Select(g => g.Id), db.MemoEntries.Select(e => e.GroupId));




    public static int CountOrphanMemoEntries(IEnumerable<Guid> groupIds, IEnumerable<Guid?> entryGroupIds)
    {
        var known = new HashSet<Guid>(groupIds);
        return entryGroupIds.Count(g => g != null && !known.Contains(g.Value));
    }












    public static DataFileIntegrity VerifyDataFile(string path)
    {
        try
        {
            if (!File.Exists(path)) return DataFileIntegrity.Failed;
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            if (fs.Length < NovaraStore.HeaderSize) return DataFileIntegrity.Failed;
            var header = new byte[NovaraStore.HeaderSize];
            fs.ReadExactly(header);
            if (BitConverter.ToUInt32(header, 0) != NovaraStore.Magic) return DataFileIntegrity.Failed;
            var ver = header[4];
            var flag = header[5];


            if (ver != NovaraStore.FileVersionLegacy && ver != NovaraStore.FileVersionCurrent
                && ver != NovaraStore.FileVersionKdfHardened && ver != NovaraStore.FileVersionMainV5)
                return DataFileIntegrity.Failed;







            if (ver == NovaraStore.FileVersionMainV5)
            {
                if (fs.Length < NovaraStore.HeaderSizeV5) return DataFileIntegrity.Failed;
                if (flag != NovaraStore.FlagPlain && flag != NovaraStore.FlagEncrypted) return DataFileIntegrity.Failed;
                var v5h = new byte[NovaraStore.HeaderSizeV5];
                fs.Position = 0;
                fs.ReadExactly(v5h);


                if (flag == NovaraStore.FlagPlain)
                    for (int i = 6; i <= 14; i++) if (v5h[i] != 0) return DataFileIntegrity.Failed;
                var v5Stored = v5h.AsSpan(31, 32).ToArray();


                if (flag == NovaraStore.FlagEncrypted && fs.Length < NovaraStore.HeaderSizeV5 + 12 + 16 + 1) return DataFileIntegrity.Failed;
                fs.Position = NovaraStore.HeaderSizeV5;
                if (!SHA256.HashData(fs).AsSpan().SequenceEqual(v5Stored)) return DataFileIntegrity.Failed;
                return flag == NovaraStore.FlagEncrypted ? DataFileIntegrity.EncryptedStructured : DataFileIntegrity.DigestVerified;
            }

            if (flag == NovaraStore.FlagEncrypted)
            {




                var isGcm = ver == NovaraStore.FileVersionCurrent || ver == NovaraStore.FileVersionKdfHardened;



                var minBody = isGcm ? 12 + 16 + 1 : 32;
                return fs.Length >= NovaraStore.HeaderSize + minBody
                    ? DataFileIntegrity.EncryptedStructured
                    : DataFileIntegrity.Failed;
            }
            if (flag != NovaraStore.FlagPlain) return DataFileIntegrity.Failed;
            if (ver != NovaraStore.FileVersionLegacy) return DataFileIntegrity.Failed;


            fs.Position = NovaraStore.HeaderSize;
            var stored = header.AsSpan(6, 16).ToArray();
            return MD5.HashData(fs).AsSpan().SequenceEqual(stored)
                ? DataFileIntegrity.DigestVerified
                : DataFileIntegrity.Failed;
        }
        catch
        {
            return DataFileIntegrity.Failed;
        }
    }
}
