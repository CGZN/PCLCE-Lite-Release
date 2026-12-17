using System.Text.RegularExpressions;
using static PCL.Comp;

namespace PCL;

public static partial class LocalComp
{
    private static readonly Regex RegexIsJarFile = JarFile();

    public static List<CompLoaderType> GetCurrentVersionModLoader()
    {
        var modLoaders = new List<CompLoaderType>();
        var instance = LauncherState.SelectedInstance;
        if (instance is null)
            return modLoaders;

        if (instance.Info.HasForge)
            modLoaders.Add(CompLoaderType.Forge);

        if (instance.Info.HasNeoForge)
            modLoaders.Add(CompLoaderType.NeoForge);

        if (instance.Info.HasFabric)
            modLoaders.Add(CompLoaderType.Fabric);

        if (instance.Info.HasQuilt)
            modLoaders.AddRange([CompLoaderType.Fabric, CompLoaderType.Quilt]);

        if (instance.Info.HasLiteLoader)
            modLoaders.Add(CompLoaderType.LiteLoader);

        if (modLoaders.Count == 0)
            modLoaders.AddRange(
            [
                CompLoaderType.Forge,
                CompLoaderType.NeoForge,
                CompLoaderType.Fabric,
                CompLoaderType.LiteLoader,
                CompLoaderType.Quilt
            ]);

        return modLoaders;
    }

    public static string GetPathNameByCompType(CompType theType)
    {
        return theType switch
        {
            CompType.Mod => "mods",
            CompType.ResourcePack => "resourcepacks",
            CompType.Shader => "shaderpacks",
            CompType.Schematic => "schematics",
            CompType.World => "saves",
            _ => "Nothing"
        };
    }

    public static LocalCompFile? GetModLocalCompByKeywords(
        McInstance instance,
        string[] modIds,
        string mainKeyword,
        params string[] keywords)
    {
        if (!instance.Modable)
            return null;

        var modFolder = $"{instance.PathInstance}mods";
        if (!Directory.Exists(modFolder))
            return null;

        foreach (var file in Directory.EnumerateFiles(modFolder, $"*{mainKeyword}*"))
        {
            var lowerFilePath = file.ToLower();
            if (!RegexIsJarFile.IsMatch(lowerFilePath))
                continue;

            if (keywords.Length > 0 && !keywords.Any(lowerFilePath.Contains))
                continue;

            var localComp = new LocalCompFile(file);
            localComp.Load();
            if (modIds.Any(modId => (localComp.ModId ?? "") == modId))
                return localComp;
        }

        return null;
    }

    [GeneratedRegex(@"\.jar(\.disabled)?$")]
    private static partial Regex JarFile();
}