using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Visual only. When the lantern is set down, the mesh bobs and a few motes drift around it.
/// The light transform is never moved, so the spotlight stays where it was placed.
/// </summary>
[RequireComponent(typeof(PointLightController))]
public sealed class LanternFloat : MonoBehaviour
{
    [SerializeField] private float amplitude = 0.016f;
    [SerializeField] private float period = 5f / 1.35f;

    private PointLightController lantern;
    private Transform model;
    private Vector3 rest;
    private ParticleSystem motes;
    private bool floating;

    private void Awake()
    {
        lantern = GetComponent<PointLightController>();
        model = transform.Find("Vigil");
        if (model == null)
            return;

        rest = model.localPosition;
        motes = CreateMotes(model);
    }

    private void LateUpdate()
    {
        if (model == null)
            return;

        if (!lantern.IsHeld)
        {
            float bob = amplitude * Mathf.Sin(Time.time * (Mathf.PI * 2f / period));
            model.localPosition = rest + Vector3.up * bob;
            if (!floating)
            {
                motes.Play();
                floating = true;
            }
            return;
        }

        if (!floating)
            return;

        model.localPosition = rest;
        motes.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        floating = false;
    }

    private static ParticleSystem CreateMotes(Transform parent)
    {
        var host = new GameObject("Lantern motes");
        host.transform.SetParent(parent, false);

        var system = host.AddComponent<ParticleSystem>();
        system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = system.main;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(2.4f, 3.8f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.008f, 0.035f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.01f, 0.022f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(1f, 0.72f, 0.32f, 0.4f),
            new Color(0.72f, 0.52f, 1f, 0.32f));
        main.maxParticles = 16;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.gravityModifier = -0.012f;

        var emission = system.emission;
        emission.rateOverTime = 4f;

        var shape = system.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.1f;

        var noise = system.noise;
        noise.enabled = true;
        noise.strength = 0.035f;
        noise.frequency = 0.3f;
        noise.scrollSpeed = 0.12f;

        var fade = system.colorOverLifetime;
        fade.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(1f, 0.78f, 0.42f), 0f),
                new GradientColorKey(new Color(0.68f, 0.5f, 1f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(0.4f, 0.25f),
                new GradientAlphaKey(0f, 1f)
            });
        fade.color = gradient;

        var renderer = host.GetComponent<ParticleSystemRenderer>();
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader != null)
        {
            var material = new Material(shader);
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 1f);
            renderer.material = material;
        }

        return system;
    }
}
