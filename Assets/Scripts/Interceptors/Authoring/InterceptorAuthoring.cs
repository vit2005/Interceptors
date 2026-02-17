// ---------------------------------------------------------------------------
// Чіпляється на кожен GameObject-літачок на сцені.
// Baker конвертує його в Entity з усіма потрібними компонентами.
// ---------------------------------------------------------------------------
using Unity.Entities;
using Unity.Mathematics;
using Unity.Rendering;
using UnityEngine;

public class InterceptorAuthoring : MonoBehaviour
{
    [Header("Movement")]
    public float maxSpeed = 6f;
    public float acceleration = 4f;
    public float deceleration = 6f;
    public float turnSpeed = 120f;

    public class Baker : Baker<InterceptorAuthoring>
    {
        public override void Bake(InterceptorAuthoring authoring)
        {
            Entity entity = GetEntity(TransformUsageFlags.Dynamic);

            // MeshRenderer автоматично конвертується в Entities Graphics компоненти
            // через вбудований MeshRendererBaker — нам не треба нічого додавати

            AddComponent(entity, new InterceptorMovement
            {
                CurrentSpeed = 0f,
                CurrentAngle = 0f,
                MaxSpeed = authoring.maxSpeed,
                Acceleration = authoring.acceleration,
                Deceleration = authoring.deceleration,
                TurnSpeed = authoring.turnSpeed,
            });

            AddComponent(entity, new InterceptorTarget
            {
                TargetPosition = float3.zero,
                TargetAngleOnCircle = 0f,
                DistAtAssignment = float.MaxValue,
                PrevDistToTarget = float.MaxValue,
            });

            AddComponent(entity, new InterceptorState
            {
                IsLaunched = false,
            });

            AddComponent(entity, new SwarmConfig
            {
                CircleCenter = float3.zero,
                CircleRadius = 5f,
                MaxAttempts = 50,
            });

            AddComponent<InterceptorTag>(entity);
        }
    }
}