using UnityEngine;

namespace DreamJourney.Core
{
    public class CameraFollow : MonoBehaviour
    {
        public Transform target;                 // 玩家
        public Vector3 offset = new Vector3(0f, 1f, -10f);
        public float smoothTime = 0.12f;

        private Vector3 velocity = Vector3.zero;

        void LateUpdate()
        {
            if (target == null) return;
            Vector3 targetPos = target.position + offset;
            transform.position = Vector3.SmoothDamp(transform.position, targetPos, ref velocity, smoothTime);
        }
    }
}
