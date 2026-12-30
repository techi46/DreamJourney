using UnityEngine;

namespace DreamJourney.Mechanisms
{
    /// <summary>
    /// 可推动木箱：负责动态刚体、重力、冻结旋转等物理设置。
    /// 玩家通过普通 2D 物理碰撞即可从左右两侧推动木箱，无需修改玩家控制器。
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D))]
    public class PushableBox : MonoBehaviour
    {
        [Header("物理设置")]
        [Tooltip("木箱质量，越大推动越吃力")]
        [SerializeField] private float mass = 3f;
        [SerializeField] private float gravityScale = 1f;
        [Tooltip("空气阻力，让木箱松开后自然减速")]
        [SerializeField] private float linearDrag = 0.5f;

        [Header("推动限制")]
        [Tooltip("木箱被推动时的最大水平速度")]
        [SerializeField] private float maxPushSpeed = 2.2f;
        [Tooltip("没有玩家接触时的水平减速度，避免木箱滑行过远")]
        [SerializeField] private float stopDeceleration = 25f;
        [Tooltip("可以推动木箱的层（默认 Player 层）")]
        [SerializeField] private LayerMask pusherLayers = 1 << 8;

        private Rigidbody2D body;
        private BoxCollider2D boxCollider;

        public Rigidbody2D Body => body != null ? body : (body = GetComponent<Rigidbody2D>());
        public BoxCollider2D BoxCollider => boxCollider != null ? boxCollider : (boxCollider = GetComponent<BoxCollider2D>());
        public Bounds BoxBounds => BoxCollider.bounds;

        private void Awake()
        {
            ApplyPhysicsSettings();
        }

        private void OnValidate()
        {
            mass = Mathf.Max(0.1f, mass);
            maxPushSpeed = Mathf.Max(0f, maxPushSpeed);
            stopDeceleration = Mathf.Max(0f, stopDeceleration);
        }

        /// <summary>把 Inspector 中的参数同步到 Rigidbody2D。</summary>
        public void ApplyPhysicsSettings()
        {
            body = GetComponent<Rigidbody2D>();
            boxCollider = GetComponent<BoxCollider2D>();

            body.bodyType = RigidbodyType2D.Dynamic;
            body.mass = Mathf.Max(0.1f, mass);
            body.gravityScale = gravityScale;
            body.drag = Mathf.Max(0f, linearDrag);
            body.constraints = RigidbodyConstraints2D.FreezeRotation;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        }

        private void FixedUpdate()
        {
            if (body == null) return;

            Vector2 velocity = body.velocity;

            // 限制被推动时的水平速度，避免木箱被高速玩家撞飞
            velocity.x = Mathf.Clamp(velocity.x, -maxPushSpeed, maxPushSpeed);

            // 玩家没有接触木箱时快速停稳，便于把木箱停在压力板上
            bool touchingPusher = boxCollider != null && boxCollider.IsTouchingLayers(pusherLayers);
            if (!touchingPusher)
            {
                velocity.x = Mathf.MoveTowards(velocity.x, 0f, stopDeceleration * Time.fixedDeltaTime);
            }

            body.velocity = velocity;
        }
    }
}
