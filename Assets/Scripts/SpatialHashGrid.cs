using System.Collections.Generic;
using UnityEngine;

// Spatial hashing menurut Teschner et al. (2003)
// koordinat sel (i, j, k) = floor(posisi / ukuran sel)
// indeks tabel h = (i*p1 XOR j*p2 XOR k*p3) mod n
public class SpatialHashGrid
{
    private const int P1 = 73856093;
    private const int P2 = 19349663;
    private const int P3 = 83492791;

    private readonly int tableSize;
    private readonly float cellSize;
    private readonly float invCellSize;
    private readonly List<FlockUnit>[] buckets;
    private readonly List<int> usedBuckets = new List<int>();

    // Penanda epoch O(1) untuk menghindari duplikasi bucket akibat tabrakan hash
    // tanpa loop pencarian linear 27 elemen
    private readonly int[] bucketStamp;
    private int currentStamp;

    public float CellSize { get { return cellSize; } }
    public int TableSize { get { return tableSize; } }

    public SpatialHashGrid(int tableSize, float cellSize)
    {
        this.tableSize = Mathf.Max(1, tableSize);
        this.cellSize = Mathf.Max(0.01f, cellSize);
        this.invCellSize = 1f / this.cellSize;
        buckets = new List<FlockUnit>[this.tableSize];
        bucketStamp = new int[this.tableSize];
        currentStamp = 0;
    }

    public Vector3Int GetCell(Vector3 position)
    {
        return new Vector3Int(
            Mathf.FloorToInt(position.x * invCellSize),
            Mathf.FloorToInt(position.y * invCellSize),
            Mathf.FloorToInt(position.z * invCellSize));
    }

    public int Hash(int x, int y, int z)
    {
        unchecked
        {
            int h = (x * P1) ^ (y * P2) ^ (z * P3);
            h %= tableSize;
            if (h < 0) h += tableSize;
            return h;
        }
    }

    public int Hash(Vector3Int cell)
    {
        return Hash(cell.x, cell.y, cell.z);
    }

    // Dipanggil sekali per frame, kompleksitas O(N)
    public void Rebuild(FlockUnit[] units)
    {
        for (int i = 0; i < usedBuckets.Count; i++)
        {
            buckets[usedBuckets[i]].Clear();
        }
        usedBuckets.Clear();

        for (int i = 0; i < units.Length; i++)
        {
            Vector3 p = units[i].cachedPosition;
            int cx = Mathf.FloorToInt(p.x * invCellSize);
            int cy = Mathf.FloorToInt(p.y * invCellSize);
            int cz = Mathf.FloorToInt(p.z * invCellSize);
            int h = Hash(cx, cy, cz);

            List<FlockUnit> bucket = buckets[h];
            if (bucket == null)
            {
                bucket = new List<FlockUnit>(16);
                buckets[h] = bucket;
            }
            if (bucket.Count == 0)
            {
                usedBuckets.Add(h);
            }
            bucket.Add(units[i]);
        }
    }

    // Mengisi outBuckets (panjang minimal 27) dengan referensi langsung ke bucket non-kosong
    // dari 3 x 3 x 3 = 27 sel di sekitar posisi, tanpa menyalin isi list (zero-copy)
    public int QueryBuckets(Vector3 position, List<FlockUnit>[] outBuckets)
    {
        currentStamp++;
        if (currentStamp == int.MaxValue)
        {
            System.Array.Clear(bucketStamp, 0, bucketStamp.Length);
            currentStamp = 1;
        }
        int stamp = currentStamp;

        int cx = Mathf.FloorToInt(position.x * invCellSize);
        int cy = Mathf.FloorToInt(position.y * invCellSize);
        int cz = Mathf.FloorToInt(position.z * invCellSize);

        int count = 0;
        for (int dx = -1; dx <= 1; dx++)
        {
            int hx = (cx + dx) * P1;
            for (int dy = -1; dy <= 1; dy++)
            {
                int hxy = hx ^ ((cy + dy) * P2);
                for (int dz = -1; dz <= 1; dz++)
                {
                    int h;
                    unchecked
                    {
                        h = (hxy ^ ((cz + dz) * P3)) % tableSize;
                        if (h < 0) h += tableSize;
                    }

                    if (bucketStamp[h] == stamp)
                        continue;
                    bucketStamp[h] = stamp;

                    List<FlockUnit> bucket = buckets[h];
                    if (bucket != null && bucket.Count > 0)
                    {
                        outBuckets[count++] = bucket;
                    }
                }
            }
        }
        return count;
    }

    // Versi kompatibilitas bila pemanggil membutuhkan daftar rata kandidat
    public void Query(Vector3 position, List<FlockUnit> result)
    {
        result.Clear();
        List<FlockUnit>[] temp = new List<FlockUnit>[27];
        int count = QueryBuckets(position, temp);
        for (int i = 0; i < count; i++)
        {
            result.AddRange(temp[i]);
        }
    }
}
