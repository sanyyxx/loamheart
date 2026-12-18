using UnityEngine;

/// <summary>
/// Эффекты, которые создаются кодом — не нужно рисовать частицы и делать префабы.
/// Мягкая светящаяся точка генерируется программно, искры — ParticleSystem на лету.
/// С Bloom (пост-обработка) всё это красиво светится.
/// </summary>
public static class Vfx
{
    static Texture2D softDot;
    static Material particleMaterial;

    /// <summary>Мягкий круг: белый в центре, прозрачный к краям.</summary>
    public static Texture2D SoftDot
    {
        get
        {
            if (softDot) return softDot;
            const int size = 64;
            softDot = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                name = "SoftDot"
            };
            float r = size / 2f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r)) / r;
                float a = Mathf.Clamp01(1f - d);
                softDot.SetPixel(x, y, new Color(1, 1, 1, a * a));
            }
            softDot.Apply();
            return softDot;
        }
    }

    public static Material ParticleMaterial
    {
        get
        {
            if (particleMaterial) return particleMaterial;
            var shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default")
                         ?? Shader.Find("Sprites/Default");
            particleMaterial = new Material(shader) { name = "VfxParticles", mainTexture = SoftDot };
            return particleMaterial;
        }
    }

    /// <summary>
    /// Разлёт искр/частиц из точки. Объект сам удаляется после окончания.
    /// </summary>
    public static void Burst(Vector3 position, Color color, int count = 12, float speed = 7f,
                             float size = 0.18f, float lifetime = 0.35f, float gravity = 0.6f,
                             bool streaks = true)
    {
        if (!GameSettings.RichParticles) count = Mathf.CeilToInt(count * 0.4f);
        var go = new GameObject("VfxBurst");
        go.transform.position = position;
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.loop = false;
        main.duration = 0.1f;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.5f, lifetime);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.3f, speed);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.4f, size);
        main.startColor = color;
        main.gravityModifier = gravity;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.stopAction = ParticleSystemStopAction.Destroy;

        var emission = ps.emission;
        emission.rateOverTime = 0;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.1f;

        var sizeOverLife = ps.sizeOverLifetime;
        sizeOverLife.enabled = true;
        sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 1, 1, 0));

        var limit = ps.limitVelocityOverLifetime;
        limit.enabled = true;
        limit.dampen = 0.15f;
        limit.limit = 0f;

        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.material = ParticleMaterial;
        renderer.sortingOrder = 50;
        if (streaks)
        {
            // Вытянутые по скорости частицы — выглядят как искры
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.04f;
            renderer.lengthScale = 1.5f;
        }

        ps.Play();
    }

    // ---- Готовые пресеты, чтобы стиль эффектов был единым ----

    /// <summary>Попадание игрока по врагу: белые искры.</summary>
    public static void HitSpark(Vector3 pos) =>
        Burst(pos, new Color(1f, 0.97f, 0.9f), count: 10, speed: 9f, size: 0.2f, lifetime: 0.25f, gravity: 0f);

    /// <summary>Игрок получил урон: тёмные клочья.</summary>
    public static void PlayerHurt(Vector3 pos) =>
        Burst(pos, new Color(0.08f, 0.08f, 0.12f), count: 16, speed: 6f, size: 0.3f, lifetime: 0.5f, gravity: 0.3f, streaks: false);

    /// <summary>Смерть врага: всплеск "сущности" цвета врага.</summary>
    public static void EnemyDeath(Vector3 pos, Color essence) =>
        Burst(pos, essence, count: 24, speed: 8f, size: 0.3f, lifetime: 0.6f, gravity: 1f, streaks: false);

    /// <summary>Пыль от удара о землю.</summary>
    public static void Dust(Vector3 pos) =>
        Burst(pos, new Color(0.7f, 0.72f, 0.75f, 0.6f), count: 14, speed: 4f, size: 0.4f, lifetime: 0.6f, gravity: -0.05f, streaks: false);
}
