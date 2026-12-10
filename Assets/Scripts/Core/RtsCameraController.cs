using UnityEngine;
using UnityEngine.InputSystem;

namespace JoseonWar.Core
{
    /// <summary>
    /// 토탈워식 전투 카메라.
    /// WASD 이동, Q/E 회전, 마우스 휠 줌(높이), 휠 클릭 드래그 회전.
    /// 높이가 낮으면 수평에 가깝게, 높아지면 위에서 내려다본다.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class RtsCameraController : MonoBehaviour
    {
        [Header("이동")]
        public float moveSpeed = 1.0f;
        public Vector2 mapMin = new Vector2(0f, 0f);
        public Vector2 mapMax = new Vector2(700f, 400f);

        [Header("회전")]
        public float keyRotateSpeed = 90f;
        public float dragRotateSpeed = 0.2f;

        [Header("줌(높이)")]
        public float minHeight = 2f;
        public float maxHeight = 150f;
        public float zoomStep = 0.88f;
        public float zoomSmooth = 10f;

        [Header("각도")]
        public float lowPitch = 18f;
        public float highPitch = 70f;

        Vector3 focus;
        float yaw;
        float targetHeight = 40f;
        float height = 40f;
        bool focusSet;

        void Start()
        {
            if (!focusSet) focus = new Vector3((mapMin.x + mapMax.x) * 0.5f, 0f, (mapMin.y + mapMax.y) * 0.5f);
            Apply();
        }

        /// <summary>카메라가 바라보는 바닥 지점·높이·방향을 정한다(전투 시작 때 BattleBootstrap이 부른다).</summary>
        public void FocusOn(Vector3 point, float newHeight, float newYaw)
        {
            focus = new Vector3(point.x, 0f, point.z);
            height = targetHeight = Mathf.Clamp(newHeight, minHeight, maxHeight);
            yaw = newYaw;
            focusSet = true;
            Apply();
        }

        void Update()
        {
            Keyboard kb = Keyboard.current;
            Mouse mouse = Mouse.current;
            if (kb == null || mouse == null) return;

            // 일시정지(timeScale 0) 중에도 카메라는 움직여야 하므로 unscaled 사용
            float dt = Time.unscaledDeltaTime;

            // 회전
            if (kb.qKey.isPressed) yaw -= keyRotateSpeed * dt;
            if (kb.eKey.isPressed) yaw += keyRotateSpeed * dt;
            if (mouse.middleButton.isPressed) yaw += mouse.delta.ReadValue().x * dragRotateSpeed;

            // 이동(바라보는 방향 기준)
            Vector2 mv = Vector2.zero;
            if (kb.wKey.isPressed) mv.y += 1f;
            if (kb.sKey.isPressed) mv.y -= 1f;
            if (kb.dKey.isPressed) mv.x += 1f;
            if (kb.aKey.isPressed) mv.x -= 1f;
            if (mv.sqrMagnitude > 0f)
            {
                mv.Normalize();
                Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
                Vector3 dir = rot * new Vector3(mv.x, 0f, mv.y);
                float speed = Mathf.Max(8f, height * 1.2f) * moveSpeed;
                focus += dir * speed * dt;
            }

            // 줌
            float scroll = mouse.scroll.ReadValue().y;
            if (scroll > 0.01f) targetHeight *= zoomStep;
            else if (scroll < -0.01f) targetHeight /= zoomStep;
            targetHeight = Mathf.Clamp(targetHeight, minHeight, maxHeight);
            height = Mathf.Lerp(height, targetHeight, 1f - Mathf.Exp(-zoomSmooth * dt));

            // 맵 범위 안으로 제한
            focus.x = Mathf.Clamp(focus.x, mapMin.x, mapMax.x);
            focus.z = Mathf.Clamp(focus.z, mapMin.y, mapMax.y);

            Apply();
        }

        void Apply()
        {
            float t = Mathf.InverseLerp(minHeight, maxHeight, height);
            float pitch = Mathf.Lerp(lowPitch, highPitch, t);
            float back = height / Mathf.Tan(pitch * Mathf.Deg2Rad);
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            transform.position = focus + rot * new Vector3(0f, 0f, -back) + Vector3.up * height;
            transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
        }
    }
}
