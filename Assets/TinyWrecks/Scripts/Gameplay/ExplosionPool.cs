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
        [SerializeField] private int burstCount = 34;

        private void Awake()
        {
            if (burstParticles == null)
            {
                CreateRuntimeParticleSystem();
            }
        }

        public void PlayExplosion(Vector2 worldPos)
        {
            if (burstParticles == null)
            {
                return;
            }

            burstParticles.transform.position = new Vector3(worldPos.x, worldPos.y, -0.2f);
            burstParticles.Emit(burstCount);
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
    }
}
