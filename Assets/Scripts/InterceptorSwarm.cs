using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class InterceptorSwarm : MonoBehaviour
{
    [Header("Interceptors")]
    [Tooltip("Перетягни сюди свої літачки зі сцени")]
    public List<Transform> interceptors = new List<Transform>();

    [Header("Movement")]
    [Tooltip("Максимальна швидкість руху (units/sec)")]
    public float maxSpeed = 6f;

    [Tooltip("Прискорення (units/sec^2)")]
    public float acceleration = 4f;

    [Tooltip("Гальмування при наближенні до цілі (units/sec^2)")]
    public float deceleration = 6f;

    [Tooltip("Швидкість повороту (degrees/sec)")]
    public float turnSpeed = 120f;

    [Header("Orbit Circle")]
    [Tooltip("Позиція центру кола (world space)")]
    public Vector3 circleCenter = Vector3.zero;

    [Tooltip("Радіус кола, по якому літають перехоплювачі")]
    public float circleRadius = 5f;

    [Header("Swarm Behaviour")]
    [Tooltip("Затримка між стартом кожного наступного літачка (sec)")]
    public float launchDelay = 0.3f;

    [Tooltip("Кількість спроб знайти точку достатньо далеко від поточної позиції")]
    public int maxAttempts = 50;

    // ---------------------------------------------------------------
    // Внутрішній стан — прості масиви замість Dictionary.
    // Індекс масиву = індекс літачка у списку interceptors.
    // ---------------------------------------------------------------

    private float[] currentSpeed;
    private float[] currentAngle;
    private Vector3[] targetPosition;
    private float[] targetAngleOnCircle;
    private bool[] isLaunched;
    private float[] prevDistToTarget;
    private float[] distAtAssignment;

    private WaitForSeconds launchWait;

    private Vector3 _toTarget;
    private Vector3 _moveDir;

    // ---------------------------------------------------------------
    void Start()
    {
        int count = interceptors.Count;

        currentSpeed = new float[count];
        currentAngle = new float[count];
        targetPosition = new Vector3[count];
        targetAngleOnCircle = new float[count];
        isLaunched = new bool[count];
        prevDistToTarget = new float[count];
        distAtAssignment = new float[count];

        for (int i = 0; i < count; i++)
        {
            currentSpeed[i] = 0f;
            currentAngle[i] = 0f;
            targetAngleOnCircle[i] = 0f;
            isLaunched[i] = false;
            targetPosition[i] = interceptors[i].position;
            prevDistToTarget[i] = float.MaxValue;
            distAtAssignment[i] = float.MaxValue;
        }

        launchWait = new WaitForSeconds(launchDelay);
        StartCoroutine(LaunchSequence());
    }

    // ---------------------------------------------------------------
    void Update()
    {
        float dt = Time.deltaTime;

        for (int i = 0; i < interceptors.Count; i++)
        {
            if (!isLaunched[i]) continue;

            Transform t = interceptors[i];

            _toTarget.x = targetPosition[i].x - t.position.x;
            _toTarget.y = 0f;
            _toTarget.z = targetPosition[i].z - t.position.z;

            float distToTarget = _toTarget.magnitude;
            float stepDist = currentSpeed[i] * dt;

            if (distToTarget <= Mathf.Max(stepDist, 0.05f))
            {
                Vector3 p = t.position;
                p.x = targetPosition[i].x;
                p.z = targetPosition[i].z;
                t.position = p;

                AssignNewTarget(i);
                continue;
            }

            // Детекція "хибної орбіти"
            bool alreadyClosedIn = distToTarget < distAtAssignment[i] * 0.5f;
            bool movingAway = distToTarget > prevDistToTarget[i];
            bool nearEnough = distToTarget < circleRadius;

            if (alreadyClosedIn && movingAway && nearEnough)
            {
                AssignNewTarget(i);
                continue;
            }

            prevDistToTarget[i] = distToTarget;

            float desiredAngle = Mathf.Atan2(_toTarget.x, _toTarget.z) * Mathf.Rad2Deg;

            float angleDelta = Mathf.DeltaAngle(currentAngle[i], desiredAngle);
            float maxTurn = turnSpeed * dt;
            currentAngle[i] += Mathf.Clamp(angleDelta, -maxTurn, maxTurn);

            float alignFactor = 1f - Mathf.Abs(angleDelta) / 180f;

            float spd = currentSpeed[i];
            float brakingDist = (spd * spd) / (2f * deceleration);

            float targetSpeed;
            if (distToTarget <= brakingDist)
            {
                targetSpeed = maxSpeed * (distToTarget / Mathf.Max(brakingDist, 0.01f));
                currentSpeed[i] = Mathf.MoveTowards(spd, targetSpeed, deceleration * dt);
            }
            else
            {
                targetSpeed = maxSpeed * Mathf.Clamp01(alignFactor);
                currentSpeed[i] = Mathf.MoveTowards(spd, targetSpeed, acceleration * dt);
            }

            float radAngle = currentAngle[i] * Mathf.Deg2Rad;
            _moveDir.x = Mathf.Sin(radAngle);
            _moveDir.y = 0f;
            _moveDir.z = Mathf.Cos(radAngle);

            Vector3 pos = t.position;
            float mv = currentSpeed[i] * dt;
            pos.x += _moveDir.x * mv;
            pos.z += _moveDir.z * mv;
            t.position = pos;

            if (currentSpeed[i] > 0.01f)
            {
                Quaternion targetRot = Quaternion.LookRotation(_moveDir, Vector3.up);
                t.rotation = Quaternion.RotateTowards(t.rotation, targetRot, maxTurn);
            }
        }
    }

    // ---------------------------------------------------------------
    IEnumerator LaunchSequence()
    {
        for (int i = 0; i < interceptors.Count; i++)
        {
            AssignNewTarget(i);
            isLaunched[i] = true;
            yield return launchWait;
        }
    }

    // ---------------------------------------------------------------
    void AssignNewTarget(int idx)
    {
        float chosenAngle = 0f;
        bool found = false;

        float px = interceptors[idx].position.x;
        float pz = interceptors[idx].position.z;
        float radiusSq = circleRadius * circleRadius;

        for (int attempt = 0; attempt < maxAttempts; attempt++)
        {
            chosenAngle = Random.Range(0f, 360f);

            float rad = chosenAngle * Mathf.Deg2Rad;
            float cx = circleCenter.x + Mathf.Sin(rad) * circleRadius;
            float cz = circleCenter.z + Mathf.Cos(rad) * circleRadius;

            float dx = px - cx;
            float dz = pz - cz;
            float distSq = dx * dx + dz * dz;

            if (distSq < radiusSq) continue;

            found = true;
            break;
        }

        if (!found)
            Debug.LogWarning("InterceptorSwarm: [" + idx + "] не знайшов точку за " + maxAttempts + " спроб");

        targetAngleOnCircle[idx] = chosenAngle;

        float finalRad = chosenAngle * Mathf.Deg2Rad;
        targetPosition[idx] = new Vector3(
            circleCenter.x + Mathf.Sin(finalRad) * circleRadius,
            circleCenter.y,
            circleCenter.z + Mathf.Cos(finalRad) * circleRadius
        );

        float tdx = px - targetPosition[idx].x;
        float tdz = pz - targetPosition[idx].z;
        float dist = Mathf.Sqrt(tdx * tdx + tdz * tdz);

        distAtAssignment[idx] = dist;
        prevDistToTarget[idx] = dist;
    }

    // ---------------------------------------------------------------
    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        int segments = 64;
        float stepA = Mathf.PI * 2f / segments;
        Vector3 prev = new Vector3(circleCenter.x, circleCenter.y, circleCenter.z + circleRadius);

        for (int i = 1; i <= segments; i++)
        {
            float a = i * stepA;
            Vector3 next = new Vector3(
                circleCenter.x + Mathf.Sin(a) * circleRadius,
                circleCenter.y,
                circleCenter.z + Mathf.Cos(a) * circleRadius
            );
            Gizmos.DrawLine(prev, next);
            prev = next;
        }

        Gizmos.color = Color.yellow;
        Gizmos.DrawSphere(circleCenter, 0.15f);

        if (!Application.isPlaying || targetPosition == null) return;

        Gizmos.color = Color.green;
        for (int i = 0; i < interceptors.Count; i++)
        {
            if (interceptors[i] == null) continue;
            Gizmos.DrawSphere(targetPosition[i], 0.2f);
            Gizmos.DrawLine(interceptors[i].position, targetPosition[i]);
        }
    }
}