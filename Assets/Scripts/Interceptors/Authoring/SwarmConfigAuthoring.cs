// ---------------------------------------------------------------------------
// Чіпляється на окремий порожній GameObject (SwarmController).
// Після старту записує SwarmConfig в усі Entity з InterceptorTag.
// Використовує звичайний MonoBehaviour, бо це одноразова ініціалізація —
// не критично для перформансу.
// ---------------------------------------------------------------------------
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

public class SwarmConfigAuthoring : MonoBehaviour
{
    [Header("Circle")]
    public Vector3 circleCenter = Vector3.zero;
    public float circleRadius = 5f;

    [Header("Swarm")]
    public float launchDelay = 0.3f;
    public int maxAttempts = 50;

    void Start()
    {
        var world = World.DefaultGameObjectInjectionWorld;
        if (world == null) return;

        var em = world.EntityManager;

        // --- Записуємо SwarmConfig в усі Entity літачків ---
        var config = new SwarmConfig
        {
            CircleCenter = new float3(circleCenter.x, circleCenter.y, circleCenter.z),
            CircleRadius = circleRadius,
            MaxAttempts = maxAttempts,
        };

        using var entities = em.CreateEntityQuery(
            ComponentType.ReadWrite<SwarmConfig>(),
            ComponentType.ReadOnly<InterceptorTag>()
        ).ToEntityArray(Unity.Collections.Allocator.Temp);

        foreach (var entity in entities)
            em.SetComponentData(entity, config);

        // --- Створюємо singleton LaunchConfig — LaunchSystem сама його прочитає ---
        // Не потрібно тримати референс на систему, не потрібен GetExistingSystemManaged
        var launchEntity = em.CreateEntity();
        em.AddComponentData(launchEntity, new LaunchConfig
        {
            Delay = launchDelay,
            IsActivated = true,
        });
    }
}