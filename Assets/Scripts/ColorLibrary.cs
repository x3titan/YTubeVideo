// 文件：ColorLibrary.cs
using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using UnityEngine;

public class ColorEntry : MonoBehaviour {
    public ColorEntryData colorData = new ColorEntryData();
}

/// <summary>
/// 单条记录，包含主色、配色及名称
/// </summary>
public class ColorEntryData {
    public Color Primary;
    public Color Secondary;
    public string Name = "";
    public string Name2 = "";

    public ColorEntryData() {
        Primary = ColorLibrary.baseColors[0];
        Secondary = ColorLibrary.baseColors[0];
        Name = ColorLibrary.baseNames[0];
        Name2 = "";
    }

    public ColorEntryData(Color primary, Color secondary, string name, string name2) {
        Primary = primary;
        Secondary = secondary;
        Name = name;
        Name2 = name2;
    }

    public void Assign(ColorEntryData other) {
        Primary = other.Primary;
        Secondary = other.Secondary;
        Name = other.Name;
        Name2 = other.Name2;
    }
}

/// <summary>
/// 提供 10×10 = 100 条配色记录，按记录号 0–99 索引
/// </summary>
public static class ColorLibrary {
    // 10 种“主色/配色”基础色和名称
    public static Color32[] baseColors = new Color32[] {
        new Color32(228,  26,  28, 255), // Crimson Red
        new Color32( 55, 126, 184, 255), // Ocean Blue
        new Color32( 77, 175,  74, 255), // Forest Green
        new Color32(152,  78, 163, 255), // Violet Purple
        new Color32(255, 127,   0, 255), // Sunset Orange
        new Color32(255, 255,  51, 255), // Sunflower Yellow
        new Color32(166,  86,  40, 255), // Earth Brown
        new Color32(247, 129, 191, 255), // Blossom Pink
        new Color32(153, 153, 153, 255), // Steel Gray
        new Color32(  0, 255, 255, 255)  // Aqua Cyan
    };
    public static string[] baseNames = new string[] {
        "Crimson Red", "Ocean Blue", "Forest Green", "Violet Purple",
        "Sunset Orange", "Sunflower Yellow", "Earth Brown", "Blossom Pink",
        "Steel Gray",   "Aqua Cyan"
    };

    // 所有条目的容器
    private static readonly List<ColorEntryData> _entries;

    static ColorLibrary() {
        _entries = new List<ColorEntryData>(100);
        InitializeEntries();
    }

    static private void InitializeEntries() {
        // 1) 前 10 条：纯色（主色=配色）
        for (int i = 0; i < 10; i++) {
            _entries.Add(new ColorEntryData(
                baseColors[i],
                baseColors[i],
                baseNames[i],
                baseNames[i]
            ));
        }
        // 2) 剩下 90 条：主色≠配色，依主循环、配循环顺序填充
        for (int p = 0; p < 10; p++) {
            for (int s = 0; s < 10; s++) {
                if (p == s) continue; // 跳过已做过的纯色
                string comboName = $"{baseNames[p]} & {baseNames[s]}";
                _entries.Add(new ColorEntryData(
                    baseColors[s],
                    baseColors[p],
                    baseNames[p],
                    baseNames[s]
                ));
            }
        }
    }

    /// <summary>
    /// 总共条目数（100）
    /// </summary>
    static public int Count => _entries.Count;

    /// <summary>
    /// 按记录号获取一条配色：主色、配色和名称
    /// 超出范围时自动循环（如 index=100 → 0，101 → 1，-1 → Count-1）
    /// </summary>
    /// <param name="index">任意整数序号</param>
    static public ColorEntryData GetEntry(int index) {
        int count = _entries.Count;
        if (count == 0)
            throw new InvalidOperationException("ColorLibrary 中没有任何条目。");

        // 取模并处理负数，保证结果在 [0, count-1]
        int wrapped = ((index % count) + count) % count;
        return _entries[wrapped];
    }
}
