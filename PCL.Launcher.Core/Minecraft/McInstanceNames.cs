using System.IO;

namespace PCL;

/// <summary>实例目录可用名称的生成与去重。</summary>
public static class McInstanceNames
{
    /// <summary>
    ///     在指定游戏目录下生成不与既有实例目录重名的名称，重名时依次追加序号。
    /// </summary>
    /// <param name="folder">游戏目录；为空时直接返回基础名</param>
    /// <param name="baseName">基础名称</param>
    public static string GetAvailableName(string? folder, string baseName)
    {
        if (string.IsNullOrEmpty(folder))
            return baseName;

        var versionsFolder = Path.Combine(folder, "versions");
        var name = baseName;
        var index = 2;
        while (Directory.Exists(Path.Combine(versionsFolder, name)))
        {
            name = $"{baseName} ({index})";
            index++;
        }

        return name;
    }
}
