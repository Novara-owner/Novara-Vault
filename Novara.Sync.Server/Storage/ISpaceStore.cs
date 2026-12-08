namespace Novara.Sync.Server.Storage;







public interface ISpaceStore
{
    bool SpaceExists(string spaceId);
    SpaceRecord? GetSpace(string spaceId);








    void SaveSpace(SpaceRecord space, bool requireExisting = false);








    void UpdateSpace(string spaceId, Action<SpaceRecord> mutate);












    IReadOnlyList<SpaceRecord> ListSpaces();




















    void DeleteSpace(string spaceId);

    IReadOnlyList<DeviceRecord> GetDevices(string spaceId);
    DeviceRecord? GetDevice(string spaceId, string deviceId);



    void SaveDevice(string spaceId, DeviceRecord device, bool requireExisting = true);







    void TouchDevice(string spaceId, string deviceId, DateTime lastSeenAt);

    IReadOnlyList<VersionRecord> GetVersions(string spaceId);




    void SaveVersions(string spaceId, IReadOnlyList<VersionRecord> versions, bool requireExisting = true);








    void SaveVersionsAndUpdateSpace(string spaceId, IReadOnlyList<VersionRecord> versions,
        Action<SpaceRecord> mutate, bool requireExisting = true)
    {
        SaveVersions(spaceId, versions, requireExisting);
        UpdateSpace(spaceId, mutate);
    }

    void WriteBlob(string spaceId, VersionRecord version, ReadOnlyMemory<byte> payload);



    void WriteBlob(string spaceId, VersionRecord version, byte[] payload)
        => WriteBlob(spaceId, version, (ReadOnlyMemory<byte>)payload);
    byte[]? ReadBlob(string spaceId, VersionRecord version);




    void WriteChunk(string spaceId, string chunkId, byte[] data);




    bool ChunkExists(string spaceId, string chunkId);


    byte[]? ReadChunk(string spaceId, string chunkId);


    string? ChunkPath(string spaceId, string chunkId);


    Dictionary<string, long> ChunkSizes(string spaceId);


    List<string> PruneChunks(string spaceId, ISet<string> keepChunkIds);


    void DeleteBlob(string spaceId, VersionRecord version);
}


public class SpaceStoreException : Exception
{
    public SpaceStoreException(string message) : base(message) { }
    public SpaceStoreException(string message, Exception inner) : base(message, inner) { }
}








public sealed class SpaceGoneException : SpaceStoreException
{
    public SpaceGoneException(string message) : base(message) { }
}
