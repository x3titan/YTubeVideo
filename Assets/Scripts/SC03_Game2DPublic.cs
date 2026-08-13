using JetBrains.Annotations;
using System.Collections;
using UnityEngine;

[ExecuteAlways]
public class SC03_Game2DPublic : MonoBehaviour {
    public static SC03_Game2DPublic Instance { get; private set; }

    [HideInInspector] public CameraController cameraController;

    private void Awake() {
        // 如果已经有实例且不是自己，直接销毁多余的
        if (Instance != null && Instance != this) {
            Destroy(gameObject);
            return;
        }

        // 否则设为单例，并在切换场景时保留
        Instance = this;

        if (Application.isPlaying)
            DontDestroyOnLoad(gameObject);
    }

    private void Start() {
        cameraController = GameObject.Find("CameraController").GetComponent<CameraController>();

        if (!Application.isPlaying) return;

        StartCoroutine(GameStart());
    }

    private IEnumerator GameStart() {
        yield return StartCoroutine(
            cameraController.MoveToAreaRoutine(
                "CA_Title",
                CameraController.MoveAlgorithm.Instant,
                0f
            )
        );
        yield return new WaitForSeconds(2f);
        TrayGroupV2 ball = GameObject.Find("TrayGroupV2 Ball").GetComponent<TrayGroupV2>();
        ball.moveMode = TrayGroupV2.MoveMode.Disabled;

        CollisionCounter cc;
        cc = GameObject.Find("CollisionCounter").GetComponent<CollisionCounter>();
        cc.SetThreshold(2, () => {
            cameraController.MoveToArea(
                "CA_01",
                CameraController.MoveAlgorithm.EaseInOut,
                1f
            );
        });

        cc = GameObject.Find("CollisionCounter (1)").GetComponent<CollisionCounter>();
        cc.SetThreshold(4, () => {
            cameraController.MoveToArea(
                "CA_02",
                CameraController.MoveAlgorithm.EaseInOut,
                1f
            );
        });

        cc = GameObject.Find("CounterGate").GetComponent<CollisionCounter>();
        cc.antiCounterNumber = 20;
        cc.SetThreshold(20, () => {
            cc.gameObject.SetActive(false);
        });


        yield break;

        // 跳转并等待 1 秒
        yield return StartCoroutine(
            cameraController.MoveToAreaRoutine(
                "CA_01",
                CameraController.MoveAlgorithm.Instant,
                1f
            )
        );

        // 再等 3 秒
        yield return new WaitForSeconds(3f);

        // 第二次移动并等待完成
        yield return StartCoroutine(
            cameraController.MoveToAreaRoutine(
                "CA_02",
                CameraController.MoveAlgorithm.EaseInOut,
                1.5f
            )
        );

        yield return new WaitForSeconds(3f);

        // 继续后续的区域切换...
        yield return StartCoroutine(
            cameraController.MoveToAreaRoutine(
                "CA_03",
                CameraController.MoveAlgorithm.EaseOut,
                10f
            )
        );

        yield return new WaitForSeconds(30f);

        yield return StartCoroutine(
            cameraController.MoveToAreaRoutine(
                "CA_Main",
                CameraController.MoveAlgorithm.EaseInOut,
                10f
            )
        );
    }

    private void OnDestroy() {
        // 如果单例被销毁，清空引用
        if (Instance == this)
            Instance = null;
    }



}
