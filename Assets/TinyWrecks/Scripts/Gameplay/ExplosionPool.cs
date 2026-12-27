using TinyWrecks.Config;
using UnityEngine;

namespace TinyWrecks.Gameplay
{
    /// <summary>
    /// Zero-allocation pooled explosion burst VFX using a single reusable ParticleSystem.
    /// </summary>
    public class ExplosionPool : MonoBehaviour
    {
        [SerializeField] private ParticleSystem burstParticles;
        [SerializeField] private ParticleSystem debrisParticles;
        [SerializeField] private int burstCount = 34;
        [SerializeField] private int debrisCount = 16;

        private ParticleSystem _impactFlashParticles;
        private ParticleSystem _wreckSmokeParticles;

        public int ActiveExplosionBurstCount => burstParticles != null ? burstParticles.particleCount : 0;
        public int ActiveImpactFlashCount => _impactFlashParticles != null ? _impactFlashParticles.particleCount : 0;
        public int ActiveWreckSmokeCount => _wreckSmokeParticles != null ? _wreckSmokeParticles.particleCount : 0;

        private void Awake()
        {
            if (burstParticles == null)
            {
                CreateRuntimeParticleSystem();
            }

            if (debrisParticles == null)
            {
                CreateDebrisParticleSystem();
            }

            if (_impactFlashParticles == null)
            {
                CreateImpactFlashParticleSystem();
            }

            if (_wreckSmokeParticles == null)
            {
                CreateWreckSmokeParticleSystem();
            }
        }

        public void PlayExplosion(Vector2 worldPos)
        {
            Vector3 pos = new Vector3(worldPos.x, worldPos.y, -0.2f);
            if (burstParticles != null)
            {
                burstParticles.transform.position = pos;
                burstParticles.Emit(burstCount);
            }

            if (debrisParticles != null)
            {
                debrisParticles.transform.position = pos;
                debrisParticles.Emit(debrisCount);
            }
        }

        public void PlayImpactKnockout(Vector2 headImpactPos, Vector2 chassisPos, bool includeWreckDebris = true)
        {
            if (_impactFlashParticles != null)
            {
                _impactFlashParticles.transform.position = new Vector3(headImpactPos.x, headImpactPos.y, -0.24f);
                _impactFlashParticles.Emit(20);
            }

            Vector3 carPos = new Vector3(chassisPos.x, chassisPos.y, -0.18f);
            if (_wreckSmokeParticles != null)
            {
                _wreckSmokeParticles.transform.position = carPos;
                _wreckSmokeParticles.Emit(12);
            }

            if (includeWreckDebris && debrisParticles != null)
            {
                debrisParticles.transform.position = carPos;
                debrisParticles.Emit(debrisCount);
            }
        }

        private void CreateImpactFlashParticleSystem()
        {
            GameObject go = new GameObject("KO_ImpactFlash");
            go.transform.SetParent(transform, false);
            _impactFlashParticles = go.AddComponent<ParticleSystem>();
            _impactFlashParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = _impactFlashParticles.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.4f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.14f, 0.28f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(4.5f, 11.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.16f, 0.34f);
            main.gravityModifier = 0.15f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.useUnscaledTime = true;
            main.startColor = new ParticleSystem.MinMaxGradient(Color.white, Palette.StarGold);

            ParticleSystem.EmissionModule emission = _impactFlashParticles.emission;
            emission.enabled = false;

            ParticleSystem.ShapeModule shape = _impactFlashParticles.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.18f;

            ParticleSystem.SizeOverLifetimeModule sizeOverLifetime = _impactFlashParticles.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 1f),
                new Keyframe(1f, 0f)));

            ParticleSystemRenderer renderer = _impactFlashParticles.GetComponent<ParticleSystemRenderer>();
            Shader shader = Shader.Find("Sprites/Default");
            if (shader != null)
            {
                renderer.sharedMaterial = new Material(shader);
            }

            renderer.sortingOrder = 22;
        }

        private void CreateWreckSmokeParticleSystem()
        {
            GameObject go = new GameObject("KO_WreckSmoke");
            go.transform.SetParent(transform, false);
            _wreckSmokeParticles = go.AddComponent<ParticleSystem>();
            _wreckSmokeParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = _wreckSmokeParticles.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.8f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.70f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 4.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.24f, 0.52f);
            main.gravityModifier = -0.35f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.useUnscaledTime = true;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.36f, 0.40f, 0.50f, 0.82f),
                new Color(0.14f, 0.16f, 0.22f, 0.65f));

            ParticleSystem.EmissionModule emission = _wreckSmokeParticles.emission;
            emission.enabled = false;

            ParticleSystem.ShapeModule shape = _wreckSmokeParticles.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.35f;

            ParticleSystem.SizeOverLifetimeModule sizeOverLifetime = _wreckSmokeParticles.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.75f),
                new Keyframe(0.35f, 1.15f),
                new Keyframe(1f, 0.25f)));

            ParticleSystemRenderer renderer = _wreckSmokeParticles.GetComponent<ParticleSystemRenderer>();
            Shader shader = Shader.Find("Sprites/Default");
            if (shader != null)
            {
                renderer.sharedMaterial = new Material(shader);
            }

            renderer.sortingOrder = 19;
        }

        private void CreateRuntimeParticleSystem()
        {
            GameObject go = new GameObject("KO_ExplosionParticles");
            go.transform.SetParent(transform, false);
            burstParticles = go.AddComponent<ParticleSystem>();
            burstParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = burstParticles.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.7f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.55f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(4f, 12f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.55f);
            main.gravityModifier = 1.1f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.useUnscaledTime = true;

            ParticleSystem.MinMaxGradient grad = new ParticleSystem.MinMaxGradient(
                Palette.StarGold,
                Palette.LavaCore);
            main.startColor = grad;

            ParticleSystem.EmissionModule emission = burstParticles.emission;
            emission.enabled = false;

            ParticleSystem.ShapeModule shape = burstParticles.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.25f;

            ParticleSystem.SizeOverLifetimeModule sizeOverLifetime = burstParticles.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            AnimationCurve shrink = new AnimationCurve(
                new Keyframe(0f, 1f),
                new Keyframe(1f, 0f));
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, shrink);

            ParticleSystemRenderer renderer = burstParticles.GetComponent<ParticleSystemRenderer>();
            Shader shader = Shader.Find("Sprites/Default");
            if (shader != null)
            {
                Material mat = new Material(shader);
                renderer.sharedMaterial = mat;
            }

            renderer.sortingOrder = 20;
        }

        private void CreateDebrisParticleSystem()
        {
            GameObject go = new GameObject("KO_DebrisParticles");
            go.transform.SetParent(transform, false);
            debrisParticles = go.AddComponent<ParticleSystem>();
            debrisParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = debrisParticles.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 1.0f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.90f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(5.5f, 14f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.16f, 0.34f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = 2.2f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.useUnscaledTime = true;
            main.startColor = new ParticleSystem.MinMaxGradient(Palette.ArenaTrim, Palette.TireRubber);

            ParticleSystem.EmissionModule emission = debrisParticles.emission;
            emission.enabled = false;

            ParticleSystem.ShapeModule shape = debrisParticles.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.3f;

            ParticleSystem.RotationOverLifetimeModule rot = debrisParticles.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-8f, 8f);

            ParticleSystemRenderer renderer = debrisParticles.GetComponent<ParticleSystemRenderer>();
            Shader shader = Shader.Find("Sprites/Default");
            if (shader != null)
            {
                renderer.sharedMaterial = new Material(shader);
            }

            renderer.sortingOrder = 19;
        }
    }
}
