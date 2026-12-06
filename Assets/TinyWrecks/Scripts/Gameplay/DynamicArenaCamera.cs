using UnityEngine;

namespace TinyWrecks.Gameplay
{
    /// <summary>
    /// Smooth 2D framing camera that tracks both vehicles within arena bounds and supports
    /// unscaled-time impact shake during KO slow-motion.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class DynamicArenaCamera : MonoBehaviour
    {
        [Header("Framing Bounds")]
        [SerializeField] private float minOrthoSize = 5.6f;
        [SerializeField] private float maxOrthoSize = 7.6f;
        [SerializeField] private float paddingX = 4.2f;
        [SerializeField] private float paddingY = 3.2f;
        [SerializeField] private Vector2 minCenterBounds = new Vector2(-3.2f, -0.8f);
        [SerializeField] private Vector2 maxCenterBounds = new Vector2(3.2f, 2.2f);
        [SerializeField] private float followSmoothSpeed = 6f;

        private Camera _cam;
        private Transform _targetA;
        private Transform _targetB;
        private float _shakeIntensity;
        private Vector3 _basePosition;

        private void Awake()
        {
            _cam = GetComponent<Camera>();
            _basePosition = transform.position;
        }

        public void SetTargets(Transform a, Transform b)
        {
            _targetA = a;
            _targetB = b;
        }

        public void ConfigureBounds(float minSize, float maxSize, Vector2 minCenter, Vector2 maxCenter)
        {
            minOrthoSize = minSize;
            maxOrthoSize = maxSize;
            minCenterBounds = minCenter;
            maxCenterBounds = maxCenter;
        }

        public void SnapToArenaDefault()
        {
            _targetA = null;
            _targetB = null;
            _shakeIntensity = 0f;
            _basePosition = new Vector3(0f, 0.4f, -10f);
            transform.position = _basePosition;
            if (_cam != null)
            {
                _cam.orthographicSize = (minOrthoSize + maxOrthoSize) * 0.5f;
            }
        }

        public void TriggerShake(float intensity)
        {
            _shakeIntensity = Mathf.Max(_shakeIntensity, intensity);
        }

        private void LateUpdate()
        {
            if (_cam == null)
            {
                return;
            }

            float dt = Time.unscaledDeltaTime;

            if (_targetA != null && _targetB != null)
            {
                Vector3 pA = _targetA.position;
                Vector3 pB = _targetB.position;

                Vector3 mid = (pA + pB) * 0.5f;
                float targetX = Mathf.Clamp(mid.x, minCenterBounds.x, maxCenterBounds.x);
                float targetY = Mathf.Clamp(mid.y + 0.7f, minCenterBounds.y, maxCenterBounds.y);
                Vector3 desiredPos = new Vector3(targetX, targetY, -10f);

                _basePosition = Vector3.Lerp(_basePosition, desiredPos, 1f - Mathf.Exp(-followSmoothSpeed * dt));

                float spanX = Mathf.Abs(pA.x - pB.x) + paddingX * 2f;
                float spanY = Mathf.Abs(pA.y - pB.y) + paddingY * 2f;
                float aspect = Mathf.Max(1.1f, _cam.aspect);
                float neededOrtho = Mathf.Max(spanY * 0.5f, (spanX * 0.5f) / aspect);
                float desiredSize = Mathf.Clamp(neededOrtho, minOrthoSize, maxOrthoSize);

                _cam.orthographicSize = Mathf.Lerp(_cam.orthographicSize, desiredSize, 1f - Mathf.Exp(-followSmoothSpeed * dt));
            }

            Vector3 shakeOffset = Vector3.zero;
            if (_shakeIntensity > 0.001f)
            {
                shakeOffset = (Vector3)(Random.insideUnitCircle * _shakeIntensity);
                _shakeIntensity = Mathf.MoveTowards(_shakeIntensity, 0f, dt * 1.8f);
            }

            transform.position = _basePosition + shakeOffset;
        }
    }
}
