using System.Collections.Generic;
using PCL.Core.Utils.OS;

namespace PCL.Core.Platform;

/// <summary>硬件信息采集服务。由 Windows 平台实现，<see cref="HardwareInfo" /> 只负责汇总状态。</summary>
public interface IHardwareInfo
{
    string? GetCpuName();

    IReadOnlyList<HardwareInfo.GpuInfo> GetGpus();
}