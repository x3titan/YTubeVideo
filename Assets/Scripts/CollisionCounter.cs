using System;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// 统计进入当前物体触发区域的次数，并在达到指定阈值时执行回调。
/// </summary>
[RequireComponent(typeof(PolygonCollider2D))]
public class CollisionCounter : MonoBehaviour {
    [Header("Collision Count")]

    [Space]
    [Tooltip("将场景中子物体的 Text (TMP) 拖到这里")]
    [SerializeField] private TMP_Text counterText;

    [Tooltip("从哪个数字开始倒计数，0为无效")]
    [SerializeField] public int antiCounterNumber = 0;

    [Tooltip("当前已触发次数，可通过脚本外部访问或修改")]
    [SerializeField] private int count;
    /// <summary>
    /// 外部访问或修改的计数属性
    /// </summary>
    public int Count {
        get => count;
        set => count = value;
    }

    private int threshold = int.MaxValue;
    private UnityAction callback;

    /// <summary>
    /// 设置达到几次触发后执行回调。
    /// </summary>
    /// <param name="threshold">触发次数阈值</param>
    /// <param name="callback">达到阈值时执行的函数</param>
    public void SetThreshold(int threshold, UnityAction callback) {
        this.threshold = threshold;
        this.callback = callback;
    }

    private void Awake() {
        // 初始化计数
        count = 0;
    }

    private void OnTriggerEnter2D(Collider2D other) {
        // 进入触发区，计数加一
        count++;
        UpdateDisplay();
        if (count == threshold && callback != null) {
            callback.Invoke();
        }
    }

    void OnCollisionEnter2D(Collision2D col) {
        count++;
        UpdateDisplay();
        if (count == threshold && callback != null) {
            callback.Invoke();
        }
    }

    private void UpdateDisplay() {
        if (counterText != null) {
            string text = count.ToString();
            if (antiCounterNumber > 0) {
                int a = antiCounterNumber - count;
                if (a <= 0) a = 0;
                text = a.ToString();
            }
            counterText.text = text;
        }
    }
}
