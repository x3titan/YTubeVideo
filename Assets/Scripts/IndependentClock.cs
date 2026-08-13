using UnityEngine;

/// <summary>
/// 独立时钟，行为类似 Time.time，支持重置、暂停和恢复操作。
/// </summary>
[System.Serializable]
public class IndependentClock {
    // 记录开始时间点
    private float _startTime;
    // 暂停时保存的已过时间
    private float _elapsed;
    // 暂停状态标记
    private bool _paused;

    // 构造器：自动重置
    public IndependentClock() {
        _elapsed = 0f; 
        //Reset();
    }

    /// <summary>
    /// 返回自创建或重置以来的累计时间（秒），暂停时返回暂停前的数值。
    /// </summary>
    public float time {
        get {
            return _paused ? _elapsed : Time.time - _startTime;
        }
    }

    /// <summary>
    /// 时钟是否处于暂停状态
    /// </summary>
    public bool isPaused => _paused;

    /// <summary>
    /// 重置时钟：清零并进入运行状态
    /// </summary>
    public void Reset() {
        _startTime = Time.time;
        _elapsed = 0f;
    }

    /// <summary>
    /// 暂停时钟，记录当前累计时间
    /// </summary>
    public void Pause() {
        if (!_paused) {
            _elapsed = Time.time - _startTime;
            _paused = true;
        }
    }

    /// <summary>
    /// 恢复时钟，使其从暂停时刻继续计时
    /// </summary>
    public void Resume() {
        if (_paused) {
            _startTime = Time.time - _elapsed;
            _paused = false;
        }
    }
}
