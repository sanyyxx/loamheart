using UnityEngine;

/// <summary>
/// Светящиеся пылинки, медленно парящие в воздухе вокруг камеры — главный
/// "атмосферный" штрих. Повесьте на Main Camera. Цвет и плотность задаёт ZoneAtmosphere.
/// </summary>
[RequireComponent(typeof(Camera))]
public class AmbientDust : MonoBehaviour
{
    [SerializeField] Color color = new(0.75f, 0.9f, 1f, 0.55f);
    [Tooltip("Частиц в секунду")]
    [SerializeField] float rate = 10f;
    [SerializeField] Vector2 sizeRange = new(0.04f, 0.14f);
    [SerializeField] int sortingOrder = 40;

    ParticleSystem ps;

    void Start()
    {
        var cam = GetComponent<Camera>();
        float h = cam.orthographicSize * 2f + 2f;
        float w = h * cam.aspect + 2f;

        var go = new GameObject("AmbientDust");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(0, 0, 10f); // перед камерой
        ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.loop = true;
        main.prewarm = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 11f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.25f);
        main.startSize = new ParticleSystem.MinMaxCurve(sizeRange.x, sizeRange.y);
        main.simulationSpace = ParticleSystemSimulationSpace.World; // не "прилипают" к камере
        main.maxParticles = 400;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(w, h, 0.1f);

        // Плавное появление и исчезновение
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
            new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.3f), new GradientAlphaKey(1, 0.7f), new GradientAlphaKey(0, 1) });
        col.color = g;

        // Шум — пылинки плавают, а не летят по прямой
        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.25f;
        noise.frequency = 0.15f;
        noise.scrollSpeed = 0.1f;

        var r = go.GetComponent<ParticleSystemRenderer>();
        r.material = Vfx.ParticleMaterial;
        r.sortingOrder = sortingOrder;

        Apply();
        ps.Play();
    }

    public void SetStyle(Color newColor, float newRate)
    {
        color = newColor;
        rate = newRate;
        Apply();
    }

    void Apply()
    {
        if (!ps) return;
        var main = ps.main;
        main.startColor = color;
        var emission = ps.emission;
        emission.rateOverTime = rate;
    }
}
