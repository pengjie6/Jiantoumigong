using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 激励广告弹窗
/// </summary>
public class AdConfirm : MonoBehaviour
{
    private static AdConfirm instance;

    [SerializeField] private Button btnClose;
    [SerializeField] private Button btnConfirm;
    [Tooltip("弹窗上显示金币数量的节点（不给数量时可自动隐藏）")]
    [SerializeField] private GameObject valueRoot;
    [SerializeField] private Text valueText;
    private Action onCompleted;

    /// <summary>不指定金币数量时按原样显示预制体里的内容。</summary>
    public static void Show(Action callBack)
    {
        Show(-1, callBack);
    }

    /// <summary>
    /// 显示激励广告确认框。
    /// coinAmount > 0 时把弹窗上的数量改成实际发放的金币数，传 -1 则隐藏数量（例如「看广告复活」不发金币）。
    /// </summary>
    public static void Show(int coinAmount, Action callBack)
    {
        if (instance == null)
        {
            // 加载 AdConfirm 预制体
            GameObject prefab = Resources.Load<GameObject>("AdConfirm");
            if (prefab == null)
            {
                Debug.LogError("AdConfirm 预制体未找到，请确保其位于 Resources 文件夹中。");
                return;
            }

            // 实例化 AdConfirm
            GameObject adConfirmInstance = Instantiate(prefab);
            instance = adConfirmInstance.GetComponent<AdConfirm>();

            if (instance == null)
            {
                Debug.LogError("AdConfirm 脚本未附加到预制体上，请检查预制体设置。");
                Destroy(adConfirmInstance);
                return;
            }
        }

        // 设置回调并显示弹窗
        instance.onCompleted = callBack;
        instance.SetCoinAmount(coinAmount);

        // 弹窗必须盖在主界面之上：主 Canvas 的 sortingOrder 也是 0，
        // 只靠“运行时实例化在后面”这一层保证，在部分小游戏容器/机型上会被结算面板挡住，
        // 表现就是玩家点了按钮却什么也看不到。这里显式把排序抬高。
        var canvas = instance.GetComponent<Canvas>();
        if (canvas != null)
        {
            canvas.overrideSorting = true;
            canvas.sortingOrder = 200;
        }

        instance.gameObject.SetActive(true);
        Debug.Log($"[广告] 打开激励视频确认弹窗，金币={coinAmount}");
    }

    private void SetCoinAmount(int amount)
    {
        bool showAmount = amount > 0;

        if (valueRoot != null)
        {
            valueRoot.SetActive(showAmount);
        }

        if (showAmount && valueText != null)
        {
            valueText.text = amount.ToString();
        }
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        //gameObject.SetActive(false);
        btnClose?.onClick.AddListener(this.OnClose);
        btnConfirm?.onClick.AddListener(this.OnConfirm);
    }


    private void OnClose()
    {
        this.gameObject.SetActive(false);
    }

    void OnConfirm()
    {
        Debug.Log("[广告] 确认按钮点击");
#if UNITY_EDITOR
        onCompleted?.Invoke();
        this.OnClose();
#else
        if (AdManager.Instance == null)
        {
            Debug.LogError("[广告] 场景里没有 AdManager，无法播放广告");
            OnAdError("广告服务未初始化");
            return;
        }
        AdManager.Instance.ShowRewardedVideoAd(OnAdWatched, OnAdError);
#endif
    }

    private void OnAdWatched()
    {
        Debug.Log("广告观看完成");
        onCompleted?.Invoke();
        OnClose();
    }

    private void OnAdError(string errorMessage)
    {
        Debug.LogError($"广告播放失败: {errorMessage}");
        // 加载 AdError 预制体
        GameObject adErrorPrefab = Resources.Load<GameObject>("AdError");
        if (adErrorPrefab != null)
        {
            // 实例化 AdError
            GameObject adErrorInstance = Instantiate(adErrorPrefab, transform.position, Quaternion.identity);
            // 1 秒后销毁实例
            Destroy(adErrorInstance, 1.5f);
        }
        else
        {
            Debug.LogError("AdError 预制体未找到，请确保其位于 Resources 文件夹中。");
        }
    }
}
