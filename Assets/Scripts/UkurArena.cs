using UnityEngine;

public class UkurArena : MonoBehaviour
{
    [ContextMenu("Ukur Arena")]
    void Ukur()
    {
        var cols = GetComponentsInChildren<Collider>();
        if (cols.Length == 0) { Debug.Log("Tidak ada collider di bawah objek ini."); return; }

        Bounds b = cols[0].bounds;
        foreach (var c in cols) b.Encapsulate(c.bounds);

        Debug.Log("Ukuran luar arena (x, y, z): " + b.size +
                  "  | pusat: " + b.center +
                  "  | min: " + b.min + "  | maks: " + b.max);
    }
}