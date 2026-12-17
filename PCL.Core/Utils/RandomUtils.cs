namespace PCL.Core.Utils;

using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// 提供随机数和集合随机操作的实用方法。
/// </summary>
public static class RandomUtils {
    private static readonly Random _SharedRandom = Random.Shared;

    /// <summary>
    /// 生成指定范围内的随机整数（包含 min 和 max）。
    /// </summary>
    /// <param name="min">范围下限（包含）。</param>
    /// <param name="max">范围上限（包含）。</param>
    /// <returns>随机整数，范围为 [min, max]。</returns>
    /// <exception cref="ArgumentOutOfRangeException">当 <paramref name="min"/> 大于 <paramref name="max"/> 时抛出。</exception>
    public static int NextInt(int min, int max) {
        return min > max ? throw new ArgumentOutOfRangeException(nameof(min), "最小值不能大于最大值") : _SharedRandom.Next(min, max + 1);
    }
}
