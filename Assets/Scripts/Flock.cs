using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public enum NeighbourSearchMode
{
    BruteForce,   // Boids standar, O(N^2)
    SpatialHash   // Boids dengan spatial hashing
}

public enum ObstacleAvoidanceMode
{
    StraightRay,                  // satu sinar lurus, lalu arah cadangan dari array (kode asli)
    FibonacciRays,                // semua ikan menembakkan semua sinar Fibonacci
    FibonacciRaysWithHashFilter   // hanya ikan pada sel di dekat rintangan yang menembakkan sinar
}

public class Flock : MonoBehaviour
{
    [Header("Spawn Setup")]
    [SerializeField] private FlockUnit flockUnitPrefab;
    [SerializeField] private int flockSize;
    // jumlah ikan yang akan dimunculkan, diubah dari menu lalu diterapkan lewat Restart()
    public int FlockSize { get { return flockSize; } set { flockSize = Mathf.Max(1, value); } }
    [SerializeField] private Vector3 spawnBounds;

    [Header("Speed Setup")]
    [Range(0, 10)]
    [SerializeField] private float _minSpeed;
    public float minSpeed { get { return _minSpeed; } set { _minSpeed = value; } }
    [Range(0, 10)]
    [SerializeField] private float _maxSpeed;
    public float maxSpeed { get { return _maxSpeed; } set { _maxSpeed = value; } }


    [Header("Detection Distances")]

    [Range(0, 10)]
    [SerializeField] private float _cohesionDistance;
    public float cohesionDistance { get { return _cohesionDistance; } set { _cohesionDistance = value; } }

    [Range(0, 10)]
    [SerializeField] private float _avoidanceDistance;
    public float avoidanceDistance { get { return _avoidanceDistance; } set { _avoidanceDistance = value; } }

    [Range(0, 10)]
    [SerializeField] private float _aligementDistance;
    public float aligementDistance { get { return _aligementDistance; } set { _aligementDistance = value; } }

    [Range(0, 10)]
    [SerializeField] private float _obstacleDistance;
    public float obstacleDistance { get { return _obstacleDistance; } set { _obstacleDistance = value; } }

    [Range(0, 100)]
    [SerializeField] private float _boundsDistance;
    public float boundsDistance { get { return _boundsDistance; } set { _boundsDistance = value; } }


    [Header("Behaviour Weights")]

    [Range(0, 10)]
    [SerializeField] private float _cohesionWeight;
    public float cohesionWeight { get { return _cohesionWeight; } set { _cohesionWeight = value; } }

    [Range(0, 10)]
    [SerializeField] private float _avoidanceWeight;
    public float avoidanceWeight { get { return _avoidanceWeight; } set { _avoidanceWeight = value; } }

    [Range(0, 10)]
    [SerializeField] private float _aligementWeight;
    public float aligementWeight { get { return _aligementWeight; } set { _aligementWeight = value; } }

    [Range(0, 10)]
    [SerializeField] private float _boundsWeight;
    public float boundsWeight { get { return _boundsWeight; } set { _boundsWeight = value; } }

    [Range(0, 100)]
    [SerializeField] private float _obstacleWeight;
    public float obstacleWeight { get { return _obstacleWeight; } set { _obstacleWeight = value; } }


    [Header("Experiment Mode")]
    public NeighbourSearchMode neighbourSearchMode = NeighbourSearchMode.BruteForce;
    public ObstacleAvoidanceMode obstacleMode = ObstacleAvoidanceMode.StraightRay;
    [Tooltip("Bila aktif, posisi awal, arah awal, dan kecepatan awal ikan selalu sama pada setiap percobaan")]
    public bool useFixedSeed = true;
    public int randomSeed = 12345;

    [Header("Goal Travel (uji visual titik A ke titik B)")]
    [Tooltip("Aktifkan agar kawanan berenang melewati titik-titik di bawah secara berurutan. Nonaktif = perilaku biasa tanpa tujuan")]
    public bool useWaypoints = false;
    [Tooltip("Titik tujuan, urut dari titik A, titik B, dan seterusnya. Letakkan di dalam jarak Bounds Distance dari objek Flock")]
    public Transform[] waypoints;
    [Tooltip("Titik berikutnya dipilih bila pusat kawanan sudah lebih dekat dari jarak ini ke titik tujuan")]
    public float waypointReachDistance = 6f;
    [Tooltip("Kekuatan dorongan menuju titik tujuan, dibandingkan dengan bobot perilaku lainnya")]
    [Range(0, 10)]
    public float goalWeight = 1.5f;
    [Tooltip("Setelah titik terakhir kawanan kembali ke titik pertama dan seterusnya")]
    public bool loopWaypoints = true;
    [Tooltip("Ikan muncul di sekitar titik pertama dan menghadap titik kedua")]
    public bool spawnAtFirstWaypoint = true;

    [Header("Spatial Hashing")]
    [Tooltip("Ukuran tabel hash n pada Persamaan 2.5, sebaiknya bilangan prima")]
    public int hashTableSize = 4093;

    [Header("Fibonacci Raycast")]
    [Tooltip("N pada Persamaan 2.8, jumlah titik pada bola penuh = 2N + 1")]
    [Range(1, 100)]
    public int fibonacciN = 20;
    [Tooltip("Sudut setengah kerucut dari arah depan ikan, dalam derajat")]
    [Range(10, 180)]
    public float fibonacciConeAngle = 120f;
    [Tooltip("Penghindaran aktif bila ada sinar terhalang dalam kerucut sempit ini dari arah depan, dalam derajat")]
    [Range(5, 90)]
    public float fibonacciTriggerAngle = 30f;

    [Header("Collision Counter")]
    [Tooltip("Hitung tabrakan ikan dengan rintangan. Matikan saat mengukur FPS karena menambah beban fisika")]
    public bool countCollisions = false;
    [Tooltip("Jari-jari tubuh ikan untuk mendeteksi sentuhan dengan collider rintangan")]
    public float collisionRadius = 0.3f;
    [Tooltip("Waktu awal yang tidak dihitung, karena ikan baru muncul dan bisa saja tumpang tindih dengan rintangan")]
    public float collisionWarmupSeconds = 5f;
    [Tooltip("Collider di bawah objek-objek ini dihitung sebagai rintangan. Collider lain di layer Obstacle (dinding, lantai, atap) dihitung terpisah. Kosongkan bila semuanya dianggap rintangan")]
    public Transform[] obstacleRoots;

    [Header("Debug")]
    public bool showHud = true;
    [Tooltip("Gambar sinar raycast ikan yang sedang dipilih di Hierarchy atau Scene view (hanya di Editor)")]
    public bool drawRays = false;
    [Tooltip("Gambar sel grid yang berisi ikan, warna hijau (sedikit ikan) sampai merah (banyak ikan)")]
    public bool drawOccupiedCells = false;
    [Tooltip("Gambar sel grid yang ditandai dekat rintangan oleh filter hash (magenta)")]
    public bool drawObstacleCells = false;
    [Tooltip("Gambar sel ikan yang dipilih (putih) dan 27 sel yang diperiksanya (kuning), hanya di Editor")]
    public bool drawSelectedFishCells = true;

    public FlockUnit[] allUnits { get; set; }
    public SpatialHashGrid Grid { get; private set; }
    public Vector3[] FibonacciDirections { get; private set; }
    public float FibonacciTriggerCos { get; private set; }

    // data uji visual, hanya dihitung bila useWaypoints aktif
    public bool GoalActive { get { return useWaypoints && waypoints != null && waypoints.Length > 0; } }
    public Vector3 CurrentGoal { get; private set; }
    public Vector3 FlockCenter { get; private set; }
    // sebaran kawanan = rata-rata jarak ikan ke pusat kawanan, makin kecil makin rapat
    public float FlockSpread { get; private set; }
    private int waypointIndex;

    // jumlah raycast pada frame ini (metrik 2.6.3)
    [NonSerialized] public int raycastsThisFrame;

    // jumlah pemeriksaan jarak antar-ikan pada frame ini, bagian yang dikurangi oleh spatial hashing
    [NonSerialized] public int distanceChecksThisFrame;

    // metrik tabrakan (Persamaan 2.14), N_tabrak dan T dihitung sejak masa pemanasan selesai
    [NonSerialized] public int obstacleCollisions;
    [NonSerialized] public int wallCollisions;
    private float simTime;
    private float collisionElapsed;

    public bool CollisionCountingActive
    {
        get { return countCollisions && simTime >= collisionWarmupSeconds; }
    }

    // CR = N_tabrak / (N_agen * T), satuan tabrakan per ikan per detik
    public float CollisionRate
    {
        get
        {
            if (allUnits == null || allUnits.Length == 0 || collisionElapsed <= 0f) return 0f;
            return obstacleCollisions / (allUnits.Length * collisionElapsed);
        }
    }

    [ContextMenu("Reset Collision Counter")]
    public void ResetCollisionCounter()
    {
        obstacleCollisions = 0;
        wallCollisions = 0;
        collisionElapsed = 0f;
        simTime = 0f;
    }

    // true bila collider termasuk rintangan (bukan dinding atau lantai)
    public bool IsObstacleCollider(Collider c)
    {
        if (obstacleRoots == null || obstacleRoots.Length == 0)
            return true;
        for (int i = 0; i < obstacleRoots.Length; i++)
        {
            if (obstacleRoots[i] != null && c.transform.IsChildOf(obstacleRoots[i]))
                return true;
        }
        return false;
    }

    private bool[] nearObstacle;
    private readonly List<Vector3Int> nearObstacleCellList = new List<Vector3Int>();
    private readonly Dictionary<Vector3Int, int> cellCounts = new Dictionary<Vector3Int, int>();
    private float smoothDelta;

    private void Start()
    {
        GenerateUnits();
        RebuildGrid();
    }

    // Membangun ulang sinar Fibonacci, grid, dan penandaan sel rintangan dari nilai Inspector saat ini
    // Bisa dipanggil saat Play lewat klik kanan judul komponen Flock lalu pilih Rebuild Grid
    [ContextMenu("Rebuild Grid")]
    private void RebuildGrid()
    {
        if (!Application.isPlaying || allUnits == null)
            return;

        BuildFibonacciDirections();

        float cellSize = Mathf.Max(0.1f, Mathf.Max(cohesionDistance, Mathf.Max(avoidanceDistance, aligementDistance)));
        Grid = new SpatialHashGrid(hashTableSize, cellSize);
        nearObstacleCellList.Clear();
        BuildObstacleCells();
    }

    // Menghapus seluruh ikan, mengatur ulang penghitung, lalu memunculkan ikan baru
    // dari nilai pengaturan saat ini. Dipakai oleh menu pengaturan pada aplikasi hasil build.
    public void Restart()
    {
        if (allUnits != null)
        {
            for (int i = 0; i < allUnits.Length; i++)
            {
                if (allUnits[i] != null) Destroy(allUnits[i].gameObject);
            }
        }
        allUnits = null;
        ResetCollisionCounter();
        GenerateUnits();
        RebuildGrid();
    }

    private void Update()
    {
        raycastsThisFrame = 0;
        distanceChecksThisFrame = 0;

        simTime += Time.deltaTime;
        if (CollisionCountingActive)
        {
            collisionElapsed += Time.deltaTime;
        }

        // Cache posisi & arah hadap sekali per frame agar tidak memanggil native Transform getter berulang di inner loop
        for (int i = 0; i < allUnits.Length; i++)
        {
            allUnits[i].RefreshTransformCache();
        }

        if (neighbourSearchMode == NeighbourSearchMode.SpatialHash)
        {
            Grid.Rebuild(allUnits);
        }

        if (GoalActive)
        {
            UpdateGoal();
        }

        for (int i = 0; i < allUnits.Length; i++)
        {
            allUnits[i].MoveUnit();
        }
    }

    // Menghitung pusat dan sebaran kawanan, lalu berpindah ke titik berikutnya bila titik tujuan sudah dicapai
    private void UpdateGoal()
    {
        Vector3 sum = Vector3.zero;
        for (int i = 0; i < allUnits.Length; i++)
        {
            sum += allUnits[i].myTransform.position;
        }
        FlockCenter = sum / allUnits.Length;

        float spread = 0f;
        for (int i = 0; i < allUnits.Length; i++)
        {
            spread += Vector3.Distance(allUnits[i].myTransform.position, FlockCenter);
        }
        FlockSpread = spread / allUnits.Length;

        waypointIndex = Mathf.Clamp(waypointIndex, 0, waypoints.Length - 1);
        if (waypoints[waypointIndex] == null)
            return;

        if (Vector3.Distance(FlockCenter, waypoints[waypointIndex].position) < waypointReachDistance)
        {
            if (waypointIndex < waypoints.Length - 1)
                waypointIndex++;
            else if (loopWaypoints)
                waypointIndex = 0;
        }
        CurrentGoal = waypoints[waypointIndex].position;
    }

    private void GenerateUnits()
    {
        if (useFixedSeed)
        {
            UnityEngine.Random.InitState(randomSeed);
        }

        Vector3 origin = transform.position;
        Quaternion baseRotation = Quaternion.identity;
        bool facingGoal = false;

        if (GoalActive)
        {
            waypointIndex = 0;
            if (spawnAtFirstWaypoint && waypoints[0] != null)
            {
                origin = waypoints[0].position;
                waypointIndex = waypoints.Length > 1 ? 1 : 0;
                Vector3 toGoal = waypoints[waypointIndex].position - origin;
                if (toGoal.sqrMagnitude > 0.0001f)
                {
                    baseRotation = Quaternion.LookRotation(toGoal.normalized);
                    facingGoal = true;
                }
            }
            CurrentGoal = waypoints[waypointIndex].position;
        }

        allUnits = new FlockUnit[flockSize];
        for (int i = 0; i < flockSize; i++)
        {
            var randomVector = UnityEngine.Random.insideUnitSphere;
            randomVector = new Vector3(randomVector.x * spawnBounds.x, randomVector.y * spawnBounds.y, randomVector.z * spawnBounds.z);
            var spawnPosition = origin + randomVector;
            Quaternion rotation;
            if (facingGoal)
            {
                // semua ikan menghadap titik tujuan dengan penyimpangan kecil
                rotation = baseRotation * Quaternion.Euler(0, UnityEngine.Random.Range(-15f, 15f), 0);
            }
            else
            {
                rotation = Quaternion.Euler(0, UnityEngine.Random.Range(0, 360), 0);
            }
            allUnits[i] = Instantiate(flockUnitPrefab, spawnPosition, rotation);
            allUnits[i].AssignFlock(this);
            allUnits[i].InitializeSpeed(UnityEngine.Random.Range(minSpeed, maxSpeed));
        }
    }

    // Fibonacci lattice menurut Gonzalez (2010), Persamaan 2.8 sampai 2.10
    // Sumbu kutub dijadikan arah depan ikan (sumbu z lokal)
    // Titik dibuang bila di luar kerucut, lalu diurutkan dari yang paling dekat dengan arah depan
    private void BuildFibonacciDirections()
    {
        var list = new List<KeyValuePair<float, Vector3>>();
        double phiInverse = (Math.Sqrt(5.0) - 1.0) / 2.0;
        int n = fibonacciN;

        for (int i = -n; i <= n; i++)
        {
            double lat = Math.Asin(2.0 * i / (2.0 * n + 1.0));
            double lon = 2.0 * Math.PI * i * phiInverse;

            float x = (float)(Math.Cos(lat) * Math.Cos(lon));
            float y = (float)(Math.Cos(lat) * Math.Sin(lon));
            float z = (float)Math.Sin(lat);

            float angle = Mathf.Acos(Mathf.Clamp(z, -1f, 1f)) * Mathf.Rad2Deg;
            if (angle <= fibonacciConeAngle)
            {
                list.Add(new KeyValuePair<float, Vector3>(angle, new Vector3(x, y, z)));
            }
        }

        list.Sort((a, b) => a.Key.CompareTo(b.Key));

        // Sinar lurus ke depan ditambahkan di indeks 0, karena lattice Fibonacci tidak memuat titik kutub tepat
        FibonacciDirections = new Vector3[list.Count + 1];
        FibonacciDirections[0] = Vector3.forward;
        for (int i = 0; i < list.Count; i++)
        {
            FibonacciDirections[i + 1] = list[i].Value;
        }
        FibonacciTriggerCos = Mathf.Cos(fibonacciTriggerAngle * Mathf.Deg2Rad);
    }

    // Menandai sel hash yang berada di dekat rintangan statis, dilakukan satu kali di awal
    // Sebuah sel ditandai bila ada collider rintangan dalam jarak (obstacleDistance + setengah diagonal sel)
    // dari pusat sel, sehingga ikan di dalam sel itu yang berjarak obstacleDistance dari rintangan pasti tercakup
    private void BuildObstacleCells()
    {
        float cell = Grid.CellSize;
        Vector3 center = transform.position;
        int minX = Mathf.FloorToInt((center.x - boundsDistance) / cell);
        int maxX = Mathf.FloorToInt((center.x + boundsDistance) / cell);
        int minY = Mathf.FloorToInt((center.y - boundsDistance) / cell);
        int maxY = Mathf.FloorToInt((center.y + boundsDistance) / cell);
        int minZ = Mathf.FloorToInt((center.z - boundsDistance) / cell);
        int maxZ = Mathf.FloorToInt((center.z + boundsDistance) / cell);

        long total = (long)(maxX - minX + 1) * (maxY - minY + 1) * (maxZ - minZ + 1);
        if (total > 2000000L)
        {
            Debug.LogWarning("Jumlah sel terlalu banyak (" + total + "), penandaan sel rintangan dilewati. Semua sel dianggap dekat rintangan.");
            return;
        }

        LayerMask mask = flockUnitPrefab.ObstacleMask;
        float radius = obstacleDistance + cell * 0.87f;
        nearObstacle = new bool[Grid.TableSize];

        for (int x = minX; x <= maxX; x++)
        {
            for (int y = minY; y <= maxY; y++)
            {
                for (int z = minZ; z <= maxZ; z++)
                {
                    Vector3 cellCenter = new Vector3((x + 0.5f) * cell, (y + 0.5f) * cell, (z + 0.5f) * cell);
                    if (Physics.CheckSphere(cellCenter, radius, mask))
                    {
                        nearObstacle[Grid.Hash(x, y, z)] = true;
                        nearObstacleCellList.Add(new Vector3Int(x, y, z));
                    }
                }
            }
        }
    }

    public bool IsNearObstacle(Vector3 position)
    {
        if (nearObstacle == null) return true;
        return nearObstacle[Grid.Hash(Grid.GetCell(position))];
    }

    private static Vector3 CellCenter(Vector3Int c, float cell)
    {
        return new Vector3((c.x + 0.5f) * cell, (c.y + 0.5f) * cell, (c.z + 0.5f) * cell);
    }

    // Menggambar sel grid spatial hashing (terlihat di Scene view, atau di Game view bila Gizmos menyala)
    private void OnDrawGizmos()
    {
        if (useWaypoints && waypoints != null)
        {
            for (int i = 0; i < waypoints.Length; i++)
            {
                if (waypoints[i] == null) continue;
                Gizmos.color = Color.cyan;
                Gizmos.DrawWireSphere(waypoints[i].position, waypointReachDistance);
                if (i > 0 && waypoints[i - 1] != null)
                    Gizmos.DrawLine(waypoints[i - 1].position, waypoints[i].position);
            }
        }

        if (!Application.isPlaying || Grid == null || allUnits == null)
            return;

        float cell = Grid.CellSize;
        Vector3 size = Vector3.one * cell;

        if (drawObstacleCells)
        {
            Gizmos.color = new Color(1f, 0f, 1f, 0.5f);
            for (int i = 0; i < nearObstacleCellList.Count; i++)
            {
                Gizmos.DrawWireCube(CellCenter(nearObstacleCellList[i], cell), size);
            }
        }

        if (drawOccupiedCells)
        {
            cellCounts.Clear();
            for (int i = 0; i < allUnits.Length; i++)
            {
                Vector3Int c = Grid.GetCell(allUnits[i].myTransform.position);
                int n;
                cellCounts.TryGetValue(c, out n);
                cellCounts[c] = n + 1;
            }
            foreach (var kv in cellCounts)
            {
                Gizmos.color = Color.Lerp(Color.green, Color.red, Mathf.Clamp01(kv.Value / 20f));
                Gizmos.DrawWireCube(CellCenter(kv.Key, cell), size);
            }
        }

#if UNITY_EDITOR
        if (drawSelectedFishCells)
        {
            GameObject go = UnityEditor.Selection.activeGameObject;
            FlockUnit unit = go != null ? go.GetComponent<FlockUnit>() : null;
            if (unit != null)
            {
                Vector3Int c = Grid.GetCell(unit.myTransform.position);
                Gizmos.color = Color.yellow;
                Gizmos.DrawWireCube(CellCenter(c, cell), size * 3f);
                Gizmos.color = Color.white;
                Gizmos.DrawWireCube(CellCenter(c, cell), size);

                // bola merah = area tabrakan ikan (Collision Radius), untuk dibandingkan dengan ukuran tubuh ikan
                Gizmos.color = Color.red;
                Gizmos.DrawWireSphere(unit.myTransform.position, collisionRadius);
            }
        }
#endif
    }

    private void OnGUI()
    {
        if (!showHud || allUnits == null) return;
        smoothDelta = Mathf.Lerp(smoothDelta, Time.unscaledDeltaTime, 0.05f);
        float fps = smoothDelta > 0f ? 1f / smoothDelta : 0f;
        string collisionText = "";
        if (countCollisions)
        {
            collisionText = "\nTabrakan rintangan " + obstacleCollisions + "  dinding " + wallCollisions +
                            "\nCollision rate " + CollisionRate.ToString("F5") + " per ikan per detik" +
                            (CollisionCountingActive ? "" : "  (pemanasan)");
        }
        string goalText = "";
        if (GoalActive)
        {
            goalText = "\nTitik tujuan " + (waypointIndex + 1) + " dari " + waypoints.Length +
                       "\nSebaran kawanan " + FlockSpread.ToString("F2") + " unit (rata-rata jarak ke pusat)";
        }
        GUI.Label(new Rect(10, 10, 520, 230),
            "FPS " + fps.ToString("F1") + "  (" + (smoothDelta * 1000f).ToString("F2") + " ms)\n" +
            "Ikan " + allUnits.Length + "\n" +
            "Raycast per frame " + raycastsThisFrame + "\n" +
            "Pemeriksaan jarak per frame " + distanceChecksThisFrame + "\n" +
            "Pencarian tetangga " + neighbourSearchMode + "\n" +
            "Penghindaran rintangan " + obstacleMode + collisionText + goalText);
    }
}