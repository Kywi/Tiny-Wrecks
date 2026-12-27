using UnityEngine;

namespace TinyWrecks.Arena
{
    /// <summary>
    /// Lightweight 1D Hooke's-law spring-column shallow-water simulation rendered as two
    /// UV-mapped pixel-art meshes: a tiled convection body strip (sortingOrder 15) and a
    /// #0D101A-outlined wavy surface crest strip (sortingOrder 16) that deform seamlessly together.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class LiquidSurfaceSimulator2D : MonoBehaviour
    {
        private const int ColumnCount = 96;
        private const float Stiffness = 78f;
        private const float Damping = 4.2f;
        private const float Spread = 0.24f;
        private const float AmbientWaveAmp = 0.055f;
        private const float TileWorldWidth = 2.0f; // 64px @ 32 PPU
        private const float CrestBelowOffset = 0.42f;
        private const float CrestAboveOffset = 0.36f; // total 0.78m matching LiquidSurface_Pixel.png
        private const float MinDisplacement = -0.55f;
        private const float MaxDisplacement = 0.95f;

        private MeshFilter _crestFilter;
        private MeshRenderer _crestRenderer;
        private Mesh _crestMesh;
        private Material _crestMat;

        private GameObject _bodyGo;
        private MeshFilter _bodyFilter;
        private MeshRenderer _bodyRenderer;
        private Mesh _bodyMesh;
        private Material _bodyMat;

        private float[] _heights;
        private float[] _velocities;
        private float[] _leftDeltas;
        private float[] _rightDeltas;

        // 2 vertical vertices per column for each strip: [0]=bottom, [1]=top
        private Vector3[] _bodyVertices;
        private Vector2[] _bodyUvs;
        private Color[] _bodyColors;

        private Vector3[] _crestVertices;
        private Vector2[] _crestUvs;
        private Color[] _crestColors;

        private int[] _triangles;

        private float _width = 34f;
        private float _bottomLocalY = -5.0f;
        private float _surfaceLocalY = 4.96f;
        private Color _coreColor = new Color(1f, 0.30f, 0.08f, 0.92f);
        private Color _crustColor = new Color(1f, 0.69f, 0.12f, 1f);
        private bool _initialized;

        public float MaxWaveAmplitude { get; private set; }
        public bool HasTextures => _bodyMat != null && _bodyMat.mainTexture != null && _crestMat != null && _crestMat.mainTexture != null;

        private void Awake()
        {
            EnsureInitialized();
        }

        private void OnDestroy()
        {
            if (_crestMesh != null)
            {
                Destroy(_crestMesh);
                _crestMesh = null;
            }

            if (_bodyMesh != null)
            {
                Destroy(_bodyMesh);
                _bodyMesh = null;
            }

            if (_crestMat != null)
            {
                Destroy(_crestMat);
                _crestMat = null;
            }

            if (_bodyMat != null)
            {
                Destroy(_bodyMat);
                _bodyMat = null;
            }
        }

        public void Configure(
            float width,
            float bottomLocalY,
            float surfaceLocalY,
            Texture2D bodyTexture,
            Texture2D crestTexture,
            Color coreColor,
            Color crustColor)
        {
            _width = Mathf.Max(6f, width);
            _bottomLocalY = bottomLocalY;
            _surfaceLocalY = surfaceLocalY;
            _coreColor = coreColor;
            _crustColor = crustColor;

            EnsureInitialized();

            if (_bodyMat != null && bodyTexture != null)
            {
                _bodyMat.mainTexture = bodyTexture;
            }

            if (_crestMat != null && crestTexture != null)
            {
                _crestMat.mainTexture = crestTexture;
            }

            RebuildMeshes();
        }

        public void SetColors(Color coreColor, Color crustColor)
        {
            _coreColor = coreColor;
            _crustColor = crustColor;
        }

        public void Disturb(float worldX, float impulseVelocity, float radius = 1.15f)
        {
            EnsureInitialized();
            float localX = worldX - transform.position.x;
            float halfW = _width * 0.5f;
            float step = _width / (ColumnCount - 1);
            float safeRadius = Mathf.Max(0.35f, radius);

            for (int i = 0; i < ColumnCount; i++)
            {
                float colX = -halfW + i * step;
                float dist = Mathf.Abs(colX - localX);
                if (dist <= safeRadius)
                {
                    float falloff = Mathf.Cos((dist / safeRadius) * Mathf.PI * 0.5f);
                    _velocities[i] = Mathf.Clamp(_velocities[i] + impulseVelocity * falloff, -16f, 16f);
                }
            }
        }

        public void Wake(float worldX, float horizontalSpeed, float radius = 0.75f)
        {
            EnsureInitialized();
            float speedMag = Mathf.Min(Mathf.Abs(horizontalSpeed), 12f);
            if (speedMag < 0.8f)
            {
                return;
            }

            float dir = Mathf.Sign(horizontalSpeed);
            Disturb(worldX, -speedMag * 0.55f, radius);
            Disturb(worldX - dir * radius * 0.75f, speedMag * 0.42f, radius * 0.85f);
        }

        public void ResetWaves()
        {
            EnsureInitialized();
            for (int i = 0; i < ColumnCount; i++)
            {
                _heights[i] = 0f;
                _velocities[i] = 0f;
            }

            MaxWaveAmplitude = 0f;
            RebuildMeshes();
        }

        private void FixedUpdate()
        {
            if (!_initialized)
            {
                return;
            }

            float dt = Mathf.Min(Time.fixedDeltaTime, 0.033f);
            float peak = 0f;

            for (int i = 0; i < ColumnCount; i++)
            {
                float force = -Stiffness * _heights[i] - Damping * _velocities[i];
                _velocities[i] += force * dt;
                _heights[i] = Mathf.Clamp(_heights[i] + _velocities[i] * dt, MinDisplacement, MaxDisplacement);
            }

            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < ColumnCount; i++)
                {
                    if (i > 0)
                    {
                        float d = Spread * (_heights[i] - _heights[i - 1]);
                        _leftDeltas[i] = d;
                        _velocities[i - 1] += d;
                    }

                    if (i < ColumnCount - 1)
                    {
                        float d = Spread * (_heights[i] - _heights[i + 1]);
                        _rightDeltas[i] = d;
                        _velocities[i + 1] += d;
                    }
                }

                for (int i = 0; i < ColumnCount; i++)
                {
                    if (i > 0)
                    {
                        _heights[i - 1] = Mathf.Clamp(_heights[i - 1] + _leftDeltas[i], MinDisplacement, MaxDisplacement);
                    }

                    if (i < ColumnCount - 1)
                    {
                        _heights[i + 1] = Mathf.Clamp(_heights[i + 1] + _rightDeltas[i], MinDisplacement, MaxDisplacement);
                    }
                }
            }

            for (int i = 0; i < ColumnCount; i++)
            {
                float absH = Mathf.Abs(_heights[i]);
                if (absH > peak)
                {
                    peak = absH;
                }
            }

            MaxWaveAmplitude = peak;
        }

        private void LateUpdate()
        {
            if (!_initialized)
            {
                return;
            }

            RebuildMeshes();
        }

        private void EnsureInitialized()
        {
            if (_initialized)
            {
                return;
            }

            _initialized = true;
            _crestFilter = GetComponent<MeshFilter>();
            _crestRenderer = GetComponent<MeshRenderer>();

            Shader shader = Shader.Find("Sprites/Default");
            if (shader != null)
            {
                _bodyMat = new Material(shader) { name = "LiquidWaveBodyMat" };
                _crestMat = new Material(shader) { name = "LiquidWaveCrestMat" };
            }

            if (_crestRenderer != null)
            {
                if (_crestMat != null)
                {
                    _crestRenderer.sharedMaterial = _crestMat;
                }

                _crestRenderer.sortingOrder = 16;
            }

            Transform existingBody = transform.Find("BodyMesh");
            if (existingBody != null)
            {
                _bodyGo = existingBody.gameObject;
                _bodyFilter = _bodyGo.GetComponent<MeshFilter>() ?? _bodyGo.AddComponent<MeshFilter>();
                _bodyRenderer = _bodyGo.GetComponent<MeshRenderer>() ?? _bodyGo.AddComponent<MeshRenderer>();
            }
            else
            {
                _bodyGo = new GameObject("BodyMesh");
                _bodyGo.transform.SetParent(transform, false);
                _bodyGo.transform.localPosition = Vector3.zero;
                _bodyFilter = _bodyGo.AddComponent<MeshFilter>();
                _bodyRenderer = _bodyGo.AddComponent<MeshRenderer>();
            }

            if (_bodyMat != null)
            {
                _bodyRenderer.sharedMaterial = _bodyMat;
            }

            _bodyRenderer.sortingOrder = 15;

            _heights = new float[ColumnCount];
            _velocities = new float[ColumnCount];
            _leftDeltas = new float[ColumnCount];
            _rightDeltas = new float[ColumnCount];

            _bodyVertices = new Vector3[ColumnCount * 2];
            _bodyUvs = new Vector2[ColumnCount * 2];
            _bodyColors = new Color[ColumnCount * 2];

            _crestVertices = new Vector3[ColumnCount * 2];
            _crestUvs = new Vector2[ColumnCount * 2];
            _crestColors = new Color[ColumnCount * 2];

            _triangles = new int[(ColumnCount - 1) * 6];
            int tIdx = 0;
            for (int i = 0; i < ColumnCount - 1; i++)
            {
                int v00 = i * 2;
                int v01 = v00 + 1;
                int v10 = (i + 1) * 2;
                int v11 = v10 + 1;

                _triangles[tIdx++] = v00;
                _triangles[tIdx++] = v01;
                _triangles[tIdx++] = v11;
                _triangles[tIdx++] = v00;
                _triangles[tIdx++] = v11;
                _triangles[tIdx++] = v10;
            }

            _bodyMesh = new Mesh { name = "DynamicLiquidBodyMesh" };
            _bodyMesh.MarkDynamic();
            _bodyFilter.sharedMesh = _bodyMesh;

            _crestMesh = new Mesh { name = "DynamicLiquidCrestMesh" };
            _crestMesh.MarkDynamic();
            if (_crestFilter != null)
            {
                _crestFilter.sharedMesh = _crestMesh;
            }
        }

        private void RebuildMeshes()
        {
            if (_crestMesh == null || _bodyMesh == null)
            {
                return;
            }

            float halfW = _width * 0.5f;
            float step = _width / (ColumnCount - 1);
            float now = Time.time;

            float pulse = 0.5f + 0.5f * Mathf.Sin(now * 4.5f);
            Color baseCrestTint = Color.Lerp(Color.Lerp(_coreColor, _crustColor, 0.72f), _crustColor, pulse);
            Color hotPeakColor = Color.Lerp(_crustColor, Color.white, 0.45f);
            hotPeakColor.a = 1f;

            Color bodyColor = _coreColor;
            float bodyScrollU = now * 0.04f;
            float crestScrollU = now * 0.14f;

            for (int i = 0; i < ColumnCount; i++)
            {
                float x = -halfW + i * step;
                float ambient = Mathf.Sin(now * 2.5f + i * 0.40f) * AmbientWaveAmp
                              + Mathf.Cos(now * 1.8f - i * 0.25f) * (AmbientWaveAmp * 0.5f);
                float dyn = _heights[i];
                float surfaceY = _surfaceLocalY + ambient + dyn;

                int vIdx = i * 2;
                float uBody = (x / TileWorldWidth) + bodyScrollU;
                float vBodyTop = Mathf.Max(0.1f, (surfaceY - _bottomLocalY) / TileWorldWidth);

                _bodyVertices[vIdx] = new Vector3(x, _bottomLocalY, 0f);
                _bodyVertices[vIdx + 1] = new Vector3(x, surfaceY, 0f);
                _bodyUvs[vIdx] = new Vector2(uBody, 0f);
                _bodyUvs[vIdx + 1] = new Vector2(uBody, vBodyTop);
                _bodyColors[vIdx] = bodyColor;
                _bodyColors[vIdx + 1] = bodyColor;

                // Glow ONLY on positive upward splash peaks, never negative troughs
                float heat = Mathf.Clamp01((Mathf.Max(0f, dyn) - 0.08f) / 0.32f);
                Color crestCol = Color.Lerp(baseCrestTint, hotPeakColor, heat);
                crestCol.a = 1f;

                float uCrest = (x / TileWorldWidth) + crestScrollU;
                _crestVertices[vIdx] = new Vector3(x, surfaceY - CrestBelowOffset, 0f);
                _crestVertices[vIdx + 1] = new Vector3(x, surfaceY + CrestAboveOffset, 0f);
                _crestUvs[vIdx] = new Vector2(uCrest, 0f);
                _crestUvs[vIdx + 1] = new Vector2(uCrest, 1f);
                _crestColors[vIdx] = crestCol;
                _crestColors[vIdx + 1] = crestCol;
            }

            _bodyMesh.vertices = _bodyVertices;
            _bodyMesh.uv = _bodyUvs;
            _bodyMesh.colors = _bodyColors;
            if (_bodyMesh.triangles.Length == 0)
            {
                _bodyMesh.triangles = _triangles;
            }
            _bodyMesh.RecalculateBounds();

            _crestMesh.vertices = _crestVertices;
            _crestMesh.uv = _crestUvs;
            _crestMesh.colors = _crestColors;
            if (_crestMesh.triangles.Length == 0)
            {
                _crestMesh.triangles = _triangles;
            }
            _crestMesh.RecalculateBounds();
        }
    }
}
