using System.Diagnostics;

namespace PCL.Core.Platform;

/// <summary>进程环境变量处理。</summary>
public interface IProcessEnvironmentService
{
    void PrependPathVariable(ProcessStartInfo startInfo, string path);
}