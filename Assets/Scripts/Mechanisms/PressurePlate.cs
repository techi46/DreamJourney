using System.Collections.Generic;
using UnityEngine;

namespace DreamJourney.Mechanisms
{
    /// <summary>
    /// 压力板：只响应木箱（PushableBox），木箱完全压住时切换发光 Sprite 并向关联石门发送信号。
    /// 石门引用通过 Inspector 配置，避免运行时依赖场景查找。
    /// </summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public class PressurePlate : MonoBehaviour
    {
        [Header("显示")]
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private Sprite unpressedSprite;
        [SerializeField] private Sprite pressedSprite;

        [Header("关联石门")]
        [SerializeField] private StoneGate[] linkedGates;

        [Header("压住判定")]
        [Tooltip("木箱中心与压力板触发区域中心的水平允许偏差")]
        [SerializeField] private float horizontalTolerance = 0.35f;
        [Tooltip("木箱底部高于压力板触发区域底部的最大允许值，用于确认木箱已落地压住")]
        [SerializeField] private float verticalTolerance = 0.25f;

        private readonly HashSet<PushableBox> boxesInRange = new HashSet<PushableBox>();
        private BoxCollider2D triggerCollider;
        private bool isPressed;

        public bool IsPressed => isPressed;

        private void Awake()
        {
            triggerCollider = GetComponent<BoxCollider2D>();
            triggerCollider.isTrigger = true;
            if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        }

        private void Start()
        {
            // 初始状态：未触发，通知石门保持关闭
            ApplyState(false, true);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            PushableBox box = other.GetComponentInParent<PushableBox>();
            if (box == null) return;
            boxesInRange.Add(box);
            RefreshState();
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            PushableBox box = other.GetComponentInParent<PushableBox>();
            if (box == null) return;
            boxesInRange.Remove(box);
            RefreshState();
        }

        private void Update()
        {
            // 兜底清理被禁用/销毁的木箱，并实时判定木箱是否完全压住压力板
            boxesInRange.RemoveWhere(box => box == null || !box.gameObject.activeInHierarchy);
            RefreshState();
        }

        private void RefreshState()
        {
            bool pressed = false;
            foreach (PushableBox box in boxesInRange)
            {
                if (IsBoxFullyOnPlate(box))
                {
                    pressed = true;
                    break;
                }
            }

            if (pressed != isPressed)
            {
                ApplyState(pressed, false);
            }
        }

        private bool IsBoxFullyOnPlate(PushableBox box)
        {
            if (box == null || triggerCollider == null) return false;

            // 以触发碰撞体的实际世界范围为准，避免根节点位置或碰撞体偏移不同导致判定失效
            Bounds plateBounds = triggerCollider.bounds;
            Bounds boxBounds = box.BoxBounds;
            float horizontalOffset = Mathf.Abs(boxBounds.center.x - plateBounds.center.x);
            bool restingOnPlateLevel = boxBounds.min.y <= plateBounds.min.y + verticalTolerance;

            return horizontalOffset <= horizontalTolerance && restingOnPlateLevel;
        }

        private void ApplyState(bool pressed, bool force)
        {
            if (!force && pressed == isPressed) return;
            isPressed = pressed;

            if (spriteRenderer != null)
            {
                Sprite targetSprite = pressed ? pressedSprite : unpressedSprite;
                if (targetSprite != null) spriteRenderer.sprite = targetSprite;
            }

            if (linkedGates != null)
            {
                foreach (StoneGate gate in linkedGates)
                {
                    if (gate != null) gate.SetOpen(pressed);
                }
            }
        }

        private void OnDisable()
        {
            boxesInRange.Clear();
            if (isPressed)
            {
                ApplyState(false, false);
            }
        }
    }
}
