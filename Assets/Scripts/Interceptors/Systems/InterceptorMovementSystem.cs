using Unity.Entities;
using Unity.Burst;
using Unity.Collections;
using Unity.Mathematics;
using Unity.Transforms;

// ---------------------------------------------------------------------------
// InterceptorMovementSystem Ч основна система руху.
//
// «апускаЇтьс€ ѕ≤—Ћя AssignTargetSystem.
// ¬икористовуЇ IJobEntity Ч паралельний job що обробл€Ї кожну Entity
// в окремому потоц≥. Burst комп≥люЇ це в SIMD-нативний код.
// ---------------------------------------------------------------------------
[BurstCompile]
[UpdateAfter(typeof(AssignTargetSystem))]
public partial struct InterceptorMovementSystem : ISystem
{
    [BurstCompile]
    public void OnCreate(ref SystemState state)
    {
        state.RequireForUpdate<InterceptorTag>();
    }

    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        float dt = SystemAPI.Time.DeltaTime;

        // —творюЇмо job ≥ одразу запускаЇмо через ScheduleParallel Ч
        // вс≥ Entity обробл€ютьс€ паралельно в worker threads
        var job = new InterceptorMoveJob
        {
            DeltaTime = dt,
            // ECB з ParallelWriter Ч thread-safe запис команд з паралельних тред≥в
            Ecb = SystemAPI
                    .GetSingleton<EndSimulationEntityCommandBufferSystem.Singleton>()
                    .CreateCommandBuffer(state.WorldUnmanaged)
                    .AsParallelWriter(),
        };

        // WithAll<InterceptorState> гарантуЇ що обробл€Їмо т≥льки запущен≥ л≥тачки Ч
        // незапущен≥ ф≥льтруЇмо через WithNone<NeedsNewTarget> ≥ перев≥рку IsLaunched
        state.Dependency = job.ScheduleParallel(state.Dependency);
    }

    [BurstCompile]
    public void OnDestroy(ref SystemState state) { }
}

// ---------------------------------------------------------------------------
// IJobEntity Ч Burst-сум≥сний job дл€ паралельноњ обробки Entity.
//  ожен поле з [Unity.Collections.ReadOnly] або RefRW/RefRO Ч
// це пр€мий доступ до пам'€т≥ Entity без боксингу ≥ алокац≥й.
// ---------------------------------------------------------------------------
[BurstCompile]
public partial struct InterceptorMoveJob : IJobEntity
{
    public float DeltaTime;

    // ParallelWriter Ч thread-safe ECB дл€ додаванн€ компонент≥в з паралельних тред≥в
    public EntityCommandBuffer.ParallelWriter Ecb;

    // chunkIndexInQuery Ч ун≥кальний ≥ндекс дл€ ParallelWriter (потр≥бен дл€ thread safety)
    void Execute(
        [ChunkIndexInQuery] int chunkIndex,
        Entity entity,
        ref LocalTransform transform,
        ref InterceptorMovement movement,
        ref InterceptorTarget target,
        in InterceptorState interceptorState,
        in SwarmConfig config)
    {
        // ѕропускаЇмо незапущен≥
        if (!interceptorState.IsLaunched) return;

        float3 pos = transform.Position;

        // --- ¬ектор до ц≥л≥ (т≥льки XZ) ---
        float dx = target.TargetPosition.x - pos.x;
        float dz = target.TargetPosition.z - pos.z;
        float distToTarget = math.sqrt(dx * dx + dz * dz);

        float stepDist = movement.CurrentSpeed * DeltaTime;

        // --- ѕерев≥рка дос€гненн€ ц≥л≥ ---
        if (distToTarget <= math.max(stepDist, 0.05f))
        {
            // —тавимо точно в ц≥ль
            pos.x = target.TargetPosition.x;
            pos.z = target.TargetPosition.z;
            transform.Position = pos;

            // —игнал AssignTargetSystem через ECB (thread-safe)
            Ecb.AddComponent<NeedsNewTarget>(chunkIndex, entity);
            return;
        }

        // --- ƒетекц≥€ хибноњ орб≥ти ---
        bool alreadyClosedIn = distToTarget < target.DistAtAssignment * 0.5f;
        bool movingAway = distToTarget > target.PrevDistToTarget;
        bool nearEnough = distToTarget < config.CircleRadius;

        if (alreadyClosedIn && movingAway && nearEnough)
        {
            Ecb.AddComponent<NeedsNewTarget>(chunkIndex, entity);
            return;
        }

        target.PrevDistToTarget = distToTarget;

        // --- Ѕажаний кут руху ---
        float desiredAngle = math.degrees(math.atan2(dx, dz));

        // --- ѕлавний поворот ---
        float angleDelta = DeltaAngle(movement.CurrentAngle, desiredAngle);
        float maxTurn = movement.TurnSpeed * DeltaTime;
        movement.CurrentAngle += math.clamp(angleDelta, -maxTurn, maxTurn);

        float alignFactor = 1f - math.abs(angleDelta) / 180f;

        // --- ѕрискоренн€ / гальмуванн€ ---
        float spd = movement.CurrentSpeed;
        float brakingDist = (spd * spd) / (2f * movement.Deceleration);

        float targetSpeed;
        if (distToTarget <= brakingDist)
        {
            targetSpeed = movement.MaxSpeed * (distToTarget / math.max(brakingDist, 0.01f));
            movement.CurrentSpeed = MoveTowards(spd, targetSpeed, movement.Deceleration * DeltaTime);
        }
        else
        {
            targetSpeed = movement.MaxSpeed * math.saturate(alignFactor);
            movement.CurrentSpeed = MoveTowards(spd, targetSpeed, movement.Acceleration * DeltaTime);
        }

        // --- ѕерем≥щенн€ ---
        float radAngle = math.radians(movement.CurrentAngle);
        float moveDirX = math.sin(radAngle);
        float moveDirZ = math.cos(radAngle);

        float mv = movement.CurrentSpeed * DeltaTime;
        pos.x += moveDirX * mv;
        pos.z += moveDirZ * mv;
        transform.Position = pos;

        // --- ѕоворот Entity у б≥к руху ---
        if (movement.CurrentSpeed > 0.01f)
        {
            float3 forward = new float3(moveDirX, 0f, moveDirZ);
            quaternion currentRot = transform.Rotation;
            quaternion targetRot = quaternion.LookRotationSafe(forward, math.up());
            // ѕлавний поворот через slerp з обмеженн€м кута
            transform.Rotation = RotateTowards(currentRot, targetRot, math.radians(maxTurn));
        }
    }

    // ---------------------------------------------------------------------------
    // ”тил≥ти Ч аналоги Mathf метод≥в дл€ Burst (math namespace)
    // ---------------------------------------------------------------------------

    /// јналог Mathf.DeltaAngle Ч р≥зниц€ м≥ж кутами в д≥апазон≥ [-180, 180]
    [BurstCompile]
    static float DeltaAngle(float current, float target)
    {
        float delta = (target - current) % 360f;
        if (delta > 180f) delta -= 360f;
        if (delta < -180f) delta += 360f;
        return delta;
    }

    /// јналог Mathf.MoveTowards дл€ float
    [BurstCompile]
    static float MoveTowards(float current, float target, float maxDelta)
    {
        float diff = target - current;
        if (math.abs(diff) <= maxDelta) return target;
        return current + math.sign(diff) * maxDelta;
    }

    /// јналог Quaternion.RotateTowards дл€ quaternion
    [BurstCompile]
    static quaternion RotateTowards(quaternion from, quaternion to, float maxRadians)
    {
        float angle = Angle(from, to);
        if (angle < 0.0001f) return to;
        float t = math.min(1f, maxRadians / angle);
        return math.slerp(from, to, t);
    }

    ///  ут м≥ж двома кватерн≥онами в рад≥анах
    [BurstCompile]
    static float Angle(quaternion a, quaternion b)
    {
        float dot = math.abs(math.dot(a, b));
        dot = math.clamp(dot, 0f, 1f);
        return 2f * math.acos(dot);
    }
}