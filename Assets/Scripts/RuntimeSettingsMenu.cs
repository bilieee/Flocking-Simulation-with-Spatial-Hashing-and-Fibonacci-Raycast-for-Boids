using UnityEngine;

// Menu pengaturan saat aplikasi berjalan (juga pada hasil build)
// Pasang pada objek yang sama dengan Flock. Tekan tombol Toggle Key (bawaan F1) untuk membuka atau menutup
// Perubahan ditampung dulu, lalu diterapkan dengan tombol "Terapkan dan Mulai Ulang"
public class RuntimeSettingsMenu : MonoBehaviour
{
    [Tooltip("Tombol untuk membuka dan menutup menu")]
    public KeyCode toggleKey = KeyCode.F1;
    public bool startOpen = false;
    [Tooltip("Daftar jumlah ikan yang bisa dipilih lewat tombol")]
    public int[] fishCountOptions = { 500, 1000, 1500, 2000 };
    [Tooltip("Skrip kendali kamera yang dimatikan saat menu terbuka, supaya kamera tidak ikut bergerak ketika mouse dipakai")]
    public MonoBehaviour[] disableWhenOpen = new MonoBehaviour[0];

    private Flock flock;
    private ExperimentLogger logger;
    private bool recordAfterApply = true;
    private bool open;
    private Vector2 scroll;

    // nilai pengaturan yang ditampung sebelum diterapkan
    private struct Settings
    {
        public int fishCount;
        public NeighbourSearchMode neighbour;
        public ObstacleAvoidanceMode obstacle;
        public bool waypoints;
        public bool countCollisions;
        public bool showHud;
        public float minSpeed, maxSpeed;
        public float cohesionDistance, avoidanceDistance, aligementDistance, obstacleDistance;
        public float cohesionWeight, avoidanceWeight, aligementWeight, boundsWeight, obstacleWeight, goalWeight;
        public int fibonacciN;
        public float coneAngle, triggerAngle;
    }

    private Settings pending;
    private Settings defaults;

    private void Awake()
    {
        flock = GetComponent<Flock>();
        logger = GetComponent<ExperimentLogger>();
        if (flock == null)
        {
            Debug.LogError("RuntimeSettingsMenu harus dipasang pada objek yang sama dengan Flock.");
            enabled = false;
        }
    }

    private void Start()
    {
        defaults = Read();
        pending = defaults;
        open = startOpen;
    }

    private void Update()
    {
        if (Input.GetKeyDown(toggleKey))
        {
            open = !open;
            // kendali kamera dimatikan selama menu terbuka agar mouse bebas dipakai untuk menu
            for (int i = 0; i < disableWhenOpen.Length; i++)
            {
                if (disableWhenOpen[i] != null) disableWhenOpen[i].enabled = !open;
            }
        }
    }

    // LateUpdate dipakai agar tetap berlaku bila skrip kamera mengunci kursor pada Update
    private void LateUpdate()
    {
        if (open)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    private Settings Read()
    {
        Settings s = new Settings();
        s.fishCount = flock.FlockSize;
        s.neighbour = flock.neighbourSearchMode;
        s.obstacle = flock.obstacleMode;
        s.waypoints = flock.useWaypoints;
        s.countCollisions = flock.countCollisions;
        s.showHud = flock.showHud;
        s.minSpeed = flock.minSpeed;
        s.maxSpeed = flock.maxSpeed;
        s.cohesionDistance = flock.cohesionDistance;
        s.avoidanceDistance = flock.avoidanceDistance;
        s.aligementDistance = flock.aligementDistance;
        s.obstacleDistance = flock.obstacleDistance;
        s.cohesionWeight = flock.cohesionWeight;
        s.avoidanceWeight = flock.avoidanceWeight;
        s.aligementWeight = flock.aligementWeight;
        s.boundsWeight = flock.boundsWeight;
        s.obstacleWeight = flock.obstacleWeight;
        s.goalWeight = flock.goalWeight;
        s.fibonacciN = flock.fibonacciN;
        s.coneAngle = flock.fibonacciConeAngle;
        s.triggerAngle = flock.fibonacciTriggerAngle;
        return s;
    }

    private void Apply(Settings s)
    {
        flock.FlockSize = s.fishCount;
        flock.neighbourSearchMode = s.neighbour;
        flock.obstacleMode = s.obstacle;
        flock.useWaypoints = s.waypoints;
        flock.countCollisions = s.countCollisions;
        flock.showHud = s.showHud;
        flock.minSpeed = s.minSpeed;
        flock.maxSpeed = Mathf.Max(s.minSpeed, s.maxSpeed);
        flock.cohesionDistance = s.cohesionDistance;
        flock.avoidanceDistance = s.avoidanceDistance;
        flock.aligementDistance = s.aligementDistance;
        flock.obstacleDistance = s.obstacleDistance;
        flock.cohesionWeight = s.cohesionWeight;
        flock.avoidanceWeight = s.avoidanceWeight;
        flock.aligementWeight = s.aligementWeight;
        flock.boundsWeight = s.boundsWeight;
        flock.obstacleWeight = s.obstacleWeight;
        flock.goalWeight = s.goalWeight;
        flock.fibonacciN = s.fibonacciN;
        flock.fibonacciConeAngle = s.coneAngle;
        flock.fibonacciTriggerAngle = s.triggerAngle;
        flock.Restart();

        // pencatat dimulai dari awal bersama simulasi, atau dihentikan bila perekaman tidak diinginkan
        if (logger != null)
        {
            if (recordAfterApply) logger.BeginRecording();
            else logger.CancelRecording();
        }

        Debug.Log("Menu: diterapkan " + Describe(s) + "\nNilai awal: " + Describe(defaults));
    }

    private static string Describe(Settings s)
    {
        return "ikan=" + s.fishCount + ", tetangga=" + s.neighbour + ", rintangan=" + s.obstacle +
               ", waypoint=" + s.waypoints + ", tabrakan=" + s.countCollisions +
               ", speed=" + s.minSpeed + "-" + s.maxSpeed +
               ", jarak(coh,avo,ali,obs)=" + s.cohesionDistance + "," + s.avoidanceDistance + "," + s.aligementDistance + "," + s.obstacleDistance +
               ", bobot(coh,avo,ali,bounds,obs,goal)=" + s.cohesionWeight + "," + s.avoidanceWeight + "," + s.aligementWeight + "," + s.boundsWeight + "," + s.obstacleWeight + "," + s.goalWeight +
               ", fib(N,cone,trigger)=" + s.fibonacciN + "," + s.coneAngle + "," + s.triggerAngle;
    }

    private void OnGUI()
    {
        if (!open)
        {
            GUI.Label(new Rect(10, Screen.height - 28, 400, 22), "Tekan " + toggleKey + " untuk membuka pengaturan");
            return;
        }

        float width = 340f;
        Rect area = new Rect(Screen.width - width - 10, 10, width, Screen.height - 20);
        GUILayout.BeginArea(area, GUI.skin.box);
        GUILayout.Label("PENGATURAN SIMULASI  (" + toggleKey + " untuk menutup)");
        scroll = GUILayout.BeginScrollView(scroll);

        Section("Kondisi percobaan");
        GUILayout.Label("Pencarian tetangga");
        pending.neighbour = (NeighbourSearchMode)GUILayout.SelectionGrid((int)pending.neighbour,
            new string[] { "Brute Force", "Spatial Hash" }, 2);
        GUILayout.Label("Penghindaran rintangan");
        pending.obstacle = (ObstacleAvoidanceMode)GUILayout.SelectionGrid((int)pending.obstacle,
            new string[] { "Straight Ray", "Fibonacci Rays", "Fibonacci + Hash Filter" }, 1);
        GUILayout.Label("Mode perjalanan");
        pending.waypoints = GUILayout.SelectionGrid(pending.waypoints ? 1 : 0,
            new string[] { "Tanpa waypoint", "Dengan waypoint" }, 2) == 1;

        Section("Jumlah ikan: " + pending.fishCount);
        GUILayout.BeginHorizontal();
        for (int i = 0; i < fishCountOptions.Length; i++)
        {
            if (GUILayout.Button(fishCountOptions[i].ToString())) pending.fishCount = fishCountOptions[i];
        }
        GUILayout.EndHorizontal();
        pending.fishCount = Mathf.RoundToInt(GUILayout.HorizontalSlider(pending.fishCount, 10, 5000));

        Section("Pengukuran dan tampilan");
        pending.countCollisions = GUILayout.Toggle(pending.countCollisions, "Hitung tabrakan (Count Collisions)");
        pending.showHud = GUILayout.Toggle(pending.showHud, "Tampilkan HUD (FPS dan metrik)");

        Section("Kecepatan");
        pending.minSpeed = Slider("Min Speed", pending.minSpeed, 0f, 10f);
        pending.maxSpeed = Slider("Max Speed", pending.maxSpeed, 0f, 10f);

        Section("Jarak deteksi");
        pending.cohesionDistance = Slider("Cohesion", pending.cohesionDistance, 0f, 10f);
        pending.avoidanceDistance = Slider("Avoidance", pending.avoidanceDistance, 0f, 10f);
        pending.aligementDistance = Slider("Alignment", pending.aligementDistance, 0f, 10f);
        pending.obstacleDistance = Slider("Obstacle", pending.obstacleDistance, 0f, 10f);

        Section("Bobot perilaku");
        pending.cohesionWeight = Slider("Cohesion", pending.cohesionWeight, 0f, 10f);
        pending.avoidanceWeight = Slider("Avoidance", pending.avoidanceWeight, 0f, 10f);
        pending.aligementWeight = Slider("Alignment", pending.aligementWeight, 0f, 10f);
        pending.boundsWeight = Slider("Bounds", pending.boundsWeight, 0f, 10f);
        pending.obstacleWeight = Slider("Obstacle", pending.obstacleWeight, 0f, 100f);
        pending.goalWeight = Slider("Goal (waypoint)", pending.goalWeight, 0f, 10f);

        Section("Raycast Fibonacci");
        pending.fibonacciN = Mathf.RoundToInt(Slider("Fibonacci N", pending.fibonacciN, 1f, 100f));
        pending.coneAngle = Slider("Cone Angle", pending.coneAngle, 10f, 180f);
        pending.triggerAngle = Slider("Trigger Angle", pending.triggerAngle, 5f, 90f);

        if (logger != null)
        {
            Section("Pencatatan hasil");
            recordAfterApply = GUILayout.Toggle(recordAfterApply, "Rekam hasil setelah diterapkan");
            GUILayout.BeginHorizontal();
            GUILayout.Label("Pengulangan ke-" + logger.repetition, GUILayout.Width(150));
            if (GUILayout.Button("-", GUILayout.Width(30))) logger.repetition = Mathf.Max(1, logger.repetition - 1);
            if (GUILayout.Button("+", GUILayout.Width(30))) logger.repetition++;
            GUILayout.EndHorizontal();
            GUILayout.Label("Catatan");
            logger.note = GUILayout.TextField(logger.note);
            GUILayout.Label(logger.StatusText);
        }

        GUILayout.Space(8);
        if (GUILayout.Button("Terapkan dan Mulai Ulang", GUILayout.Height(32)))
        {
            Apply(pending);
        }
        if (GUILayout.Button("Kembalikan ke Nilai Awal"))
        {
            pending = defaults;
        }

        GUILayout.EndScrollView();
        GUILayout.EndArea();
    }

    private static void Section(string title)
    {
        GUILayout.Space(8);
        GUILayout.Label("<b>" + title + "</b>", RichLabel());
    }

    private static GUIStyle richLabel;
    private static GUIStyle RichLabel()
    {
        if (richLabel == null)
        {
            richLabel = new GUIStyle(GUI.skin.label);
            richLabel.richText = true;
        }
        return richLabel;
    }

    private static float Slider(string label, float value, float min, float max)
    {
        GUILayout.BeginHorizontal();
        GUILayout.Label(label, GUILayout.Width(130));
        value = GUILayout.HorizontalSlider(value, min, max, GUILayout.Width(130));
        GUILayout.Label(value.ToString("F1"), GUILayout.Width(40));
        GUILayout.EndHorizontal();
        return value;
    }
}