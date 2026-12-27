using TinyWrecks.Config;
using UnityEngine;

namespace TinyWrecks.Gameplay
{
    /// <summary>
    /// Pooled pixel-square particle emitters for metallic clash sparks and tire peel-out/landing dust.
    /// </summary>
    public class ArenaVfxManager : MonoBehaviour
    {
        public static ArenaVfxManager Instance { get; private set; }

        private ParticleSystem _sparkParticles;
        private ParticleSystem _dustParticles;
        private ParticleSystem _iceSprayParticles;
        private ParticleSystem _snowParticles;
        private ParticleSystem _liquidEmberParticles;
        private ParticleSystem _liquidSplashParticles;
        private ParticleSystem _nitroFlameParticles;
        private ParticleSystem _speedLinesParticles;
        private ParticleSystem _lunarStarsParticles;
        private ParticleSystem _damageSmokeParticles;

        public bool IsIceSurface { get; private set; }
        public bool IsSnowActive { get; private set; }
        public bool IsNitroActive { get; private set; }
        public bool IsLunarActive { get; private set; }
        public int ActiveLiquidSplashCount => _liquidSplashParticles != null ? _liquidSplashParticles.particleCount : 0;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            _sparkParticles = CreatePoolSystem(
                "VFX_SparkPool",
                new ParticleSystem.MinMaxCurve(0.14f, 0.30f),
                new ParticleSystem.MinMaxCurve(3.5f, 9.5f),
                new ParticleSystem.MinMaxCurve(0.10f, 0.22f),
                1.6f,
                new ParticleSystem.MinMaxGradient(Palette.StarGold, Palette.LavaCore),
                18);

            Color dustLight = new Color(0.76f, 0.72f, 0.65f, 0.72f);
            Color dustDark = new Color(0.45f, 0.44f, 0.48f, 0.55f);
            _dustParticles = CreatePoolSystem(
                "VFX_DustPool",
                new ParticleSystem.MinMaxCurve(0.24f, 0.44f),
                new ParticleSystem.MinMaxCurve(0.9f, 2.8f),
                new ParticleSystem.MinMaxCurve(0.16f, 0.30f),
                -0.18f,
                new ParticleSystem.MinMaxGradient(dustLight, dustDark),
                12);

            Color iceBright = new Color(0.95f, 0.99f, 1f, 0.95f); // #F2FDFF
            Color iceCyan = new Color(0.30f, 0.88f, 1f, 0.85f);   // #4CE0FF
            _iceSprayParticles = CreatePoolSystem(
                "VFX_IceSprayPool",
                new ParticleSystem.MinMaxCurve(0.20f, 0.42f),
                new ParticleSystem.MinMaxCurve(1.6f, 5.2f),
                new ParticleSystem.MinMaxCurve(0.11f, 0.24f),
                0.9f,
                new ParticleSystem.MinMaxGradient(iceBright, iceCyan),
                14);

            _snowParticles = CreateSnowSystem();
            _liquidEmberParticles = CreateLiquidEmberSystem();
            _liquidSplashParticles = CreateLiquidSplashSystem();

            _nitroFlameParticles = CreatePoolSystem(
                "VFX_NitroFlames",
                new ParticleSystem.MinMaxCurve(0.11f, 0.22f),
                new ParticleSystem.MinMaxCurve(2.0f, 4.0f),
                new ParticleSystem.MinMaxCurve(0.14f, 0.28f),
                -0.15f,
                new ParticleSystem.MinMaxGradient(new Color(1f, 0.95f, 0.46f, 0.96f), new Color(1f, 0.36f, 0.08f, 0.88f)),
                13);
            var nitroMain = _nitroFlameParticles.main;
            nitroMain.maxParticles = 120;

            _damageSmokeParticles = CreatePoolSystem(
                "VFX_DamageSmoke",
                new ParticleSystem.MinMaxCurve(0.42f, 0.78f),
                new ParticleSystem.MinMaxCurve(0.5f, 1.5f),
                new ParticleSystem.MinMaxCurve(0.14f, 0.28f),
                -0.35f,
                new ParticleSystem.MinMaxGradient(new Color(0.29f, 0.32f, 0.42f, 0.78f), new Color(0.11f, 0.13f, 0.18f, 0.55f)),
                6);
            var smokeMain = _damageSmokeParticles.main;
            smokeMain.maxParticles = 120;

            _speedLinesParticles = CreateSpeedLinesSystem();
            _lunarStarsParticles = CreateLunarStarsSystem();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public void EmitSparks(Vector2 worldPos, int count = 10)
        {
            if (_sparkParticles == null)
            {
                return;
            }

            _sparkParticles.transform.position = new Vector3(worldPos.x, worldPos.y, -0.15f);
            _sparkParticles.Emit(count);
        }

        public void SetIceSurface(bool active)
        {
            IsIceSurface = active;
        }

        public void SetSnowActive(bool active)
        {
            IsSnowActive = active;
            if (_snowParticles == null)
            {
                return;
            }

            ParticleSystem.EmissionModule emission = _snowParticles.emission;
            if (active)
            {
                emission.enabled = true;
                _snowParticles.Simulate(4.0f, true, true);
                _snowParticles.Play();
            }
            else
            {
                emission.enabled = false;
                _snowParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        public void EmitIceSpray(Vector2 worldPos, int count = 5)
        {
            if (_iceSprayParticles == null)
            {
                return;
            }

            _iceSprayParticles.transform.position = new Vector3(worldPos.x, worldPos.y, -0.08f);
            _iceSprayParticles.Emit(count);
        }

        public void EmitDust(Vector2 worldPos, int count = 4)
        {
            if (IsIceSurface)
            {
                EmitIceSpray(worldPos, count + 2);
                return;
            }

            if (_dustParticles == null)
            {
                return;
            }

            _dustParticles.transform.position = new Vector3(worldPos.x, worldPos.y, -0.05f);
            _dustParticles.Emit(count);
        }

        public void EmitLiquidEmber(Vector2 worldPos, Color color, int count = 1)
        {
            if (_liquidEmberParticles == null)
            {
                return;
            }

            for (int i = 0; i < count; i++)
            {
                ParticleSystem.EmitParams emitParams = new ParticleSystem.EmitParams
                {
                    position = new Vector3(worldPos.x, worldPos.y, -0.12f),
                    startColor = color,
                    velocity = new Vector3(Random.Range(-0.55f, 0.55f), Random.Range(1.2f, 3.0f), 0f)
                };
                _liquidEmberParticles.Emit(emitParams, 1);
            }
        }

        public void SetNitroActive(bool active)
        {
            IsNitroActive = active;
            if (_speedLinesParticles == null)
            {
                return;
            }

            ParticleSystem.EmissionModule emission = _speedLinesParticles.emission;
            if (active)
            {
                emission.enabled = true;
                _speedLinesParticles.Simulate(1.2f, true, true);
                _speedLinesParticles.Play();
            }
            else
            {
                emission.enabled = false;
                _speedLinesParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        public void SetLunarActive(bool active)
        {
            IsLunarActive = active;
            if (_lunarStarsParticles == null)
            {
                return;
            }

            ParticleSystem.EmissionModule emission = _lunarStarsParticles.emission;
            if (active)
            {
                emission.enabled = true;
                _lunarStarsParticles.Simulate(4.0f, true, true);
                _lunarStarsParticles.Play();
            }
            else
            {
                emission.enabled = false;
                _lunarStarsParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        public void EmitNitroFlame(Vector2 worldPos, Vector2 exhaustDir, int count = 2)
        {
            if (_nitroFlameParticles == null)
            {
                return;
            }

            Vector2 dir = exhaustDir.sqrMagnitude > 0.001f ? exhaustDir.normalized : Vector2.left;
            for (int i = 0; i < count; i++)
            {
                Vector2 jitter = new Vector2(Random.Range(-0.22f, 0.22f), Random.Range(-0.28f, 0.28f));
                ParticleSystem.EmitParams emitParams = new ParticleSystem.EmitParams
                {
                    position = new Vector3(worldPos.x, worldPos.y, -0.06f),
                    velocity = (dir + jitter).normalized * Random.Range(3.5f, 7.0f)
                };
                _nitroFlameParticles.Emit(emitParams, 1);
            }
        }

        public void EmitDamageSmoke(Vector2 worldPos, int count = 1)
        {
            if (_damageSmokeParticles == null)
            {
                return;
            }

            _damageSmokeParticles.transform.position = new Vector3(worldPos.x, worldPos.y, -0.04f);
            _damageSmokeParticles.Emit(count);
        }

        public void EmitLiquidSplash(Vector2 worldPos, Color coreColor, Color crustColor, float intensity, int count = 12)
        {
            if (_liquidSplashParticles == null)
            {
                return;
            }

            float power = Mathf.Clamp(intensity, 0.35f, 1.8f);
            for (int i = 0; i < count; i++)
            {
                Color dropCol = Random.value < 0.45f
                    ? Color.Lerp(crustColor, Color.white, Random.Range(0.05f, 0.45f))
                    : Color.Lerp(coreColor, crustColor, Random.Range(0f, 0.65f));
                dropCol.a = 0.96f;

                float vx = Random.Range(-3.8f, 3.8f) * power;
                float vy = Random.Range(3.2f, 7.6f) * power;
                ParticleSystem.EmitParams emitParams = new ParticleSystem.EmitParams
                {
                    position = new Vector3(worldPos.x + Random.Range(-0.28f, 0.28f), worldPos.y + 0.08f, -0.14f),
                    startColor = dropCol,
                    startSize = Random.Range(0.11f, 0.24f) * Mathf.Lerp(0.85f, 1.25f, Mathf.Clamp01(power - 0.35f)),
                    velocity = new Vector3(vx, vy, 0f)
                };
                _liquidSplashParticles.Emit(emitParams, 1);
            }

            EmitLiquidEmber(worldPos + new Vector2(0f, 0.14f), crustColor, Mathf.Clamp(count / 4, 2, 5));
        }

        public void EmitLiquidWake(Vector2 worldPos, float moveDirX, Color coreColor, Color crustColor, float speed)
        {
            if (_liquidSplashParticles == null)
            {
                return;
            }

            float dir = moveDirX >= 0f ? -1f : 1f;
            float power = Mathf.Clamp(Mathf.Abs(speed) / 6f, 0.45f, 1.4f);
            int count = speed > 5.5f ? 5 : 3;

            for (int i = 0; i < count; i++)
            {
                Color dropCol = Random.value < 0.55f ? crustColor : coreColor;
                dropCol.a = 0.95f;
                ParticleSystem.EmitParams emitParams = new ParticleSystem.EmitParams
                {
                    position = new Vector3(worldPos.x + dir * Random.Range(0f, 0.3f), worldPos.y + 0.06f, -0.13f),
                    startColor = dropCol,
                    startSize = Random.Range(0.09f, 0.19f),
                    velocity = new Vector3(dir * Random.Range(1.4f, 4.2f) * power, Random.Range(1.8f, 4.6f) * power, 0f)
                };
                _liquidSplashParticles.Emit(emitParams, 1);
            }
        }

        public void ClearCombatParticles()
        {
            _nitroFlameParticles?.Clear();
            _damageSmokeParticles?.Clear();
            _liquidEmberParticles?.Clear();
            _liquidSplashParticles?.Clear();
        }

        public void ClearLiquidEmbers()
        {
            if (_liquidEmberParticles != null)
            {
                _liquidEmberParticles.Clear();
            }

            if (_liquidSplashParticles != null)
            {
                _liquidSplashParticles.Clear();
            }
        }

        private ParticleSystem CreateLiquidSplashSystem()
        {
            GameObject go = new GameObject("VFX_LiquidSplash");
            go.transform.SetParent(transform, false);
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.62f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.11f, 0.24f);
            main.gravityModifier = 1.65f;
            main.maxParticles = 180;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.useUnscaledTime = false;

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = false;

            ParticleSystem.SizeOverLifetimeModule sizeOverLifetime = ps.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            AnimationCurve shrink = new AnimationCurve(
                new Keyframe(0f, 1f),
                new Keyframe(0.7f, 0.85f),
                new Keyframe(1f, 0.15f));
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, shrink);

            ParticleSystemRenderer renderer = ps.GetComponent<ParticleSystemRenderer>();
            Shader shader = Shader.Find("Sprites/Default");
            if (shader != null)
            {
                renderer.sharedMaterial = new Material(shader);
            }

            renderer.sortingOrder = 19;
            return ps;
        }

        private ParticleSystem CreateLiquidEmberSystem()
        {
            GameObject go = new GameObject("VFX_LiquidEmbers");
            go.transform.SetParent(transform, false);
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.95f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.19f);
            main.gravityModifier = -0.25f;
            main.maxParticles = 140;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.useUnscaledTime = false;

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = false;

            ParticleSystem.SizeOverLifetimeModule sizeOverLifetime = ps.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            AnimationCurve shrink = new AnimationCurve(
                new Keyframe(0f, 1f),
                new Keyframe(1f, 0.08f));
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, shrink);

            ParticleSystemRenderer renderer = ps.GetComponent<ParticleSystemRenderer>();
            Shader shader = Shader.Find("Sprites/Default");
            if (shader != null)
            {
                renderer.sharedMaterial = new Material(shader);
            }

            renderer.sortingOrder = 17;
            return ps;
        }

        private ParticleSystem CreateSpeedLinesSystem()
        {
            GameObject go = new GameObject("VFX_SpeedLines");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(14f, 0.5f, -0.1f);

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.duration = 2f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 1.8f);
            main.startSpeed = 0f;
            main.startSize3D = true;
            main.startSizeX = new ParticleSystem.MinMaxCurve(0.85f, 1.45f);
            main.startSizeY = new ParticleSystem.MinMaxCurve(0.035f, 0.055f);
            main.startSizeZ = 1f;
            main.maxParticles = 60;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.useUnscaledTime = false;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1f, 0.94f, 0.72f, 0.36f),
                new Color(1f, 0.72f, 0.32f, 0.22f));

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = false;
            emission.rateOverTime = 18f;

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(1.5f, 11f, 0.1f);

            ParticleSystem.VelocityOverLifetimeModule vol = ps.velocityOverLifetime;
            vol.enabled = true;
            vol.space = ParticleSystemSimulationSpace.World;
            vol.x = new ParticleSystem.MinMaxCurve(-24f, -16f);
            vol.y = new ParticleSystem.MinMaxCurve(0f, 0f);
            vol.z = new ParticleSystem.MinMaxCurve(0f, 0f);

            ParticleSystemRenderer renderer = ps.GetComponent<ParticleSystemRenderer>();
            Shader shader = Shader.Find("Sprites/Default");
            if (shader != null)
            {
                renderer.sharedMaterial = new Material(shader);
            }

            renderer.sortingOrder = -4;
            return ps;
        }

        private ParticleSystem CreateLunarStarsSystem()
        {
            GameObject go = new GameObject("VFX_LunarStars");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(0f, 1.2f, -0.05f);

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.duration = 4f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4.0f, 7.0f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.11f, 0.22f);
            main.maxParticles = 220;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.useUnscaledTime = false;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.95f, 0.98f, 1f, 0.95f),
                new Color(0.68f, 0.80f, 1f, 0.72f));

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = false;
            emission.rateOverTime = 36f;

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(26f, 13f, 0.1f);

            ParticleSystem.VelocityOverLifetimeModule vol = ps.velocityOverLifetime;
            vol.enabled = true;
            vol.space = ParticleSystemSimulationSpace.World;
            vol.x = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f);
            vol.y = new ParticleSystem.MinMaxCurve(0.12f, 0.36f);
            vol.z = new ParticleSystem.MinMaxCurve(0f, 0f);

            ParticleSystem.SizeOverLifetimeModule sol = ps.sizeOverLifetime;
            sol.enabled = true;
            AnimationCurve twinkle = new AnimationCurve(
                new Keyframe(0f, 0f),
                new Keyframe(0.25f, 1f),
                new Keyframe(0.6f, 0.55f),
                new Keyframe(0.85f, 1f),
                new Keyframe(1f, 0f));
            sol.size = new ParticleSystem.MinMaxCurve(1f, twinkle);

            ParticleSystemRenderer renderer = ps.GetComponent<ParticleSystemRenderer>();
            Shader shader = Shader.Find("Sprites/Default");
            if (shader != null)
            {
                renderer.sharedMaterial = new Material(shader);
            }

            renderer.sortingOrder = -5;
            return ps;
        }

        private ParticleSystem CreateSnowSystem()
        {
            GameObject go = new GameObject("VFX_Snowfall");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(0f, 8.8f, -0.1f);

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.duration = 4f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3.8f, 5.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.7f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.09f, 0.18f);
            main.gravityModifier = 0.10f;
            main.maxParticles = 260;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.useUnscaledTime = false;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.95f, 0.99f, 1f, 0.85f),
                new Color(0.55f, 0.92f, 1f, 0.55f));

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = false;
            emission.rateOverTime = 42f;

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(26f, 1.0f, 0.1f);

            ParticleSystem.VelocityOverLifetimeModule vol = ps.velocityOverLifetime;
            vol.enabled = true;
            vol.space = ParticleSystemSimulationSpace.World;
            vol.x = new ParticleSystem.MinMaxCurve(-1.3f, -0.4f);
            vol.y = new ParticleSystem.MinMaxCurve(-2.2f, -1.2f);
            vol.z = new ParticleSystem.MinMaxCurve(0f, 0f);

            ParticleSystemRenderer renderer = ps.GetComponent<ParticleSystemRenderer>();
            Shader shader = Shader.Find("Sprites/Default");
            if (shader != null)
            {
                renderer.sharedMaterial = new Material(shader);
            }

            renderer.sortingOrder = 14;
            return ps;
        }

        private ParticleSystem CreatePoolSystem(
            string goName,
            ParticleSystem.MinMaxCurve lifetime,
            ParticleSystem.MinMaxCurve speed,
            ParticleSystem.MinMaxCurve size,
            float gravity,
            ParticleSystem.MinMaxGradient colorGrad,
            int sortingOrder)
        {
            GameObject go = new GameObject(goName);
            go.transform.SetParent(transform, false);
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.6f;
            main.startLifetime = lifetime;
            main.startSpeed = speed;
            main.startSize = size;
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.useUnscaledTime = false;
            main.startColor = colorGrad;

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = false;

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.14f;

            ParticleSystem.SizeOverLifetimeModule sizeOverLifetime = ps.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            AnimationCurve shrink = new AnimationCurve(
                new Keyframe(0f, 1f),
                new Keyframe(1f, 0.05f));
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, shrink);

            ParticleSystemRenderer renderer = ps.GetComponent<ParticleSystemRenderer>();
            Shader shader = Shader.Find("Sprites/Default");
            if (shader != null)
            {
                renderer.sharedMaterial = new Material(shader);
            }

            renderer.sortingOrder = sortingOrder;
            return ps;
        }
    }
}
