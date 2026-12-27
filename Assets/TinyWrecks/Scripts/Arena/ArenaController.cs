using System.Collections.Generic;
using TinyWrecks.Config;
using TinyWrecks.Gameplay;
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
        [SerializeField] private Sprite liquidGlowSprite;

        [Header("Camera Framing")]
        [SerializeField] private float minOrthoSize = 5.6f;
        [SerializeField] private float maxOrthoSize = 7.8f;
        [SerializeField] private Vector2 minCenterBounds = new Vector2(-3.2f, -0.8f);
        [SerializeField] private Vector2 maxCenterBounds = new Vector2(3.2f, 2.4f);

        private float _currentLavaTopY;
        private Collider2D[] _surfaceColliders;
        private PhysicsMaterial2D[] _defaultSurfaceMaterials;
        private SpriteRenderer[] _surfaceRenderers;
        private Color[] _defaultSurfaceColors;
        private SpriteRenderer _backdropRenderer;
        private Color _defaultBackdropColor = Color.white;
        private PhysicsMaterial2D _iceMaterial;
        private readonly List<SpriteRenderer> _iceOverlayRenderers = new List<SpriteRenderer>();
        private bool _iceOverlaysBuilt;
        private Sprite _iceCrustSprite;
        private static Sprite _fallbackIceSprite;
        private SpriteRenderer _lavaBackWaveRenderer;
        private SpriteRenderer _lavaGlowRenderer;
        private LiquidSurfaceSimulator2D _liquidSurfaceSim;
        private Vector3 _lavaCrustBaseLocalPos;
        private bool _lavaLayersInitialized;
        private float _lavaEmberTimer;
        private float _preWarnIntensity;
        private float _preWarnEmberTimer;
        private static Sprite _fallbackGlowSprite;

        public string ArenaName => arenaName;
        public bool HasOpenDropEdges => hasOpenDropEdges;
        public float SafePlatformHalfWidth => safePlatformHalfWidth;
        public bool IsBlackIceActive { get; private set; }
        public bool IsLunarActive { get; private set; }
        public bool IsAcidLiquid => liquidCoreColor.g > liquidCoreColor.r;
        public bool HasEnhancedLiquidVisuals => _lavaLayersInitialized && _lavaBackWaveRenderer != null;
        public LiquidSurfaceSimulator2D LiquidSurfaceSim => _liquidSurfaceSim;
        public Color LiquidCoreColor => liquidCoreColor;
        public Color LiquidCrustColor => liquidCrustColor;
        public int ActiveIceOverlayCount
        {
            get
            {
                int active = 0;
                for (int i = 0; i < _iceOverlayRenderers.Count; i++)
                {
                    if (_iceOverlayRenderers[i] != null && _iceOverlayRenderers[i].gameObject.activeInHierarchy)
                    {
                        active++;
                    }
                }

                return active;
            }
        }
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

        public void SetSuddenDeathPreWarning(float intensity01)
        {
            _preWarnIntensity = Mathf.Clamp01(intensity01);
        }

        public void ResetLava()
        {
            _currentLavaTopY = hiddenLavaTopY;
            _lavaEmberTimer = 0f;
            _preWarnIntensity = 0f;
            _preWarnEmberTimer = 0f;
            EnsureLiquidDetailLayers();
            ApplyLiquidColors();
            ApplyLavaPosition();
            _liquidSurfaceSim?.ResetWaves();
            if (lavaTransform != null)
            {
                lavaTransform.gameObject.SetActive(!hideLavaUntilSuddenDeath);
            }

            ArenaVfxManager.Instance?.ClearLiquidEmbers();
            ResetArenaHazards();
        }

        private void Update()
        {
            if (IsBlackIceActive && _iceOverlayRenderers.Count > 0)
            {
                Color baseTint = new Color(0.88f, 0.98f, 1f, 0.94f);
                float t = Time.time * 3.8f;
                for (int i = 0; i < _iceOverlayRenderers.Count; i++)
                {
                    SpriteRenderer sr = _iceOverlayRenderers[i];
                    if (sr != null && sr.gameObject.activeInHierarchy)
                    {
                        float shimmer = 0.5f + 0.5f * Mathf.Sin(t + i * 0.7f);
                        sr.color = Color.Lerp(baseTint, Color.white, shimmer);
                    }
                }
            }

            UpdateLiquidAnimation();

            if (_preWarnIntensity > 0.01f && (lavaTransform == null || !lavaTransform.gameObject.activeInHierarchy))
            {
                _preWarnEmberTimer -= Time.deltaTime;
                if (_preWarnEmberTimer <= 0f)
                {
                    _preWarnEmberTimer = Mathf.Lerp(0.16f, 0.045f, _preWarnIntensity);
                    float rx = Random.Range(-9.5f, 9.5f);
                    Color warnCol = Random.value < 0.5f ? liquidCrustColor : liquidCoreColor;
                    ArenaVfxManager.Instance?.EmitLiquidEmber(new Vector2(rx, -3.75f), warnCol, 1);
                }
            }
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

            if (IsBlackIceActive)
            {
                ApplyIceMutator(true, _iceCrustSprite);
            }
        }

        public void ApplyIceMutator(bool icy, Sprite iceCrustSprite = null)
        {
            IsBlackIceActive = icy;
            if (iceCrustSprite != null)
            {
                _iceCrustSprite = iceCrustSprite;
            }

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

            if (_surfaceRenderers != null)
            {
                Color glacierCyan = new Color(0.56f, 0.92f, 1.0f, 1f);
                Color trimIceWhite = new Color(0.92f, 0.99f, 1.0f, 1f);
                for (int i = 0; i < _surfaceRenderers.Length; i++)
                {
                    SpriteRenderer sr = _surfaceRenderers[i];
                    if (sr != null)
                    {
                        if (icy)
                        {
                            sr.color = sr.gameObject.name.Contains("Trim") ? trimIceWhite : glacierCyan;
                        }
                        else
                        {
                            sr.color = _defaultSurfaceColors[i];
                        }
                    }
                }
            }

            if (icy)
            {
                EnsureIceOverlaysBuilt();
            }

            SetIceOverlaysActive(icy);
            UpdateBackdropColor();
        }

        public void ApplyLunarMutator(bool lunar)
        {
            IsLunarActive = lunar;
            UpdateBackdropColor();
        }

        private void UpdateBackdropColor()
        {
            if (_backdropRenderer == null)
            {
                Transform bd = transform.Find("ArenaBackdrop");
                if (bd != null)
                {
                    _backdropRenderer = bd.GetComponent<SpriteRenderer>();
                    if (_backdropRenderer != null)
                    {
                        _defaultBackdropColor = _backdropRenderer.color;
                    }
                }
            }

            if (_backdropRenderer != null)
            {
                if (IsLunarActive)
                {
                    _backdropRenderer.color = new Color(0.62f, 0.72f, 1.0f, 1f);
                }
                else if (IsBlackIceActive)
                {
                    _backdropRenderer.color = new Color(0.66f, 0.92f, 1.0f, 1f);
                }
                else
                {
                    _backdropRenderer.color = _defaultBackdropColor;
                }
            }
        }

        private void EnsureIceOverlaysBuilt()
        {
            if (_iceOverlaysBuilt)
            {
                return;
            }

            _iceOverlaysBuilt = true;
            Sprite sprite = _iceCrustSprite != null ? _iceCrustSprite : GetOrCreateFallbackIceSprite();
            if (sprite == null || _surfaceColliders == null)
            {
                return;
            }

            for (int i = 0; i < _surfaceColliders.Length; i++)
            {
                Collider2D col = _surfaceColliders[i];
                if (col == null)
                {
                    continue;
                }

                string n = col.gameObject.name;
                if (n.Contains("Ceiling") || (n.Contains("Wall") && !n.Contains("QuarterPipe")))
                {
                    continue;
                }

                if (col.GetComponentInParent<KillHazard>() != null ||
                    col.GetComponentInParent<ExplosiveHazard>() != null ||
                    col.GetComponentInParent<HydraulicCrusherHazard>() != null ||
                    col.GetComponentInParent<SpinningSawHazard>() != null)
                {
                    continue;
                }

                SpriteRenderer parentSr = col.GetComponent<SpriteRenderer>();
                int order = Mathf.Max(2, (parentSr != null ? parentSr.sortingOrder : 0) + 1);

                if (col is BoxCollider2D box)
                {
                    if (box.size.x < box.size.y * 1.35f)
                    {
                        continue;
                    }

                    Vector3 localPos = new Vector3(box.offset.x, box.offset.y + box.size.y * 0.5f - 0.17f, 0f);
                    CreateIceOverlay(box.transform, localPos, Quaternion.identity, new Vector2(box.size.x, 0.44f), order, sprite);
                }
                else if (col is PolygonCollider2D poly && poly.pathCount > 0)
                {
                    Vector2[] pts = poly.GetPath(0);
                    if (pts == null || pts.Length < 3)
                    {
                        continue;
                    }

                    float signedArea = 0f;
                    for (int p = 0; p < pts.Length; p++)
                    {
                        Vector2 a = pts[p];
                        Vector2 b = pts[(p + 1) % pts.Length];
                        signedArea += a.x * b.y - b.x * a.y;
                    }

                    for (int p = 0; p < pts.Length; p++)
                    {
                        Vector2 a = pts[p];
                        Vector2 b = pts[(p + 1) % pts.Length];
                        Vector2 edge = b - a;
                        float len = edge.magnitude;
                        if (len <= 0.25f)
                        {
                            continue;
                        }

                        Vector2 outward = signedArea >= 0f
                            ? new Vector2(edge.y, -edge.x)
                            : new Vector2(-edge.y, edge.x);
                        outward /= len;

                        if (outward.y <= 0.35f)
                        {
                            continue;
                        }

                        Vector2 tangent = new Vector2(outward.y, -outward.x);
                        float angleDeg = Mathf.Atan2(tangent.y, tangent.x) * Mathf.Rad2Deg;
                        Vector2 mid = (a + b) * 0.5f + poly.offset - outward * 0.13f;
                        CreateIceOverlay(poly.transform, new Vector3(mid.x, mid.y, 0f), Quaternion.Euler(0f, 0f, angleDeg), new Vector2(len, 0.34f), order, sprite);
                    }
                }
            }
        }

        private void CreateIceOverlay(Transform parent, Vector3 localPos, Quaternion localRot, Vector2 size, int sortingOrder, Sprite sprite)
        {
            GameObject go = new GameObject("IceCrustOverlay");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = Vector3.one;

            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.drawMode = SpriteDrawMode.Tiled;
            sr.size = size;
            sr.sortingOrder = sortingOrder;
            sr.color = Color.white;
            _iceOverlayRenderers.Add(sr);
        }

        private void SetIceOverlaysActive(bool active)
        {
            for (int i = 0; i < _iceOverlayRenderers.Count; i++)
            {
                if (_iceOverlayRenderers[i] != null)
                {
                    _iceOverlayRenderers[i].gameObject.SetActive(active);
                }
            }
        }

        private static Sprite GetOrCreateFallbackIceSprite()
        {
            if (_fallbackIceSprite != null)
            {
                return _fallbackIceSprite;
            }

            Texture2D tex = new Texture2D(16, 8, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Repeat;
            Color32 top = new Color32(244, 253, 255, 255);
            Color32 body = new Color32(90, 224, 255, 255);
            Color32 clear = new Color32(0, 0, 0, 0);
            for (int y = 0; y < 8; y++)
            {
                for (int x = 0; x < 16; x++)
                {
                    Color32 col = y >= 6 ? top : (y >= 4 ? body : ((x % 4 == 1 && y >= 1) ? body : clear));
                    tex.SetPixel(x, y, col);
                }
            }

            tex.Apply();
            _fallbackIceSprite = Sprite.Create(tex, new Rect(0, 0, 16, 8), new Vector2(0.5f, 0.5f), 32f, 0, SpriteMeshType.FullRect);
            return _fallbackIceSprite;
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

            Transform bd = transform.Find("ArenaBackdrop");
            if (bd != null)
            {
                _backdropRenderer = bd.GetComponent<SpriteRenderer>();
                if (_backdropRenderer != null)
                {
                    _defaultBackdropColor = _backdropRenderer.color;
                }
            }

            SpriteRenderer[] allRenderers = GetComponentsInChildren<SpriteRenderer>(true);
            int surfCount = 0;
            for (int i = 0; i < allRenderers.Length; i++)
            {
                if (IsTintableSurfaceRenderer(allRenderers[i]))
                {
                    surfCount++;
                }
            }

            _surfaceRenderers = new SpriteRenderer[surfCount];
            _defaultSurfaceColors = new Color[surfCount];
            int sIdx = 0;
            for (int i = 0; i < allRenderers.Length; i++)
            {
                if (IsTintableSurfaceRenderer(allRenderers[i]))
                {
                    _surfaceRenderers[sIdx] = allRenderers[i];
                    _defaultSurfaceColors[sIdx] = allRenderers[i].color;
                    sIdx++;
                }
            }
        }

        private bool IsTintableSurfaceRenderer(SpriteRenderer sr)
        {
            if (sr == null || sr == _backdropRenderer)
            {
                return false;
            }

            if (sr.GetComponentInParent<KillHazard>() != null ||
                sr.GetComponentInParent<ExplosiveHazard>() != null ||
                sr.GetComponentInParent<HydraulicCrusherHazard>() != null ||
                sr.GetComponentInParent<SpinningSawHazard>() != null)
            {
                return false;
            }

            string n = sr.gameObject.name;
            return n.Contains("Floor") ||
                   n.Contains("Wall") ||
                   n.Contains("Deck") ||
                   n.Contains("Pier") ||
                   n.Contains("BridgeSlab") ||
                   n.Contains("Ramp") ||
                   n.Contains("Crown") ||
                   n.Contains("Crest") ||
                   n.Contains("Mound") ||
                   n.Contains("Spine") ||
                   n.Contains("Kicker") ||
                   n.Contains("QuarterPipe") ||
                   n.Contains("EdgeLip") ||
                   n.Contains("Anvil");
        }

        public void AdvanceLava(float riseSpeed, float maxTopY, float deltaTime)
        {
            if (lavaTransform != null && !lavaTransform.gameObject.activeSelf)
            {
                lavaTransform.gameObject.SetActive(true);
            }

            _currentLavaTopY = Mathf.Min(maxTopY, _currentLavaTopY + riseSpeed * deltaTime);
            ApplyLavaPosition();
        }

        private void EnsureLiquidDetailLayers()
        {
            if (_lavaLayersInitialized || lavaTransform == null || lavaCrustRenderer == null)
            {
                return;
            }

            _lavaLayersInitialized = true;
            _lavaCrustBaseLocalPos = lavaCrustRenderer.transform.localPosition;

            Transform existingBack = lavaTransform.Find("LavaWaveBack");
            if (existingBack != null)
            {
                _lavaBackWaveRenderer = existingBack.GetComponent<SpriteRenderer>();
            }
            else
            {
                GameObject backGo = new GameObject("LavaWaveBack");
                backGo.transform.SetParent(lavaTransform, false);
                backGo.transform.localPosition = _lavaCrustBaseLocalPos + new Vector3(0f, 0.14f, 0f);
                _lavaBackWaveRenderer = backGo.AddComponent<SpriteRenderer>();
            }

            _lavaBackWaveRenderer.sprite = lavaCrustRenderer.sprite;
            _lavaBackWaveRenderer.drawMode = SpriteDrawMode.Tiled;
            _lavaBackWaveRenderer.size = lavaCrustRenderer.size;
            _lavaBackWaveRenderer.sortingOrder = 14;

            Transform existingGlow = lavaTransform.Find("LavaHeatGlow");
            if (existingGlow != null)
            {
                _lavaGlowRenderer = existingGlow.GetComponent<SpriteRenderer>();
            }
            else
            {
                GameObject glowGo = new GameObject("LavaHeatGlow");
                glowGo.transform.SetParent(lavaTransform, false);
                glowGo.transform.localPosition = new Vector3(0f, 5.52f, 0f);
                _lavaGlowRenderer = glowGo.AddComponent<SpriteRenderer>();
            }

            _lavaGlowRenderer.sprite = liquidGlowSprite != null ? liquidGlowSprite : GetOrCreateFallbackGlowSprite();
            _lavaGlowRenderer.drawMode = SpriteDrawMode.Tiled;
            _lavaGlowRenderer.size = new Vector2(lavaCrustRenderer.size.x, 0.94f);
            _lavaGlowRenderer.transform.localPosition = new Vector3(0f, 5.44f, 0f);
            _lavaGlowRenderer.sortingOrder = 14;

            Transform existingSim = lavaTransform.Find("LavaDynamicWave");
            GameObject simGo;
            if (existingSim != null)
            {
                simGo = existingSim.gameObject;
                _liquidSurfaceSim = simGo.GetComponent<LiquidSurfaceSimulator2D>() ?? simGo.AddComponent<LiquidSurfaceSimulator2D>();
            }
            else
            {
                simGo = new GameObject("LavaDynamicWave");
                simGo.transform.SetParent(lavaTransform, false);
                simGo.transform.localPosition = Vector3.zero;
                _liquidSurfaceSim = simGo.AddComponent<LiquidSurfaceSimulator2D>();
            }

            Texture2D bodyTex = lavaBodyRenderer != null && lavaBodyRenderer.sprite != null ? lavaBodyRenderer.sprite.texture : null;
            Texture2D crestTex = lavaCrustRenderer.sprite != null ? lavaCrustRenderer.sprite.texture : null;
            _liquidSurfaceSim.Configure(
                lavaCrustRenderer.size.x,
                -lavaHalfHeight,
                _lavaCrustBaseLocalPos.y,
                bodyTex,
                crestTex,
                liquidCoreColor,
                liquidCrustColor);

            if (_liquidSurfaceSim.HasTextures)
            {
                if (lavaBodyRenderer != null)
                {
                    lavaBodyRenderer.enabled = false;
                }

                lavaCrustRenderer.enabled = false;
                _lavaBackWaveRenderer.enabled = false;
            }
            else
            {
                lavaCrustRenderer.sortingOrder = 15;
            }
        }

        private void UpdateLiquidAnimation()
        {
            if (lavaTransform == null || !lavaTransform.gameObject.activeInHierarchy)
            {
                return;
            }

            EnsureLiquidDetailLayers();
            float now = Time.time;

            bool usingDynamicWave = _liquidSurfaceSim != null && _liquidSurfaceSim.HasTextures;
            if (!usingDynamicWave)
            {
                if (lavaCrustRenderer != null)
                {
                    float fx = Mathf.Sin(now * 1.55f) * 0.55f;
                    float fy = _lavaCrustBaseLocalPos.y + Mathf.Sin(now * 3.4f) * 0.04f;
                    lavaCrustRenderer.transform.localPosition = new Vector3(fx, fy, _lavaCrustBaseLocalPos.z);

                    float pulse = 0.5f + 0.5f * Mathf.Sin(now * 5.2f);
                    Color lowCrust = Color.Lerp(liquidCoreColor, liquidCrustColor, 0.65f);
                    Color hotCrust = Color.Lerp(liquidCrustColor, Color.white, 0.28f);
                    lavaCrustRenderer.color = Color.Lerp(lowCrust, hotCrust, pulse);
                }

                if (_lavaBackWaveRenderer != null)
                {
                    float bx = -Mathf.Sin(now * 1.15f + 1.2f) * 0.65f;
                    float by = _lavaCrustBaseLocalPos.y + 0.13f + Mathf.Cos(now * 2.8f) * 0.045f;
                    _lavaBackWaveRenderer.transform.localPosition = new Vector3(bx, by, _lavaCrustBaseLocalPos.z);
                    Color backCol = Color.Lerp(liquidCoreColor, liquidCrustColor, 0.42f);
                    backCol.a = 0.85f;
                    _lavaBackWaveRenderer.color = backCol;
                }
            }

            if (_lavaGlowRenderer != null)
            {
                float glowAlpha = Mathf.Lerp(0.30f, 0.48f, 0.5f + 0.5f * Mathf.Sin(now * 3.6f));
                _lavaGlowRenderer.color = new Color(liquidCrustColor.r, liquidCrustColor.g, liquidCrustColor.b, glowAlpha);
            }

            _lavaEmberTimer -= Time.deltaTime;
            if (_lavaEmberTimer <= 0f)
            {
                _lavaEmberTimer = 0.09f;
                float halfSpan = hasOpenDropEdges ? Mathf.Max(8f, safePlatformHalfWidth + 4.5f) : 10.2f;
                float rx = Random.Range(-halfSpan, halfSpan);
                Color emberCol = Random.value < 0.45f
                    ? Color.Lerp(liquidCrustColor, Color.white, 0.45f)
                    : liquidCrustColor;
                ArenaVfxManager.Instance?.EmitLiquidEmber(new Vector2(rx, _currentLavaTopY + 0.08f), emberCol, 1);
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

            if (_lavaBackWaveRenderer != null)
            {
                Color backCol = Color.Lerp(liquidCoreColor, liquidCrustColor, 0.42f);
                backCol.a = 0.85f;
                _lavaBackWaveRenderer.color = backCol;
            }

            if (_lavaGlowRenderer != null)
            {
                _lavaGlowRenderer.color = new Color(liquidCrustColor.r, liquidCrustColor.g, liquidCrustColor.b, 0.42f);
            }

            _liquidSurfaceSim?.SetColors(liquidCoreColor, liquidCrustColor);
        }

        private static Sprite GetOrCreateFallbackGlowSprite()
        {
            if (_fallbackGlowSprite != null)
            {
                return _fallbackGlowSprite;
            }

            Texture2D tex = new Texture2D(16, 32, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Repeat;
            byte[] bandAlpha = { 105, 76, 52, 32, 16, 6, 0 };
            for (int y = 0; y < 32; y++)
            {
                int band = Mathf.Clamp((y * bandAlpha.Length) / 32, 0, bandAlpha.Length - 1);
                byte a = y >= 28 ? (byte)0 : bandAlpha[band];
                Color32 col = new Color32(255, 255, 255, a);
                for (int x = 0; x < 16; x++)
                {
                    tex.SetPixel(x, y, col);
                }
            }

            tex.Apply();
            _fallbackGlowSprite = Sprite.Create(tex, new Rect(0, 0, 16, 32), new Vector2(0.5f, 0.5f), 32f, 0, SpriteMeshType.FullRect);
            return _fallbackGlowSprite;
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
