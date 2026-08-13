using UnityEngine;

public abstract class TrayModeBase : ScriptableObject {
    /// <summary>
    /// 计算当前偏移
    /// </summary>
    /// <param name="baseOffset">第 n 个 Tray 排列后的初始偏移</param>
    /// <param name="time">Time.time</param>
    /// <param name="count">总 Tray 数量</param>
    /// <param name="spacing">Tray 之间的间距</param>
    /// <returns>最终偏移值</returns>
    public abstract Vector2 getPosition(int index, float time);
}