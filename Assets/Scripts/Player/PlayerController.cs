using UnityEngine;

namespace DreamJourney.Player
{
    [RequireComponent(typeof(Rigidbody2D))]
    public class PlayerController : MonoBehaviour
    {
        [Header("移动")]
        public float moveSpeed = 8f;
        public float acceleration = 80f;
        public float deceleration = 80f;

        [Header("跳跃")]
        public float jumpForce = 15f;
        public float fallMultiplier = 2.5f;
        public float lowJumpMultiplier = 2f;
        public float coyoteTime = 0.12f;
        public float jumpBufferTime = 0.12f;
        [Tooltip("最大跳跃次数，2 = 二段跳")]
        public int maxJumps = 2;

        [Header("地面检测")]
        public Transform groundCheck;
        public Vector2 groundCheckSize = new Vector2(0.6f, 0.1f);
        public LayerMask groundLayer;

        [Header("上下移动（可选）")]
        public bool enableVerticalControl = false;

        [Header("动画")]
        public Animator animator;
        public SpriteRenderer spriteRenderer;
        [Tooltip("速度大于此值播 Walk，小于等于播 Idle")]
        public float runThreshold = 0.1f;
        [Tooltip("Walk 播放倍率系数，1 = 与移动速度 1:1")]
        public float walkSpeedScale = 1f;
        [Tooltip("勾选后离地强制切 Idle；不勾则空中保持当前状态")]
        public bool freezeWalkInAir = false;

        private Rigidbody2D rb;
        private float moveInputX;
        private float moveInputY;
        private bool jumpHeld;
        private float coyoteCounter;
        private float jumpBufferCounter;
        private bool isGrounded;

        private int jumpsLeft;              // 剩余跳跃次数
        private bool jumpKeyReleased = true; // 空格松开过才允许再次触发

        private static readonly int SpeedHash = Animator.StringToHash("speed");
        private static readonly int SpeedNormalizedHash = Animator.StringToHash("speedNormalized");

        void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            rb.freezeRotation = true;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            if (animator == null) animator = GetComponent<Animator>();
            if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            if (enableVerticalControl) rb.gravityScale = 0f;

            jumpsLeft = maxJumps;
            jumpKeyReleased = true;
        }

        void Update()
        {
            moveInputX = Input.GetAxisRaw("Horizontal");
            moveInputY = Input.GetAxisRaw("Vertical");
            jumpHeld = Input.GetKey(KeyCode.Space);

            // 松开空格 -> 解锁，允许下一次跳跃（防止按住连跳/自动二段跳）
            if (Input.GetKeyUp(KeyCode.Space))
                jumpKeyReleased = true;

            // 按下且已解锁 -> 写入跳跃缓冲，并上锁
            if (Input.GetKeyDown(KeyCode.Space) && jumpKeyReleased)
            {
                jumpBufferCounter = jumpBufferTime;
                jumpKeyReleased = false;
            }

            // 朝向翻转
            if (Mathf.Abs(moveInputX) > 0.01f && spriteRenderer != null)
                spriteRenderer.flipX = moveInputX < 0f;
        }

        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;

            jumpBufferCounter -= dt;

            // 地面检测
            isGrounded = groundCheck != null &&
                         Physics2D.OverlapBox(groundCheck.position, groundCheckSize, 0f, groundLayer);

            // 落地重置跳跃次数；离地走土狼时间
            if (isGrounded)
            {
                coyoteCounter = coyoteTime;
                jumpsLeft = maxJumps;
            }
            else
            {
                coyoteCounter -= dt;

                // 土狼过期且第一跳还没用：扣掉第一跳机会，空中只保留二段跳（1 次）
                if (coyoteCounter <= 0f && jumpsLeft == maxJumps)
                    jumpsLeft = maxJumps - 1;
            }

            // 执行跳跃（地面跳 / 土狼跳 / 二段跳统一走这里）
            if (!enableVerticalControl && jumpBufferCounter > 0f && jumpsLeft > 0)
            {
                rb.velocity = new Vector2(rb.velocity.x, jumpForce);
                jumpsLeft--;
                jumpBufferCounter = 0f;
                coyoteCounter = 0f;
                jumpKeyReleased = false;   // 跳后必须松开再按才能触发下一段
            }

            // 水平移动
            float targetX = moveInputX * moveSpeed;
            float rate = Mathf.Abs(targetX) > 0.01f ? acceleration : deceleration;
            float newX = Mathf.MoveTowards(rb.velocity.x, targetX, rate * dt);
            rb.velocity = new Vector2(newX, rb.velocity.y);

            if (enableVerticalControl)
            {
                rb.velocity = new Vector2(rb.velocity.x, moveInputY * moveSpeed);
                UpdateAnimator();
                return;
            }

            // 跳跃手感：下落更快 / 松手短跳
            if (rb.velocity.y < 0f)
            {
                rb.velocity += Vector2.up * Physics2D.gravity.y * (fallMultiplier - 1f) * dt;
            }
            else if (rb.velocity.y > 0f && !jumpHeld)
            {
                rb.velocity += Vector2.up * Physics2D.gravity.y * (lowJumpMultiplier - 1f) * dt;
            }

            UpdateAnimator();
        }

        /// <summary>
        /// 玩家重生后重置跳跃与动画状态，避免残留跳跃缓冲或空中状态。
        /// </summary>
        public void ResetForRespawn()
        {
            if (rb != null)
            {
                rb.velocity = Vector2.zero;
                rb.angularVelocity = 0f;
            }

            jumpsLeft = maxJumps;
            coyoteCounter = 0f;
            jumpBufferCounter = 0f;
            jumpKeyReleased = true;

            UpdateAnimator();
        }

        void UpdateAnimator()
        {
            if (animator == null) return;
            float vx = Mathf.Abs(rb.velocity.x);

            float speedValue = freezeWalkInAir && !isGrounded ? 0f : vx;
            animator.SetFloat(SpeedHash, speedValue);

            float normalized = Mathf.Max(vx / moveSpeed, 0.5f);
            animator.SetFloat(SpeedNormalizedHash, normalized * walkSpeedScale);
        }

        void OnDrawGizmosSelected()
        {
            if (groundCheck == null) return;
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireCube(groundCheck.position, groundCheckSize);
        }
    }
}
