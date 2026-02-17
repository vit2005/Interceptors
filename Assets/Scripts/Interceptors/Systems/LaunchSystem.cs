using Unity.Entities;
using Unity.Burst;
using Unity.Collections;

[BurstCompile]
public partial struct LaunchSystem : ISystem
{
    private int _nextToLaunch;
    private double _nextLaunchTime;
    private float _launchDelay;
    private bool _sequenceActive;

    [BurstCompile]
    public void OnCreate(ref SystemState state)
    {
        _nextToLaunch = 0;
        _nextLaunchTime = 0.0;
        _launchDelay = 0.3f;
        _sequenceActive = false;

        state.RequireForUpdate<InterceptorState>();
    }

    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        // --- Перевіряємо чи є новий LaunchConfig-сигнал ---
        if (!_sequenceActive)
        {
            foreach (var (cfg, entity) in
                     SystemAPI.Query<RefRW<LaunchConfig>>()
                              .WithEntityAccess())
            {
                if (!cfg.ValueRO.IsActivated) continue;

                _launchDelay = cfg.ValueRO.Delay;
                _nextLaunchTime = SystemAPI.Time.ElapsedTime;
                _sequenceActive = true;

                // Гасимо флаг щоб не активуватись повторно
                cfg.ValueRW.IsActivated = false;
                break;
            }
        }

        if (!_sequenceActive) return;

        double currentTime = SystemAPI.Time.ElapsedTime;
        if (currentTime < _nextLaunchTime) return;

        var ecb = new EntityCommandBuffer(Allocator.Temp);

        int launched = 0;
        foreach (var (interceptorState, entity) in
                 SystemAPI.Query<RefRW<InterceptorState>>()
                          .WithAll<InterceptorTag>()
                          .WithEntityAccess())
        {
            if (interceptorState.ValueRO.IsLaunched) continue;

            if (launched == 0)
            {
                interceptorState.ValueRW.IsLaunched = true;
                ecb.AddComponent<NeedsNewTarget>(entity);
                _nextLaunchTime = currentTime + _launchDelay;
                launched++;
            }
            else
            {
                break;
            }
        }

        ecb.Playback(state.EntityManager);
        ecb.Dispose();

        if (launched == 0)
            _sequenceActive = false;
    }

    [BurstCompile]
    public void OnDestroy(ref SystemState state) { }
}