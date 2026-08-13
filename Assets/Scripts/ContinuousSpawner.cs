using System.Collections;
using UnityEngine;

/// <summary>
/// 在运行时持续生成指定数量的预制件，并根据指定时间间隔完成生成。
/// 附加在一个空物体上，使用 Inspector 调整参数。
/// </summary>
public class ContinuousSpawner : MonoBehaviour {
    [Header("生成配置")]
    [Tooltip("要生成的预制件")]
    public GameObject prefab;
    [Tooltip("要生成的物体总数量")]
    public int spawnCount = 10;
    [Tooltip("在多少秒内完成生成（秒）")]
    public float duration = 5f;

    [Header("大小范围 (缩放)")]
    [Tooltip("随机缩放最小值 (统一缩放)")]
    public float minScale = 1f;
    [Tooltip("随机缩放最大值 (统一缩放)")]
    public float maxScale = 1f;

    public int startColorIndex = -1;

    void Start() {
        // 仅在运行时触发生成
        StartCoroutine(SpawnRoutine());
    }

    private IEnumerator SpawnRoutine() {
        if (prefab == null || spawnCount <= 0 || duration <= 0f)
            yield break;

        float interval = duration / spawnCount;

        for (int i = 0; i < spawnCount; i++) {
            // 在生成器位置创建实例
            var instance = Instantiate(prefab, transform.position, Quaternion.identity);

            // 等比例随机缩放
            float s = Random.Range(minScale, maxScale);
            instance.transform.localScale = Vector3.one * s;

            if (startColorIndex >= 0) {
                var entry = ColorLibrary.GetEntry(startColorIndex + i);
                
                // —— 把“主色”应用到 go 本体 —— 
                var primary = entry.Primary;
                if (instance.TryGetComponent<SpriteRenderer>(out var sr)) {
                    sr.color = primary;
                } else if (instance.TryGetComponent<MeshRenderer>(out var mr) && mr.material.HasProperty("_Color")) {
                    mr.material.color = primary;
                }

                // —— 如果有子物体，就把“配色”赋给第一个子物体 —— 
                if (instance.transform.childCount > 0) {
                    var child = instance.transform.GetChild(0).gameObject;
                    var secondary = entry.Secondary;

                    if (child.TryGetComponent<SpriteRenderer>(out var csr)) {
                        csr.color = secondary;
                    } else if (child.TryGetComponent<MeshRenderer>(out var cmr) && cmr.material.HasProperty("_Color")) {
                        cmr.material.color = secondary;
                    }
                }

                //save colorData
                ColorEntry data = instance.AddComponent<ColorEntry>();
                data.colorData.Assign(entry);
            }

            // 等待下一次生成
            yield return new WaitForSeconds(interval);
        }
    }
}
