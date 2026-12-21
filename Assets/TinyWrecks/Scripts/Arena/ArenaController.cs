using TinyWrecks.Config;
using UnityEngine;

namespace TinyWrecks.Arena
{
    /// <summary>
    /// Controls arena identity, spawn points, hazards, camera framing bounds, and Sudden Death rising liquid.
    /// </summary>
    public class ArenaController : MonoBehaviour
    {
        [Header("Arena Identity & Layout")]
        [SerializeField] private string arenaName = "Classic Stadium";
        [SerializeField] private bool hasOpenDropEdges;
        [SerializeField] private float safePlatformHalfWidth = 9.5f;

        [Header("Spawn Points")]
        [SerializeField] private Transform spawnPointP1;
        [SerializeField] private Transform spawnPointP2;

        [Header("Sudden Death Liquid")]
        [SerializeField] private Transform lavaTransform;
        [SerializeField] private KillHazard lavaHazard;
        [SerializeField] private SpriteRenderer lavaBodyRenderer;
        [SerializeField] private SpriteRenderer lavaCrustRenderer;
        [SerializeField] private float lavaHalfHeight = 5f;
        [SerializeField] private float hiddenLavaTopY = -4.2f;
        [SerializeField] private bool hideLavaUntilSuddenDeath = true;
        [SerializeField] private Color liquidCoreColor = new Color(1f, 0.3019608f, 0.078431375f, 0.88f);
        [SerializeField] private Color liquidCrustColor = new Color(1f, 0.6901961f, 0.12156863f, 1f);

        [Header("Camera Framing")]
        [SerializeField] private float minOrthoSize = 5.6f;
        [SerializeField] private float maxOrthoSize = 7.8f;
        [SerializeField] private Vector2 minCenterBounds = new Vector2(-3.2f, -0.8f);
        [SerializeField] private Vector2 maxCenterBounds = new Vector2(3.2f, 2.4f);

        private float _currentLavaTopY;
        private Collider2D[] _surfaceColliders;
        private PhysicsMaterial2D[] _defaultSurfaceMaterials;
        private PhysicsMaterial2D _iceMaterial;

        public string ArenaName => arenaName;
        public bool HasOpenDropEdges => hasOpenDropEdges;
        public float SafePlatformHalfWidth => safePlatformHalfWidth;
        public bool IsBlackIceActive { get; private set; }
        public Transform SpawnPointP1 => spawnPointP1;
        public Transform SpawnPointP2 => spawnPointP2;
        public float CurrentLavaTopY => _currentLavaTopY;
        public float MinOrthoSize => minOrthoSize;
        public float MaxOrthoSize => maxOrthoSize;
        public Vector2 MinCenterBounds => minCenterBounds;
        public Vector2 MaxCenterBounds => maxCenterBounds;
        public SpinningSawHazard[] Saws { get; private set; }
        public ExplosiveHazard[] Mines { get; private set; }
        public BreakableBridgeSegment[] BridgeSegments { get; private set; }
        public HydraulicCrusherHazard[] Crushers { get; private set; }

        private void Awake()
        {
            Saws = GetComponentsInChildren<SpinningSawHazard>(true);
            Mines = GetComponentsInChildren<ExplosiveHazard>(true);
            BridgeSegments = GetComponentsInChildren<BreakableBridgeSegment>(true);
            Crushers = GetComponentsInChildren<HydraulicCrusherHazard>(true);
            CacheSurfaceMaterials();
            ResetLava();
        }

        public void ResetLava()
        {
            _currentLavaTopY = hiddenLavaTopY;
            ApplyLiquidColors();
            ApplyLavaPosition();
            if (lavaTransform != null)
            {
                lavaTransform.gameObject.SetActive(!hideLavaUntilSuddenDeath);
            }

            ResetArenaHazards();
        }

        public void ResetArenaHazards()
        {
            if (Mines != null)
            {
                for (int i = 0; i < Mines.Length; i++)
                {
                    if (Mines[i] != null)
                    {
                        Mines[i].ResetHazard();
                    }
                }
            }

            if (BridgeSegments != null)
            {
                for (int i = 0; i < BridgeSegments.Length; i++)
                {
                    if (BridgeSegments[i] != null)
                    {
                        BridgeSegments[i].ResetHazard();
                    }
                }
            }

            if (Crushers != null)
            {
                for (int i = 0; i < Crushers.Length; i++)
                {
                    if (Crushers[i] != null)
                    {
                        Crushers[i].ResetHazard();
                    }
                }
            }
        }

        public void ApplyIceMutator(bool icy)
        {
            IsBlackIceActive = icy;
            if (_surfaceColliders == null)
            {
                CacheSurfaceMaterials();
            }

            if (icy && _iceMaterial == null)
            {
                _iceMaterial = new PhysicsMaterial2D("BlackIceMat")
                {
                    friction = 0.04f,
                    bounciness = 0.02f
                };
            }

            for (int i = 0; i < _surfaceColliders.Length; i++)
            {
                Collider2D col = _surfaceColliders[i];
                if (col == null)
                {
                    continue;
                }

                col.sharedMaterial = icy ? _iceMaterial : _defaultSurfaceMaterials[i];
            }
        }

        private void CacheSurfaceMaterials()
        {
            Collider2D[] all = GetComponentsInChildren<Collider2D>(true);
            int count = 0;
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && !all[i].isTrigger)
                {
                    count++;
                }
            }

            _surfaceColliders = new Collider2D[count];
            _defaultSurfaceMaterials = new PhysicsMaterial2D[count];
            int idx = 0;
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && !all[i].isTrigger)
                {
                    _surfaceColliders[idx] = all[i];
                    _defaultSurfaceMaterials[idx] = all[i].sharedMaterial;
                    idx++;
                }
            }
        }

        public void AdvanceLava(float riseSpeed, float maxTopY, float deltaTime)
        {
            if (lavaTransform != null && !lavaTransform.gameObject.activeSelf)
            {
                lavaTransform.gameObject.SetActive(true);
            }

            _currentLavaTopY = Mathf.Min(maxTopY, _currentLavaTopY + riseSpeed * deltaTime);
            ApplyLavaPosition();

            if (lavaCrustRenderer != null)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 8f);
                lavaCrustRenderer.color = Color.Lerp(liquidCoreColor, liquidCrustColor, pulse);
            }
        }

        private void ApplyLiquidColors()
        {
            if (lavaBodyRenderer != null)
            {
                lavaBodyRenderer.color = liquidCoreColor;
            }

            if (lavaCrustRenderer != null)
            {
                lavaCrustRenderer.color = liquidCrustColor;
            }
        }

        private void ApplyLavaPosition()
        {
            if (lavaTransform == null)
            {
                return;
            }

            Vector3 pos = lavaTransform.position;
            pos.y = _currentLavaTopY - lavaHalfHeight;
            lavaTransform.position = pos;
        }
    }
}
