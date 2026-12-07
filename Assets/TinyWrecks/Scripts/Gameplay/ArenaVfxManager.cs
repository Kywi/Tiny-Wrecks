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

        public void EmitDust(Vector2 worldPos, int count = 4)
        {
            if (_dustParticles == null)
            {
                return;
            }

            _dustParticles.transform.position = new Vector3(worldPos.x, worldPos.y, -0.05f);
            _dustParticles.Emit(count);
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
