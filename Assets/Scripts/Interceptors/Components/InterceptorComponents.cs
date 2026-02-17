using Unity.Entities;
using Unity.Mathematics;

// ---------------------------------------------------------------------------
// Рух — змінюється кожен кадр
// ---------------------------------------------------------------------------
public struct InterceptorMovement : IComponentData
{
    public float CurrentSpeed;
    public float CurrentAngle;   // degrees, напрямок руху в XZ-площині
    public float MaxSpeed;
    public float Acceleration;
    public float Deceleration;
    public float TurnSpeed;      // degrees/sec
}

// ---------------------------------------------------------------------------
// Ціль — змінюється при AssignTarget
// ---------------------------------------------------------------------------
public struct InterceptorTarget : IComponentData
{
    public float3 TargetPosition;
    public float TargetAngleOnCircle;  // кут точки на колі (для майбутнього розширення)
    public float DistAtAssignment;     // відстань до цілі в момент призначення
    public float PrevDistToTarget;     // для детекції хибної орбіти
}

// ---------------------------------------------------------------------------
// Стан — керується LaunchSystem
// ---------------------------------------------------------------------------
public struct InterceptorState : IComponentData
{
    public bool IsLaunched;
}

// ---------------------------------------------------------------------------
// Конфіг кола — однаковий для всього рою, зберігається на кожній Entity
// (можна зробити ISharedComponentData якщо літачків стане дуже багато,
//  але тоді Burst не зможе читати його напряму в IJobEntity)
// ---------------------------------------------------------------------------
public struct SwarmConfig : IComponentData
{
    public float3 CircleCenter;
    public float CircleRadius;
    public int MaxAttempts;
}

// ---------------------------------------------------------------------------
// Тег для ідентифікації Entity рою (зручно для запитів)
// ---------------------------------------------------------------------------
public struct InterceptorTag : IComponentData { }

// ---------------------------------------------------------------------------
// Singleton-сигнал від SwarmConfigAuthoring до LaunchSystem.
// Створюється один раз в Start(), LaunchSystem читає і активується.
// ---------------------------------------------------------------------------
public struct LaunchConfig : IComponentData
{
    public float Delay;
    public bool IsActivated;
}

// ---------------------------------------------------------------------------
// Тег-сигнал: Entity потребує нової цільової точки.
// Визначений тут щоб бути видимим для всіх систем.
// ---------------------------------------------------------------------------
public struct NeedsNewTarget : IComponentData { }