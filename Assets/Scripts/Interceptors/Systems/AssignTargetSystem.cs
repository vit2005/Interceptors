using Unity.Entities;
using Unity.Burst;
using Unity.Collections;
using Unity.Mathematics;
using Unity.Transforms;

// ---------------------------------------------------------------------------
// AssignTargetSystem — обирає нову точку на колі для кожної Entity
// що має тег NeedsNewTarget.
//
// Запускається ПІСЛЯ LaunchSystem (завдяки [UpdateAfter]).
// Burst-сумісна: тільки unmanaged типи, Unity.Mathematics замість UnityEngine.
// ---------------------------------------------------------------------------
[BurstCompile]
[UpdateAfter(typeof(LaunchSystem))]
public partial struct AssignTargetSystem : ISystem
{
    // Random потребує seed — зберігаємо між кадрами щоб не повторювались послідовності
    private Random _random;

    [BurstCompile]
    public void OnCreate(ref SystemState state)
    {
        // Seed на основі часу — достатньо для ігрових цілей
        _random = Random.CreateFromIndex(12345u);
        state.RequireForUpdate<NeedsNewTarget>();
    }

    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        var ecb = new EntityCommandBuffer(Allocator.Temp);

        foreach (var (target, movement, config, transform, entity) in
                 SystemAPI.Query<
                     RefRW<InterceptorTarget>,
                     RefRO<InterceptorMovement>,
                     RefRO<SwarmConfig>,
                     RefRO<LocalTransform>>()
                          .WithAll<NeedsNewTarget>()
                          .WithEntityAccess())
        {
            float3 currentPos = transform.ValueRO.Position;
            float3 center = config.ValueRO.CircleCenter;
            float radius = config.ValueRO.CircleRadius;
            int maxAttempts = config.ValueRO.MaxAttempts;
            float radiusSq = radius * radius;

            float chosenAngle = 0f;
            bool found = false;

            float px = currentPos.x;
            float pz = currentPos.z;

            for (int attempt = 0; attempt < maxAttempts; attempt++)
            {
                chosenAngle = _random.NextFloat(0f, 360f);

                float rad = math.radians(chosenAngle);
                float cx = center.x + math.sin(rad) * radius;
                float cz = center.z + math.cos(rad) * radius;

                float dx = px - cx;
                float dz = pz - cz;
                float distSq = dx * dx + dz * dz;

                if (distSq >= radiusSq)
                {
                    found = true;
                    break;
                }
            }

            // Якщо не знайшли за maxAttempts — беремо протилежну точку від поточної,
            // це гарантовано далеко (хорда через центр = 2R)
            if (!found)
            {
                float3 fromCenter = currentPos - center;
                fromCenter.y = 0f;
                // Нормалізуємо і беремо протилежний напрямок
                float len = math.length(fromCenter);
                if (len > 0.001f)
                    fromCenter = -fromCenter / len;
                else
                    fromCenter = new float3(1f, 0f, 0f);

                float3 opposite = center + fromCenter * radius;
                chosenAngle = math.degrees(math.atan2(fromCenter.x, fromCenter.z)) + 180f;

                float3 newPos = new float3(
                    center.x + math.sin(math.radians(chosenAngle)) * radius,
                    center.y,
                    center.z + math.cos(math.radians(chosenAngle)) * radius
                );

                // Рахуємо відстань до fallback точки
                float tdx = px - newPos.x;
                float tdz = pz - newPos.z;
                float dist = math.sqrt(tdx * tdx + tdz * tdz);

                target.ValueRW.TargetPosition = newPos;
                target.ValueRW.TargetAngleOnCircle = chosenAngle;
                target.ValueRW.DistAtAssignment = dist;
                target.ValueRW.PrevDistToTarget = dist;

                ecb.RemoveComponent<NeedsNewTarget>(entity);
                continue;
            }

            // Записуємо знайдену точку
            float finalRad = math.radians(chosenAngle);
            float3 targetPos = new float3(
                center.x + math.sin(finalRad) * radius,
                center.y,
                center.z + math.cos(finalRad) * radius
            );

            float tdx2 = px - targetPos.x;
            float tdz2 = pz - targetPos.z;
            float dist2 = math.sqrt(tdx2 * tdx2 + tdz2 * tdz2);

            target.ValueRW.TargetPosition = targetPos;
            target.ValueRW.TargetAngleOnCircle = chosenAngle;
            target.ValueRW.DistAtAssignment = dist2;
            target.ValueRW.PrevDistToTarget = dist2;

            ecb.RemoveComponent<NeedsNewTarget>(entity);
        }

        ecb.Playback(state.EntityManager);
        ecb.Dispose();
    }

    [BurstCompile]
    public void OnDestroy(ref SystemState state) { }
}