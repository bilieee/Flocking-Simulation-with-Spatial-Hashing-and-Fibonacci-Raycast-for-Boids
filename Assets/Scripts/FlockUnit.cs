using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class FlockUnit : MonoBehaviour
{
    [Tooltip("Sudut pandang TOTAL ikan dalam derajat. 270 berarti melihat ke segala arah kecuali kerucut buta 90 derajat di belakang")]
    [Range(0, 360)]
    [SerializeField] private float FOVAngle;
    [SerializeField] private float smoothDamp;
    [SerializeField] private LayerMask obstacleMask;
    [SerializeField] private Vector3[] directionsToCheckWhenAvoidingObstacles;

    private List<FlockUnit> cohesionNeighbours = new List<FlockUnit>();
    private List<FlockUnit> avoidanceNeighbours = new List<FlockUnit>();
    private List<FlockUnit> aligementNeighbours = new List<FlockUnit>();
    private static readonly List<FlockUnit>[] queryBuckets = new List<FlockUnit>[27];
    private Flock assignedFlock;
    private Vector3 currentVelocity;
    private Vector3 currentObstacleAvoidanceVector;
    private float speed;
    private float cachedCohesionDistSqr;
    private float cachedAvoidanceDistSqr;
    private float cachedAligementDistSqr;
    private float cachedCosHalfFov;
    private bool drawThisFrame;
    private bool wasCollidingObstacle;
    private bool wasCollidingWall;
    private static readonly Collider[] collisionBuffer = new Collider[16];

    public Transform myTransform { get; set; }
    public Vector3 cachedPosition;
    public Vector3 cachedForward;
    public LayerMask ObstacleMask { get { return obstacleMask; } }

    private void Awake()
    {
        myTransform = transform;
        cachedPosition = myTransform.position;
        cachedForward = myTransform.forward;
    }

    public void RefreshTransformCache()
    {
        cachedPosition = myTransform.position;
        cachedForward = myTransform.forward;
    }

    public void AssignFlock(Flock flock)
    {
        assignedFlock = flock;
    }

    public void InitializeSpeed(float speed)
    {
        this.speed = speed;
    }

    public void MoveUnit()
    {
#if UNITY_EDITOR
        // sinar hanya digambar untuk ikan yang sedang dipilih di Editor
        drawThisFrame = assignedFlock.drawRays && UnityEditor.Selection.activeGameObject == gameObject;
#endif
        cachedCohesionDistSqr = assignedFlock.cohesionDistance * assignedFlock.cohesionDistance;
        cachedAvoidanceDistSqr = assignedFlock.avoidanceDistance * assignedFlock.avoidanceDistance;
        cachedAligementDistSqr = assignedFlock.aligementDistance * assignedFlock.aligementDistance;
        cachedCosHalfFov = Mathf.Cos(Mathf.Clamp(FOVAngle * 0.5f, 0f, 180f) * Mathf.Deg2Rad);

        FindNeighbours();
        CalculateSpeed();

        var cohesionVector = CalculateCohesionVector() * assignedFlock.cohesionWeight;
        var avoidanceVector = CalculateAvoidanceVector() * assignedFlock.avoidanceWeight;
        var aligementVector = CalculateAligementVector() * assignedFlock.aligementWeight;
        var boundsVector = CalculateBoundsVector() * assignedFlock.boundsWeight;
        var obstacleVector = CalculateObstacleVector() * assignedFlock.obstacleWeight;
        var goalVector = CalculateGoalVector() * assignedFlock.goalWeight;

        var moveVector = cohesionVector + avoidanceVector + aligementVector + boundsVector + obstacleVector + goalVector;
        moveVector = Vector3.SmoothDamp(cachedForward, moveVector, ref currentVelocity, smoothDamp);
        moveVector = moveVector.normalized * speed;
        if (moveVector == Vector3.zero)
            moveVector = cachedForward;

        myTransform.forward = moveVector;
        myTransform.position = cachedPosition + moveVector * Time.deltaTime;
        CheckCollision();
    }

    // ------------------------------------------------------------------
    // Pencarian tetangga
    // ------------------------------------------------------------------

    private void FindNeighbours()
    {
        cohesionNeighbours.Clear();
        avoidanceNeighbours.Clear();
        aligementNeighbours.Clear();

        if (assignedFlock.neighbourSearchMode == NeighbourSearchMode.SpatialHash)
        {
            // iterasi langsung pada bucket dari 27 sel di sekitar ikan (zero-copy)
            int bucketCount = assignedFlock.Grid.QueryBuckets(cachedPosition, queryBuckets);
            for (int b = 0; b < bucketCount; b++)
            {
                List<FlockUnit> bucket = queryBuckets[b];
                for (int i = 0; i < bucket.Count; i++)
                {
                    ConsiderNeighbour(bucket[i]);
                }
            }
        }
        else
        {
            // Boids standar, memeriksa semua ikan lain (O(N^2))
            var allUnits = assignedFlock.allUnits;
            for (int i = 0; i < allUnits.Length; i++)
            {
                ConsiderNeighbour(allUnits[i]);
            }
        }
    }

    private void ConsiderNeighbour(FlockUnit currentUnit)
    {
        if (currentUnit == this)
            return;

        assignedFlock.distanceChecksThisFrame++;

        Vector3 diff = currentUnit.cachedPosition - cachedPosition;
        float currentNeighbourDistanceSqr = diff.x * diff.x + diff.y * diff.y + diff.z * diff.z;
        if (currentNeighbourDistanceSqr <= cachedCohesionDistSqr)
        {
            cohesionNeighbours.Add(currentUnit);
        }
        if (currentNeighbourDistanceSqr <= cachedAvoidanceDistSqr)
        {
            avoidanceNeighbours.Add(currentUnit);
        }
        if (currentNeighbourDistanceSqr <= cachedAligementDistSqr)
        {
            aligementNeighbours.Add(currentUnit);
        }
    }

    private void CalculateSpeed()
    {
        if (cohesionNeighbours.Count == 0)
            return;
        speed = 0;
        for (int i = 0; i < cohesionNeighbours.Count; i++)
        {
            speed += cohesionNeighbours[i].speed;
        }

        speed /= cohesionNeighbours.Count;
        speed = Mathf.Clamp(speed, assignedFlock.minSpeed, assignedFlock.maxSpeed);
    }

    // ------------------------------------------------------------------
    // Tiga aturan Boids
    // ------------------------------------------------------------------

    private Vector3 CalculateCohesionVector()
    {
        var cohesionVector = Vector3.zero;
        if (cohesionNeighbours.Count == 0)
            return Vector3.zero;
        int neighboursInFOV = 0;
        for (int i = 0; i < cohesionNeighbours.Count; i++)
        {
            Vector3 neighbourPos = cohesionNeighbours[i].cachedPosition;
            if (IsInFOV(neighbourPos))
            {
                neighboursInFOV++;
                cohesionVector += neighbourPos;
            }
        }

        // perbaikan, mencegah pembagian dengan nol
        if (neighboursInFOV == 0)
            return Vector3.zero;

        cohesionVector /= neighboursInFOV;
        cohesionVector -= cachedPosition;
        cohesionVector = cohesionVector.normalized;
        return cohesionVector;
    }

    private Vector3 CalculateAligementVector()
    {
        var aligementVector = cachedForward;
        if (aligementNeighbours.Count == 0)
            return cachedForward;
        int neighboursInFOV = 0;
        for (int i = 0; i < aligementNeighbours.Count; i++)
        {
            if (IsInFOV(aligementNeighbours[i].cachedPosition))
            {
                neighboursInFOV++;
                aligementVector += aligementNeighbours[i].cachedForward;
            }
        }

        // perbaikan, mencegah pembagian dengan nol
        if (neighboursInFOV == 0)
            return cachedForward;

        aligementVector /= neighboursInFOV;
        aligementVector = aligementVector.normalized;
        return aligementVector;
    }

    private Vector3 CalculateAvoidanceVector()
    {
        var avoidanceVector = Vector3.zero;
        // perbaikan, kode asli memeriksa aligementNeighbours di sini
        if (avoidanceNeighbours.Count == 0)
            return Vector3.zero;
        int neighboursInFOV = 0;
        for (int i = 0; i < avoidanceNeighbours.Count; i++)
        {
            Vector3 neighbourPos = avoidanceNeighbours[i].cachedPosition;
            if (IsInFOV(neighbourPos))
            {
                neighboursInFOV++;
                avoidanceVector += (cachedPosition - neighbourPos);
            }
        }

        // perbaikan, mencegah pembagian dengan nol
        if (neighboursInFOV == 0)
            return Vector3.zero;

        avoidanceVector /= neighboursInFOV;
        avoidanceVector = avoidanceVector.normalized;
        return avoidanceVector;
    }

    // Dorongan menuju titik tujuan, hanya aktif pada uji visual (Use Waypoints)
    private Vector3 CalculateGoalVector()
    {
        if (!assignedFlock.GoalActive)
            return Vector3.zero;
        return (assignedFlock.CurrentGoal - myTransform.position).normalized;
    }

    private Vector3 CalculateBoundsVector()
    {
        var offsetToCenter = assignedFlock.transform.position - myTransform.position;
        bool isNearCenter = (offsetToCenter.magnitude >= assignedFlock.boundsDistance * 0.9f);
        return isNearCenter ? offsetToCenter.normalized : Vector3.zero;
    }

    // ------------------------------------------------------------------
    // Penghindaran rintangan
    // ------------------------------------------------------------------

    // Setiap pemanggilan Physics.Raycast dihitung untuk metrik jumlah raycast per frame
    private bool Cast(Vector3 direction, out RaycastHit hit)
    {
        assignedFlock.raycastsThisFrame++;
        bool blocked = Physics.Raycast(myTransform.position, direction, out hit, assignedFlock.obstacleDistance, obstacleMask);
#if UNITY_EDITOR
        if (drawThisFrame)
        {
            Debug.DrawRay(myTransform.position, direction.normalized * assignedFlock.obstacleDistance, blocked ? Color.red : Color.green);
        }
#endif
        return blocked;
    }

    private Vector3 CalculateObstacleVector()
    {
        switch (assignedFlock.obstacleMode)
        {
            case ObstacleAvoidanceMode.FibonacciRays:
                return FibonacciAvoidance();

            case ObstacleAvoidanceMode.FibonacciRaysWithHashFilter:
                // ikan yang tidak berada di sel dekat rintangan tidak menembakkan sinar sama sekali
                if (!assignedFlock.IsNearObstacle(myTransform.position))
                {
                    currentObstacleAvoidanceVector = Vector3.zero;
                    return Vector3.zero;
                }
                return FibonacciAvoidance();

            default:
                return StraightRayAvoidance();
        }
    }

    // Raycast Fibonacci
    // Semua sinar ditembakkan (sinar pertama lurus ke depan, sisanya titik lattice Fibonacci).
    // Penghindaran aktif bila ada sinar terhalang di dalam kerucut sempit dari arah depan.
    // Arah menghindar adalah rata-rata berbobot dari semua arah bebas, arah yang lebih dekat
    // ke depan diberi bobot lebih besar. Bila semua sinar terhalang, dipilih arah dengan jarak terjauh.
    private Vector3 FibonacciAvoidance()
    {
        var directions = assignedFlock.FibonacciDirections;
        if (directions == null || directions.Length == 0)
            return Vector3.zero;

        float triggerCos = assignedFlock.FibonacciTriggerCos;
        bool triggered = false;
        bool hasFree = false;
        Vector3 freeSum = Vector3.zero;
        Vector3 bestBlocked = Vector3.zero;
        float bestBlockedDistance = -1f;

        for (int i = 0; i < directions.Length; i++)
        {
            Vector3 worldDirection = myTransform.TransformDirection(directions[i]);
            RaycastHit hit;
            bool blocked = Cast(worldDirection, out hit);

            if (blocked)
            {
                if (directions[i].z >= triggerCos)
                    triggered = true;

                if (hit.distance > bestBlockedDistance)
                {
                    bestBlockedDistance = hit.distance;
                    bestBlocked = worldDirection;
                }
            }
            else
            {
                hasFree = true;
                freeSum += worldDirection * (1f + directions[i].z);
            }
        }

        if (!triggered)
            return Vector3.zero;

        if (hasFree && freeSum.sqrMagnitude > 0.0001f)
            return freeSum.normalized;

        return bestBlocked.normalized;
    }

    // Penghindaran rintangan asli, satu sinar lurus lalu arah cadangan dari array di Inspector
    private Vector3 StraightRayAvoidance()
    {
        var obstacleVector = Vector3.zero;
        RaycastHit hit;
        if (Cast(myTransform.forward, out hit))
        {
            obstacleVector = FindBestDirectionToAvoidObstacle();
        }
        else
        {
            currentObstacleAvoidanceVector = Vector3.zero;
        }
        return obstacleVector;
    }

    private Vector3 FindBestDirectionToAvoidObstacle()
    {
        if (currentObstacleAvoidanceVector != Vector3.zero)
        {
            RaycastHit hit;
            if (!Cast(myTransform.forward, out hit))
            {
                return currentObstacleAvoidanceVector;
            }
        }
        float maxDistance = int.MinValue;
        var selectedDirection = Vector3.zero;
        for (int i = 0; i < directionsToCheckWhenAvoidingObstacles.Length; i++)
        {
            RaycastHit hit;
            var currentDirection = myTransform.TransformDirection(directionsToCheckWhenAvoidingObstacles[i].normalized);
            if (Cast(currentDirection, out hit))
            {
                float currentDistance = (hit.point - myTransform.position).sqrMagnitude;
                if (currentDistance > maxDistance)
                {
                    maxDistance = currentDistance;
                    selectedDirection = currentDirection;
                }
            }
            else
            {
                selectedDirection = currentDirection;
                currentObstacleAvoidanceVector = currentDirection.normalized;
                return selectedDirection.normalized;
            }
        }
        return selectedDirection.normalized;
    }

    // Versi dot product, hasilnya sama dengan Vector3.Angle(forward, arah) <= setengah FOVAngle
    // FOVAngle adalah sudut pandang total (0 sampai 360), jadi setengahnya dipakai sebagai batas sudut dari arah depan
    private bool IsInFOV(Vector3 position)
    {
        Vector3 toTarget = position - cachedPosition;
        float distSqr = toTarget.x * toTarget.x + toTarget.y * toTarget.y + toTarget.z * toTarget.z;
        if (distSqr < 0.00000001f)
            return true;
        float dot = cachedForward.x * toTarget.x + cachedForward.y * toTarget.y + cachedForward.z * toTarget.z;
        return dot >= cachedCosHalfFov * Mathf.Sqrt(distSqr);
    }

    // Menghitung kejadian tabrakan, yaitu saat ikan mulai bersentuhan dengan collider (bukan tiap frame bersentuhan)
    // Hanya ikan di sel dekat rintangan yang diperiksa, karena ikan di tempat lain pasti tidak bersentuhan
    private void CheckCollision()
    {
        if (!assignedFlock.CollisionCountingActive)
        {
            wasCollidingObstacle = false;
            wasCollidingWall = false;
            return;
        }

        Vector3 p = myTransform.position;
        bool hitObstacle = false;
        bool hitWall = false;

        if (assignedFlock.IsNearObstacle(p))
        {
            int count = Physics.OverlapSphereNonAlloc(p, assignedFlock.collisionRadius, collisionBuffer, obstacleMask);
            for (int i = 0; i < count; i++)
            {
                if (assignedFlock.IsObstacleCollider(collisionBuffer[i]))
                    hitObstacle = true;
                else
                    hitWall = true;
            }
        }

        if (hitObstacle && !wasCollidingObstacle)
            assignedFlock.obstacleCollisions++;
        if (hitWall && !wasCollidingWall)
            assignedFlock.wallCollisions++;

        wasCollidingObstacle = hitObstacle;
        wasCollidingWall = hitWall;
    }
}