using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace FModa
{
    /// <summary>
    /// 场景切换的全屏过场遮罩：默认「缓慢变黑 → 加载场景 → 缓慢变亮」。
    ///
    /// 由 GF 在启动时创建，作为 GF（DontDestroyOnLoad）的子对象跨场景常驻；
    /// 自建一块排序最高的 ScreenSpaceOverlay Canvas，过场期间整块屏幕被遮罩盖住并挡住 UI 输入，
    /// 因此加载场景与初始化新流程的过程都不会暴露给玩家。
    ///
    /// 之后如果要换成一段过场动画（视频 / Animator / 预制体），只需替换
    /// <see cref="FadeToBlack"/> / <see cref="FadeFromBlack"/> 的实现，
    /// FlowManager 里「变黑 → 加载 → 变亮」的调用顺序不用改。
    /// </summary>
    [DisallowMultipleComponent]
    public class SceneTransition : MonoBehaviour
    {
        /// <summary>遮罩画布排序：高于 TooltipOverlay(500) 与所有 gameplay UI。</summary>
        public const int SortingOrder = 32000;

        private Image curtain;

        private static SceneTransition instance;

        private static float ToBlackDuration =>
            GF.config != null ? Mathf.Max(0f, GF.config.sceneFadeToBlackDuration) : 0.5f;

        private static float FromBlackDuration =>
            GF.config != null ? Mathf.Max(0f, GF.config.sceneFadeFromBlackDuration) : 0.5f;

        private static Color CurtainColor =>
            GF.config != null ? GF.config.sceneFadeColor : Color.black;

        /// <summary>创建（或复用）过场遮罩；<paramref name="host"/> 通常传 GF 的 Transform。</summary>
        public static SceneTransition Create(Transform host)
        {
            if (instance != null) return instance;

            var go = new GameObject("SceneTransition", typeof(RectTransform));
            if (host != null)
                go.transform.SetParent(host, false);
            else
                DontDestroyOnLoad(go);

            instance = go.AddComponent<SceneTransition>();
            return instance;
        }

        private void Awake()
        {
            if (instance == null) instance = this;
            Build();
        }

        private void Build()
        {
            if (curtain != null) return;

            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = SortingOrder;

            // 让遮罩拦截 UI 点击；游戏里的物理射线不受影响，这里只保证过场期间界面不会被误触
            gameObject.AddComponent<GraphicRaycaster>();

            var curtainGo = new GameObject(
                "Curtain", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            curtainGo.transform.SetParent(transform, false);

            var rect = (RectTransform)curtainGo.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            curtain = curtainGo.GetComponent<Image>();
            curtain.color = new Color(CurtainColor.r, CurtainColor.g, CurtainColor.b, 0f);
            curtain.raycastTarget = true;

            curtainGo.SetActive(false);
        }

        /// <summary>变黑：透明 → 遮罩色。完成后保持不透明，等待场景加载。</summary>
        public IEnumerator FadeToBlack()
        {
            yield return Fade(0f, 1f, ToBlackDuration, keepVisible: true);
        }

        /// <summary>变亮：遮罩色 → 透明。完成后隐藏遮罩并恢复 UI 输入。</summary>
        public IEnumerator FadeFromBlack()
        {
            yield return Fade(1f, 0f, FromBlackDuration, keepVisible: false);
        }

        private IEnumerator Fade(float fromAlpha, float toAlpha, float duration, bool keepVisible)
        {
            Build();

            if (!curtain.gameObject.activeSelf)
                curtain.gameObject.SetActive(true);

            Color color = CurtainColor;
            color.a = fromAlpha;
            curtain.color = color;
            curtain.raycastTarget = true;

            if (duration > 0f)
            {
                float elapsed = 0f;
                while (elapsed < duration)
                {
                    // 用不受 timeScale 影响的时间，场景切换期间即使暂停也能完成过场
                    elapsed += Time.unscaledDeltaTime;
                    color.a = Mathf.Lerp(fromAlpha, toAlpha, Mathf.Clamp01(elapsed / duration));
                    curtain.color = color;
                    yield return null;
                }
            }

            color.a = toAlpha;
            curtain.color = color;

            if (!keepVisible)
            {
                curtain.raycastTarget = false;
                curtain.gameObject.SetActive(false);
            }
        }
    }
}
