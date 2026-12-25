using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

// Pencatat otomatis hasil percobaan ke berkas CSV
// Pasang pada objek yang sama dengan Flock
// Setelah masa pemanasan, metrik direkam selama Duration Seconds, lalu satu baris ditulis ke CSV
// Di Unity Editor perekaman mulai otomatis saat Play (Auto Start On Play aktif)
// Pada aplikasi hasil build, perekaman dapat dimulai dari menu pengaturan (RuntimeSettingsMenu)
public class ExperimentLogger : MonoBehaviour
{
    [Header("Waktu")]
    [Tooltip("Detik awal yang tidak direkam, supaya kawanan sudah stabil")]
    public float warmupSeconds = 10f;
    [Tooltip("Lama perekaman setelah masa pemanasan")]
    public float durationSeconds = 60f;

    [Header("Keterangan Percobaan")]
    [Tooltip("Nomor pengulangan, bertambah otomatis setelah satu baris ditulis bila Auto Increment aktif")]
    public int repetition = 1;
    [Tooltip("Catatan bebas, misalnya kondisi daya laptop")]
    public string note = "charger, Best performance";

    [Header("Perekaman")]
    [Tooltip("Aktif: perekaman mulai otomatis saat Play. Nonaktif: perekaman dimulai dari menu pengaturan")]
    public bool autoStartOnPlay = true;
    [Tooltip("Nomor pengulangan bertambah satu setelah satu baris berhasil ditulis")]
    public bool autoIncrementRepetition = true;

    [Header("Keluaran")]
    public string fileName = "hasil_percobaan.csv";
    [Tooltip("Hentikan mode Play otomatis setelah selesai (hanya di Editor, untuk perekaman yang dimulai otomatis)")]
    public bool stopPlayWhenDone = true;

    private Flock flock;
    private float elapsed;
    private float recordedTime;
    private bool startedAutomatically;
    private string message = "";

    private readonly List<float> frameTimesMs = new List<float>();
    private long raycastSum;

    public bool IsRecording { get; private set; }
    public float TotalSeconds { get { return warmupSeconds + durationSeconds; } }
    public float ElapsedSeconds { get { return elapsed; } }
    public bool InWarmup { get { return elapsed < warmupSeconds; } }

    // Teks status untuk ditampilkan pada menu dan layar
    public string StatusText
    {
        get
        {
            if (IsRecording)
            {
                return "Merekam pengulangan " + repetition + ": " + (InWarmup ? "pemanasan " : "pengamatan ") +
                       Mathf.Min(elapsed, TotalSeconds).ToString("F0") + " dari " + TotalSeconds.ToString("F0") + " detik";
            }
            return message;
        }
    }

    private void Awake()
    {
        flock = GetComponent<Flock>();
        if (flock == null)
        {
            Debug.LogError("ExperimentLogger harus dipasang pada objek yang sama dengan Flock.");
            enabled = false;
            return;
        }
        if (autoStartOnPlay)
        {
            BeginRecording();
            startedAutomatically = true;
        }
    }

    // Memulai perekaman dari awal. Dipanggil dari menu setelah simulasi dimulai ulang
    public void BeginRecording()
    {
        frameTimesMs.Clear();
        raycastSum = 0;
        elapsed = 0f;
        recordedTime = 0f;
        startedAutomatically = false;
        message = "";
        IsRecording = true;
    }

    // Membatalkan perekaman yang sedang berjalan tanpa menulis data
    public void CancelRecording()
    {
        IsRecording = false;
        message = "";
    }

    // LateUpdate dipakai agar penghitung raycast frame ini sudah terisi penuh oleh Flock
    private void LateUpdate()
    {
        if (!IsRecording) return;

        float dt = Time.unscaledDeltaTime;
        elapsed += dt;
        if (elapsed < warmupSeconds) return;

        frameTimesMs.Add(dt * 1000f);
        raycastSum += flock.raycastsThisFrame;
        recordedTime += dt;

        if (recordedTime >= durationSeconds)
        {
            IsRecording = false;
            string path = WriteResult();
            if (path != null)
            {
                message = "Pengulangan " + repetition + " selesai, tersimpan di " + path;
                if (autoIncrementRepetition) repetition++;
            }
#if UNITY_EDITOR
            if (stopPlayWhenDone && startedAutomatically) UnityEditor.EditorApplication.isPlaying = false;
#endif
        }
    }

    private string WriteResult()
    {
        int frames = frameTimesMs.Count;
        if (frames == 0) return null;

        // Persamaan 2.13, rata-rata FPS = jumlah frame / lama pengamatan
        double meanFps = frames / (double)recordedTime;

        // Rata-rata waktu frame dalam milidetik
        double meanFrameMs = 0;
        for (int i = 0; i < frames; i++) meanFrameMs += frameTimesMs[i];
        meanFrameMs /= frames;

        // FPS pada 5% frame terburuk = 1000 / rata-rata waktu 5% frame terlama
        List<float> sorted = new List<float>(frameTimesMs);
        sorted.Sort();
        int worstCount = Mathf.Max(1, Mathf.CeilToInt(frames * 0.05f));
        double worstSum = 0;
        for (int i = frames - worstCount; i < frames; i++) worstSum += sorted[i];
        double fps5Worst = 1000.0 / (worstSum / worstCount);

        // Persamaan 2.15, rata-rata jumlah raycast per frame
        double meanRaycasts = raycastSum / (double)frames;

        int fishCount = flock.allUnits != null ? flock.allUnits.Length : 0;
        string collisionObstacle = flock.countCollisions ? flock.obstacleCollisions.ToString() : "";
        string collisionRate = flock.countCollisions ? F(flock.CollisionRate, 6) : "";

        // Pada build, Application.dataPath adalah folder NamaAplikasi_Data, sehingga folder Results berada di samping berkas aplikasi
        string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Results"));
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, fileName);

        bool newFile = !File.Exists(path);
        using (StreamWriter w = new StreamWriter(path, true, new UTF8Encoding(false)))
        {
            if (newFile)
            {
                w.WriteLine("waktu,pengulangan,jumlah_ikan,pencarian_tetangga,penghindaran_rintangan,mode_perjalanan,seed,pemanasan_s,durasi_s,jumlah_frame,fps_rata_rata,waktu_frame_rata_ms,fps_5persen_terburuk,raycast_per_frame,tabrakan_rintangan,collision_rate,catatan");
            }
            w.WriteLine(string.Join(",", new string[]
            {
                System.DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                repetition.ToString(),
                fishCount.ToString(),
                flock.neighbourSearchMode.ToString(),
                flock.obstacleMode.ToString(),
                flock.GoalActive ? "dengan_waypoint" : "tanpa_waypoint",
                flock.useFixedSeed ? flock.randomSeed.ToString() : "acak",
                F(warmupSeconds, 1),
                F(recordedTime, 2),
                frames.ToString(),
                F(meanFps, 2),
                F(meanFrameMs, 3),
                F(fps5Worst, 2),
                F(meanRaycasts, 2),
                collisionObstacle,
                collisionRate,
                "\"" + note.Replace("\"", "'") + "\""
            }));
        }

        Debug.Log("Hasil percobaan ditulis ke " + path);
        return path;
    }

    // Menampilkan status perekaman di kiri bawah layar
    private void OnGUI()
    {
        string text = StatusText;
        if (string.IsNullOrEmpty(text)) return;
        GUI.Label(new Rect(10, Screen.height - 52, Screen.width - 20, 22), text);
    }

    // Titik sebagai pemisah desimal agar kolom CSV tidak rusak
    private static string F(double v, int digits)
    {
        return v.ToString("F" + digits, CultureInfo.InvariantCulture);
    }
}