using PCL.Network.Loaders;

namespace PCL.Network;

public sealed class NetManager
{
    private static readonly Lazy<NetManager> _instance = new(() => new NetManager());
    public static NetManager Instance => _instance.Value;

    public Dictionary<string, DownloadFile> Files { get; } = new();
    public object LockFiles { get; } = new();
    public SafeList<LoaderDownload> Tasks { get; } = new();

    public int FileRemain
    {
        get
        {
            lock (LockFiles)
            {
                return Files.Values.Count(file => file.State != NetState.Finished);
            }
        }
    }

    public long Speed => DownloadResourceManager.DownloadSpeed;

    public int ConnectionCount => DownloadResourceManager.ActiveConnectionCount;

    public void Start(LoaderDownload task)
    {
        lock (LockFiles)
        {
            Tasks.Remove(task);
            Tasks.Add(task);
            foreach (var file in task.files)
                Files[file.LocalPath] = file;
        }
    }

    public void Finish(LoaderDownload task)
    {
        lock (LockFiles)
        {
            Tasks.Remove(task);
            foreach (var file in task.files)
                Files.Remove(file.LocalPath);
        }
    }
}