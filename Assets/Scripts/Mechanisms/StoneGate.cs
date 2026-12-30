using System.Collections;
using UnityEngine;

namespace DreamJourney.Mechanisms
{
    /// <summary>
    /// 石板门：默认关闭并阻挡玩家；收到压力板信号后平滑淡出关闭贴图、显示开启拱门并禁用阻挡碰撞体。
    /// </summary>
    public class StoneGate : MonoBehaviour
    {
        [Header("阻挡碰撞体")]
        [SerializeField] private BoxCollider2D blockingCollider;

        [Header("显示")]
        [Tooltip("关闭状态贴图（石板门），打开时淡出")]
        [SerializeField] private SpriteRenderer closedRenderer;
        [Tooltip("开启状态贴图（拱门通道），始终显示在底层")]
        [SerializeField] private SpriteRenderer openRenderer;

        [Header("过渡")]
        [Tooltip("开/关过渡时长（秒）")]
        [SerializeField] private float transitionDuration = 0.25f;
        [SerializeField] private bool startsOpen = false;

        private Coroutine transitionRoutine;
        private bool isOpen;

        public bool IsOpen => isOpen;

        private void Awake()
        {
            if (blockingCollider == null) blockingCollider = GetComponent<BoxCollider2D>();
        }

        private void Start()
        {
            ApplyState(startsOpen, true);
        }

        /// <summary>供压力板调用：打开或关闭石门。</summary>
        public void SetOpen(bool open)
        {
            ApplyState(open, false);
        }

        private void ApplyState(bool open, bool immediate)
        {
            if (isOpen == open && !immediate) return;
            isOpen = open;

            // 打开时立即禁用阻挡碰撞体，关闭时立即重新启用
            if (blockingCollider != null)
            {
                blockingCollider.enabled = !open;
            }

            if (closedRenderer != null)
            {
                if (transitionRoutine != null)
                {
                    StopCoroutine(transitionRoutine);
                    transitionRoutine = null;
                }

                float targetAlpha = open ? 0f : 1f;
                if (immediate || transitionDuration <= 0f || !gameObject.activeInHierarchy)
                {
                    SetClosedAlpha(targetAlpha);
                }
                else
                {
                    transitionRoutine = StartCoroutine(FadeClosedVisual(targetAlpha));
                }
            }
        }

        private IEnumerator FadeClosedVisual(float targetAlpha)
        {
            float startAlpha = closedRenderer.color.a;
            float elapsed = 0f;
            while (elapsed < transitionDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / transitionDuration);
                SetClosedAlpha(Mathf.Lerp(startAlpha, targetAlpha, t));
                yield return null;
            }

            SetClosedAlpha(targetAlpha);
            transitionRoutine = null;
        }

        private void SetClosedAlpha(float alpha)
        {
            if (closedRenderer == null) return;
            Color color = closedRenderer.color;
            color.a = alpha;
            closedRenderer.color = color;
        }
    }
}
