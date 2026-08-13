using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class RankZone : MonoBehaviour {
    public GameObject rankItemPrefab; // 右边 UI 行的预制体
    public Transform rankListParent;  // UI 父节点，用于生成列表
    public int maxCount = 10;         // 显示前几名

    private List<ColorEntry> entries = new List<ColorEntry>();

    private void OnTriggerEnter2D(Collider2D other) {
        ColorEntry entry = other.GetComponent<ColorEntry>();
        if (entry != null && !entries.Contains(entry)) {
            entries.Add(entry);
            UpdateRankDisplay();
        }
    }

    private void OnTriggerExit2D(Collider2D other) {
        ColorEntry entry = other.GetComponent<ColorEntry>();
        if (entry != null && entries.Contains(entry)) {
            //entries.Remove(entry);
            //UpdateRankDisplay();
        }
    }

    void UpdateRankDisplay() {
        // 清空旧的 UI
        foreach (Transform child in rankListParent)
            Destroy(child.gameObject);

        // 排序（可自定义排序规则，这里按进入顺序）
        for (int i = 0; i < Mathf.Min(maxCount, entries.Count); i++) {
            var rankItem = Instantiate(rankItemPrefab, rankListParent);
            var text = rankItem.GetComponentInChildren<TextMeshProUGUI>();
            text.text = $"{i + 1}. {entries[i].colorData.Name}";
            text.color = entries[i].colorData.Primary; // 🎯 设置字体颜色为主颜色
        }
    }

    void OnDrawGizmosSelected() {
        var c = GetComponent<BoxCollider2D>();
        if (c == null) return;
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireCube(c.bounds.center, c.bounds.size);
    }

}
