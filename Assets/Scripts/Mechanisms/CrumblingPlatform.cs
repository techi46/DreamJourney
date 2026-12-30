using UnityEngine;

namespace DreamJourney.Mechanisms
{
    /// <summary>
    /// 通用坍塌平台：玩家从上方站上平台并持续站立达到设定时间后，
    /// 依次经历「抖动 → 受重力下落 → 消失 → 自动重生」。
    /// 每个实例独立维护自己的计时器与状态，可通过 Inspector 单独调整参数。
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer), typeof(BoxCollider2D), typeof(Rigidbody2D))]
    public class CrumblingPlatform : MonoBehaviour
    {
        public enum CollapseState
        {
            Idle,
            Shaking,
            Falling,
            Disappeared
        }

        [Header("坍塌触发")]
        [Tooltip("玩家在平台顶部持续站立多少秒后开始坍塌")]
        [SerializeField] private float standTimeBeforeCollapse = 1f;

        [Header("抖动阶段")]
        [Tooltip("抖动持续时间（秒）")]
        [SerializeField] private float shakeDuration = 0.4f;
        [Tooltip("抖动幅度（世界单位）")]
        [SerializeField] private float shakeAmplitude = 0.06f;
        [Tooltip("抖动频率（次/秒）")]
        [SerializeField] private float shakeFrequency = 30f;

        [Header("下落阶段")]
        [Tooltip("下落时 Rigidbody2D 使用的重力倍率")]
        [SerializeField] private float fallGravityScale = 2f;
        [Tooltip("开始下落后经过多少秒消失")]
        [SerializeField] private float disappearTime = 1.5f;
        [Tooltip("平台下落超过该距离后也会消失；0 表示只按时间判定")]
        [SerializeField] private float disappearDistance = 25f;

        [Header("重生阶段")]
        [Tooltip("是否在消失后自动重生；关闭后平台坍塌后永久消失")]
        [SerializeField] private bool autoRespawn = true;
        [Tooltip("消失后等待多少秒重生")]
        [SerializeField] private float respawnDelay = 3f;

        [Header("顶部接触判定")]
        [Tooltip("玩家碰撞体底部允许低于平台顶面的最大距离，用于排除从下方接触")]
        [SerializeField] private float topContactTolerance = 0.15f;
        [Tooltip("接触法线竖直分量阈值，用于排除侧面碰撞")]
        [SerializeField] private float topNormalThreshold = 0.5f;

        private SpriteRenderer[] spriteRenderers;
        private Sprite[] initialSprites;
        private Color[] initialColors;
        private bool[] initialRendererEnabled;

        private Collider2D[] platformColliders;
        private bool[] initialColliderEnabled;
        private BoxCollider2D topCollider;
        private Rigidbody2D body;

        private Vector3 initialLocalPosition;
        private Quaternion initialLocalRotation;
        private Vector3 initialLocalScale;

        private CollapseState currentState = CollapseState.Idle;
        private float standTimer;
        private float shakeTimer;
        private float fallTimer;
        private float fallStartY;
        private float respawnTimer;
        private bool playerOnTop;

        public CollapseState CurrentState => currentState;
        public float StandTimer => standTimer;
        public bool IsPlayerOnTop => playerOnTop;

        private void Awake()
        {
            CacheComponentsAndInitialState();
            ResetPhysicsToIdle();
        }

        private void OnValidate()
        {
            standTimeBeforeCollapse = Mathf.Max(0f, standTimeBeforeCollapse);
            shakeDuration = Mathf.Max(0f, shakeDuration);
            shakeAmplitude = Mathf.Max(0f, shakeAmplitude);
            shakeFrequency = Mathf.Max(0.1f, shakeFrequency);
            fallGravityScale = Mathf.Max(0f, fallGravityScale);
            disappearTime = Mathf.Max(0.01f, disappearTime);
            disappearDistance = Mathf.Max(0f, disappearDistance);
            respawnDelay = Mathf.Max(0f, respawnDelay);
            topContactTolerance = Mathf.Max(0f, topContactTolerance);
            topNormalThreshold = Mathf.Clamp01(topNormalThreshold);
        }

        private void CacheComponentsAndInitialState()
        {
            body = GetComponent<Rigidbody2D>();
            topCollider = GetComponent<BoxCollider2D>();

            // 缓存所有 SpriteRenderer 与碰撞体，兼容由多个子 Sprite 组成的平台整体抖动/下落/隐藏
            spriteRenderers = GetComponentsInChildren<SpriteRenderer>(true);
            initialSprites = new Sprite[spriteRenderers.Length];
            initialColors = new Color[spriteRenderers.Length];
            initialRendererEnabled = new bool[spriteRenderers.Length];
            for (int i = 0; i < spriteRenderers.Length; i++)
            {
                initialSprites[i] = spriteRenderers[i].sprite;
                initialColors[i] = spriteRenderers[i].color;
                initialRendererEnabled[i] = spriteRenderers[i].enabled;
            }

            platformColliders = GetComponentsInChildren<Collider2D>(true);
            initialColliderEnabled = new bool[platformColliders.Length];
            for (int i = 0; i < platformColliders.Length; i++)
            {
                initialColliderEnabled[i] = platformColliders[i].enabled;
            }

            initialLocalPosition = transform.localPosition;
            initialLocalRotation = transform.localRotation;
            initialLocalScale = transform.localScale;
        }

        private void FixedUpdate()
        {
            if (currentState != CollapseState.Idle)
            {
                playerOnTop = false;
                return;
            }

            if (playerOnTop)
            {
                standTimer += Time.fixedDeltaTime;
                if (standTimer >= standTimeBeforeCollapse)
                {
                    BeginShake();
                }
            }
            else
            {
                // 玩家离开顶部后立即取消计时，下次踩上重新计时
                standTimer = 0f;
            }

            playerOnTop = false;
        }

        private void Update()
        {
            switch (currentState)
            {
                case CollapseState.Shaking:
                    UpdateShaking();
                    break;
                case CollapseState.Falling:
                    UpdateFalling();
                    break;
                case CollapseState.Disappeared:
                    UpdateDisappeared();
                    break;
            }
        }

        private void OnCollisionStay2D(Collision2D collision)
        {
            if (currentState != CollapseState.Idle) return;
            if (collision == null || collision.collider == null) return;

            // 只有玩家可以触发坍塌
            if (!collision.collider.CompareTag("Player")) return;

            if (IsTopContact(collision))
            {
                playerOnTop = true;
            }
        }

        /// <summary>
        /// 判断本次碰撞是否属于「玩家站在平台顶部」：
        /// 玩家碰撞体底部必须贴近平台顶面，并且存在竖直方向的接触法线，
        /// 从而排除侧面碰撞与从下方顶撞。
        /// </summary>
        private bool IsTopContact(Collision2D collision)
        {
            if (topCollider == null) return false;

            float platformTop = topCollider.bounds.max.y;
            if (collision.collider.bounds.min.y < platformTop - topContactTolerance)
            {
                return false;
            }

            for (int i = 0; i < collision.contactCount; i++)
            {
                ContactPoint2D contact = collision.GetContact(i);
                if (Mathf.Abs(contact.normal.y) >= topNormalThreshold)
                {
                    return true;
                }
            }

            return false;
        }

        private void BeginShake()
        {
            if (shakeDuration <= 0f)
            {
                BeginFall();
                return;
            }

            currentState = CollapseState.Shaking;
            shakeTimer = 0f;
            standTimer = 0f;
            playerOnTop = false;
        }

        private void UpdateShaking()
        {
            shakeTimer += Time.deltaTime;

            float progress = Mathf.Clamp01(shakeTimer / shakeDuration);
            float damping = 1f - 0.35f * progress;
            float phase = shakeTimer * shakeFrequency * Mathf.PI * 2f;
            float offsetX = Mathf.Sin(phase) * shakeAmplitude * damping;
            float offsetY = Mathf.Cos(phase * 0.85f) * shakeAmplitude * 0.5f * damping;

            // 抖动期间只移动表现层，碰撞体保持启用，玩家仍可正常站立
            transform.localPosition = initialLocalPosition + new Vector3(offsetX, offsetY, 0f);

            if (shakeTimer >= shakeDuration)
            {
                transform.localPosition = initialLocalPosition;
                BeginFall();
            }
        }

        private void BeginFall()
        {
            currentState = CollapseState.Falling;
            fallTimer = 0f;
            transform.localPosition = initialLocalPosition;
            fallStartY = transform.position.y;

            // 开始下落时立即禁用碰撞体，玩家无法继续站立，也避免下落时与玩家异常碰撞
            SetCollidersEnabled(false);

            // 切换为受重力影响的下落状态：只允许沿 Y 轴下落
            body.simulated = true;
            body.bodyType = RigidbodyType2D.Dynamic;
            body.constraints = RigidbodyConstraints2D.FreezeRotation | RigidbodyConstraints2D.FreezePositionX;
            body.gravityScale = Mathf.Max(0f, fallGravityScale);
            body.velocity = Vector2.zero;
            body.angularVelocity = 0f;
            body.position = transform.position;
        }

        private void UpdateFalling()
        {
            fallTimer += Time.deltaTime;

            float droppedDistance = fallStartY - transform.position.y;
            bool timeUp = fallTimer >= disappearTime;
            bool distanceUp = disappearDistance > 0f && droppedDistance >= disappearDistance;

            if (timeUp || distanceUp)
            {
                Disappear();
            }
        }

        private void Disappear()
        {
            currentState = CollapseState.Disappeared;
            respawnTimer = 0f;

            // 隐藏 Sprite 而不是销毁对象，便于后续重生
            for (int i = 0; i < spriteRenderers.Length; i++)
            {
                if (spriteRenderers[i] != null) spriteRenderers[i].enabled = false;
            }

            SetCollidersEnabled(false);

            body.velocity = Vector2.zero;
            body.angularVelocity = 0f;
            body.simulated = false;
        }

        private void UpdateDisappeared()
        {
            if (!autoRespawn) return;

            respawnTimer += Time.deltaTime;
            if (respawnTimer >= respawnDelay)
            {
                Respawn();
            }
        }

        /// <summary>
        /// 恢复到初始状态：初始位置/旋转/缩放、初始 Sprite、碰撞体与不受重力的刚体状态。
        /// </summary>
        private void Respawn()
        {
            transform.localPosition = initialLocalPosition;
            transform.localRotation = initialLocalRotation;
            transform.localScale = initialLocalScale;

            for (int i = 0; i < spriteRenderers.Length; i++)
            {
                if (spriteRenderers[i] == null) continue;
                spriteRenderers[i].sprite = initialSprites[i];
                spriteRenderers[i].color = initialColors[i];
                spriteRenderers[i].enabled = initialRendererEnabled[i];
            }

            for (int i = 0; i < platformColliders.Length; i++)
            {
                if (platformColliders[i] != null) platformColliders[i].enabled = initialColliderEnabled[i];
            }

            ResetPhysicsToIdle();
            body.position = transform.position;
            body.rotation = transform.eulerAngles.z;

            standTimer = 0f;
            shakeTimer = 0f;
            fallTimer = 0f;
            respawnTimer = 0f;
            playerOnTop = false;
            currentState = CollapseState.Idle;
        }

        private void ResetPhysicsToIdle()
        {
            body.simulated = true;
            body.bodyType = RigidbodyType2D.Dynamic;
            body.gravityScale = 0f;
            body.constraints = RigidbodyConstraints2D.FreezeAll;
            body.sleepMode = RigidbodySleepMode2D.NeverSleep;
            body.velocity = Vector2.zero;
            body.angularVelocity = 0f;
        }

        private void SetCollidersEnabled(bool enabled)
        {
            for (int i = 0; i < platformColliders.Length; i++)
            {
                if (platformColliders[i] != null) platformColliders[i].enabled = enabled;
            }
        }
    }
}
