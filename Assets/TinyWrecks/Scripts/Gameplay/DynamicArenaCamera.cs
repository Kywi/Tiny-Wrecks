using System.Collections.Generic;
using TinyWrecks.Config;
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
        private readonly List<Transform> _multiTargets = new List<Transform>();
        private float _shakeIntensity;
        private Vector3 _basePosition;

        private void Awake()
        {
            _cam = GetComponent<Camera>();
            _basePosition = transform.position;
        }

        public void SetTargets(Transform a, Transform b)
        {
            _multiTargets.Clear();
            _targetA = a;
            _targetB = b;
        }

        public void SetMultiTargets(Transform primary, IReadOnlyList<Transform> enemies)
        {
            _multiTargets.Clear();
            if (primary != null)
            {
                _multiTargets.Add(primary);
            }

            if (enemies != null)
            {
                for (int i = 0; i < enemies.Count; i++)
                {
                    if (enemies[i] != null)
                    {
                        _multiTargets.Add(enemies[i]);
                    }
                }
            }

            _targetA = primary;
            _targetB = (enemies != null && enemies.Count > 0) ? enemies[0] : null;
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
            _multiTargets.Clear();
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

        public void SetAtmosphereTint(RoundMutator activeMutator)
        {
            if (_cam == null)
            {
                _cam = GetComponent<Camera>();
            }

            if (_cam != null)
            {
                _cam.backgroundColor = activeMutator switch
                {
                    RoundMutator.MoonGravity => new Color(0.045f, 0.055f, 0.13f, 1f),
                    RoundMutator.BlackIce => new Color(0.07f, 0.21f, 0.31f, 1f),
                    _ => Palette.SkyBg
                };
            }
        }

        public void SetAtmosphereTint(bool isMoonGravity)
        {
            SetAtmosphereTint(isMoonGravity ? RoundMutator.MoonGravity : RoundMutator.None);
        }

        private void LateUpdate()
        {
            if (_cam == null)
            {
                return;
            }

            float dt = Time.unscaledDeltaTime;

            if (_multiTargets.Count >= 2)
            {
                bool foundAny = false;
                float minX = 0f, maxX = 0f, minY = 0f, maxY = 0f;
                for (int i = 0; i < _multiTargets.Count; i++)
                {
                    Transform t = _multiTargets[i];
                    if (t == null) continue;
                    Vector3 p = t.position;
                    if (!foundAny)
                    {
                        foundAny = true;
                        minX = maxX = p.x;
                        minY = maxY = p.y;
                    }
                    else
                    {
                        if (p.x < minX) minX = p.x;
                        if (p.x > maxX) maxX = p.x;
                        if (p.y < minY) minY = p.y;
                        if (p.y > maxY) maxY = p.y;
                    }
                }

                if (foundAny)
                {
                    float targetX = Mathf.Clamp((minX + maxX) * 0.5f, minCenterBounds.x, maxCenterBounds.x);
                    float targetY = Mathf.Clamp((minY + maxY) * 0.5f + 0.7f, minCenterBounds.y, maxCenterBounds.y);
                    Vector3 desiredPos = new Vector3(targetX, targetY, -10f);
                    _basePosition = Vector3.Lerp(_basePosition, desiredPos, 1f - Mathf.Exp(-followSmoothSpeed * dt));

                    float spanX = (maxX - minX) + paddingX * 2f;
                    float spanY = (maxY - minY) + paddingY * 2f;
                    float aspect = Mathf.Max(1.1f, _cam.aspect);
                    float neededOrtho = Mathf.Max(spanY * 0.5f, (spanX * 0.5f) / aspect);
                    float desiredSize = Mathf.Clamp(neededOrtho, minOrthoSize, maxOrthoSize);
                    _cam.orthographicSize = Mathf.Lerp(_cam.orthographicSize, desiredSize, 1f - Mathf.Exp(-followSmoothSpeed * dt));
                }
            }
            else if (_targetA != null && _targetB != null)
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
