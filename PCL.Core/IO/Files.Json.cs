using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using PCL.Core.Logging;
using PCL.Core.Utils;

namespace PCL.Core.IO;

public static partial class Files
{

    /// <summary>
    ///     合并两个 JSON 对象，源 JSON 覆盖目标 JSON 的同名键，数组去重合并。
    /// </summary>
    /// <param name="target">目标 JSON 对象。</param>
    /// <param name="source">源 JSON 对象，优先级高于目标对象。</param>
    /// <returns>合并后的 JSON 对象。如果输入无效，返回源或目标的深拷贝。</returns>
    /// <exception cref="ArgumentNullException">如果 target 和 source 均为 null，则抛出异常。</exception>
    public static JsonNode MergeJson(JsonNode target, JsonNode source)
    {
        if (target is null && source is null)
            throw new ArgumentNullException(nameof(target), "目标和源 JSON 不能同时为 null。");

        if (target is not JsonObject targetObj || source is not JsonObject sourceObj)
            return source.DeepClone();

        var result = (JsonObject)targetObj.DeepClone(); // 克隆以避免修改原始对象

        foreach (var (key, sourceValue) in sourceObj)
        {
            var targetValue = result[key];

            switch (sourceValue)
            {
                case null:
                    continue;

                case JsonObject when targetValue is JsonObject:
                    result[key] = MergeJson(targetValue, sourceValue);
                    break;

                case JsonArray sourceArray when targetValue is JsonArray targetArray:
                {
                    var uniqueValues = new HashSet<string>(StringComparer.Ordinal);
                    JsonArray mergedArray = [];

                    foreach (var item in targetArray)
                    {
                        if (item is null) continue;

                        var itemStr = item.ToJsonString();
                        if (uniqueValues.Add(itemStr)) mergedArray.Add(item.DeepClone());
                    }

                    foreach (var item in sourceArray)
                    {
                        if (item is null) continue;

                        var itemStr = item.ToJsonString();
                        if (uniqueValues.Add(itemStr)) mergedArray.Add(item.DeepClone());
                    }

                    result[key] = mergedArray;
                    break;
                }

                default:
                    result[key] = sourceValue.DeepClone();
                    break;
            }
        }

        return result;
    }
}