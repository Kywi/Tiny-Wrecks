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
