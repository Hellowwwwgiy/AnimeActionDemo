using UnityEngine;
using AnimeDemo.Core;

namespace AnimeDemo.CameraRig
{
    /// <summary>
    /// 自写第三人称环绕相机（不依赖 Cinemachine）：
    /// 鼠标控制偏航/俯仰，位置平滑跟随。
    /// </summary>
    public class ThirdPersonCamera : MonoBehaviour
    {
        [SerializeField] Transform target;
        [SerializeField] float pivotHeight = 1.5f;
        [SerializeField] float distance = 4.6f;
        [SerializeField] float sensitivity = 3f;
        [SerializeField] float minPitch = -8f;
        [SerializeField] float maxPitch = 65f;
        [SerializeField] float followSharpness = 14f;

        float yaw;
        float pitch = 14f;
        float shakeAmount;

        static ThirdPersonCamera instance;

        void Awake()
        {
            instance = this;
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        /// <summary>屏幕震动，命中 / 受击时调用，强度会自然衰减。</summary>
        public static void Shake(float strength)
        {
            if (instance == null) return;
            instance.shakeAmount = Mathf.Max(instance.shakeAmount, strength);
        }

        public void Configure(Transform followTarget)
        {
            target = followTarget;
            if (target != null) yaw = target.eulerAngles.y;
        }

        void Start()
        {
            if (target != null) yaw = target.eulerAngles.y;
            SnapToTarget();
        }

        void LateUpdate()
        {
            if (target == null) return;

            bool canLook = GameManager.Instance == null || GameManager.Instance.IsPlayable;
            if (canLook && Cursor.lockState == CursorLockMode.Locked)
            {
                yaw += Input.GetAxis("Mouse X") * sensitivity;
                pitch -= Input.GetAxis("Mouse Y") * sensitivity;
                pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
            }

            Vector3 pivot = target.position + Vector3.up * pivotHeight;
            Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 desiredPosition = pivot - rotation * Vector3.forward * distance;

            float t = 1f - Mathf.Exp(-followSharpness * Time.unscaledDeltaTime);
            transform.position = Vector3.Lerp(transform.position, desiredPosition, t);
            transform.rotation = Quaternion.Slerp(transform.rotation, rotation, t);

            // 屏幕震动：在相机本地平面内随机抖动，强度指数衰减
            if (shakeAmount > 0.0005f)
            {
                transform.position += transform.right * (Random.value * 2f - 1f) * shakeAmount;
                transform.position += transform.up * (Random.value * 2f - 1f) * shakeAmount;
                shakeAmount = Mathf.Lerp(shakeAmount, 0f, Time.unscaledDeltaTime * 10f);
            }
        }

        void SnapToTarget()
        {
            if (target == null) return;

            Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
            transform.position = target.position + Vector3.up * pivotHeight - rotation * Vector3.forward * distance;
            transform.rotation = rotation;
        }
    }
}
