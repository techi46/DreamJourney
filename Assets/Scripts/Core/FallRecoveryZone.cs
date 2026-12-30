using DreamJourney.Player;
using UnityEngine;

namespace DreamJourney.Core
{
    /// <summary>
    /// 玩家死亡/掉落回收区域：玩家进入触发区域时清除速度并送回出生点。
    /// 关卡底部的兜底区域和地刺危险区域都可以复用该组件。
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class FallRecoveryZone : MonoBehaviour
    {
        [Header("重生设置")]
        [Tooltip("玩家重生位置；留空时自动记录玩家进入关卡时的初始位置")]
        [SerializeField] private Transform respawnPoint;

        [Tooltip("两次重生之间的最小间隔（秒），防止短时间内重复触发")]
        [SerializeField] private float respawnCooldown = 0.5f;

        private float lastRespawnTime = -Mathf.Infinity;
        private Vector3 fallbackSpawnPosition;
        private bool hasFallbackSpawnPosition;

        private void Awake()
        {
            // 该组件只负责触发检测，运行时强制把碰撞体设为触发器，避免 Inspector 漏勾
            Collider2D[] colliders = GetComponents<Collider2D>();
            for (int i = 0; i < colliders.Length; i++)
            {
                if (colliders[i] != null)
                {
                    colliders[i].isTrigger = true;
                }
            }

            if (respawnPoint == null)
            {
                // 未手动指定出生点时，记录玩家进入关卡时的初始位置作为兜底
                GameObject player = GameObject.FindGameObjectWithTag("Player");
                if (player != null)
                {
                    fallbackSpawnPosition = player.transform.position;
                    hasFallbackSpawnPosition = true;
                }
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (other == null || !other.CompareTag("Player"))
            {
                return;
            }

            // 冷却时间内忽略后续触发，避免同一帧被多个地刺碰撞体重复判定死亡
            if (Time.time < lastRespawnTime + respawnCooldown)
            {
                return;
            }

            Rigidbody2D playerBody = other.attachedRigidbody;
            if (playerBody == null)
            {
                return;
            }

            Vector3 targetPosition;
            if (respawnPoint != null)
            {
                targetPosition = respawnPoint.position;
            }
            else if (hasFallbackSpawnPosition)
            {
                targetPosition = fallbackSpawnPosition;
            }
            else
            {
                Debug.LogWarning("[FallRecoveryZone] 未设置 respawnPoint，且场景中找不到 Tag 为 Player 的对象，无法重生。", this);
                return;
            }

            RespawnPlayer(playerBody, targetPosition);
        }

        private void RespawnPlayer(Rigidbody2D playerBody, Vector3 targetPosition)
        {
            lastRespawnTime = Time.time;

            // 清空线性速度和角速度，避免带着原有速度或旋转重生
            playerBody.velocity = Vector2.zero;
            playerBody.angularVelocity = 0f;

            // 同时更新刚体与 Transform 位置，让玩家回到出生点
            playerBody.position = targetPosition;
            playerBody.transform.position = targetPosition;

            // 重置玩家跳跃状态与动画参数，恢复正常的待机状态
            PlayerController playerController = playerBody.GetComponent<PlayerController>();
            if (playerController != null)
            {
                playerController.ResetForRespawn();
            }
        }
    }
}
