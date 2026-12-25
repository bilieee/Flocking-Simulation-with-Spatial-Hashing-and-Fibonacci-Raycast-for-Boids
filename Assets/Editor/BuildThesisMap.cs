using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
public static class BuildThesisMap
{
    private const string ScenePath = "Assets/Scenes/SampleScene.unity";
    private const string OldProceduralDir = "Assets/Models/Procedural";
    private const string OldTorusMeshPath = OldProceduralDir + "/TorusObstacle.asset";
    private const string OldPillarMeshPath = OldProceduralDir + "/RockPillarObstacle.asset";

    private const string RockPillar01ModelPath = "Assets/Models/rock-pillar-01/source/Rock_Pillar_Remesh_UV.fbx";
    private const string RockPillar01PrefabPath = "Assets/Models/Rock Pillar 01.prefab";
    private const string RockPillar01MatPath = "Assets/Models/rock-pillar-01/textures/RockPillar01Mat.mat";
    private const string RockPillar01BasePath = "Assets/Models/rock-pillar-01/textures/Rock_Pillar_Remesh_UV_Rock_pillar_60_BaseC.png";
    private const string RockPillar01NormPath = "Assets/Models/rock-pillar-01/textures/Rock_Pillar_Remesh_UV_Rock_pillar_60_Norma.png";
    private const string RockPillar01AoPath = "Assets/Models/rock-pillar-01/textures/Rock_Pillar_Remesh_UV_Rock_pillar_60_Occlu.png";

    private const string RockPillar02ModelPath = "Assets/Models/rock-pillar-02/source/Rock_Pillar_02.dae";
    private const string RockPillar02PrefabPath = "Assets/Models/Rock Pillar 02.prefab";
    private const string RockPillar02MatPath = "Assets/Models/rock-pillar-02/textures/RockPillar02Mat.mat";
    private const string RockPillar02BasePath = "Assets/Models/rock-pillar-02/textures/Rock_Pillar_02_remesh_albedo.jpeg";
    private const string RockPillar02NormPath = "Assets/Models/rock-pillar-02/textures/Rock_Pillar_02_remesh_normal.png";
    private const string RockPillar02AoPath = "Assets/Models/rock-pillar-02/textures/Rock_Pillar_02_remesh_AO.jpeg";

    private const string CoralPiecePrefabPath = "Assets/Models/coral fbx finished.prefab";
    private const string Coral32PrefabPath = "Assets/Models/Coral 32 mesh-90 (12).prefab";
    private const string ShipwreckPrefabPath = "Assets/Models/exterieur LOWPOLY 1.prefab";
    private const string UnderwaterEnvPrefabPath = "Assets/Models/Underwater environment 2.prefab";

    private const int ObstacleLayer = 9;
    private const float FloorTopLocalY = -0.15f;

    static BuildThesisMap()
    {
        EditorApplication.delayCall += RunOnceIfNeeded;
    }

    private static void RunOnceIfNeeded()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        Scene active = SceneManager.GetActiveScene();
        if (active.path != ScenePath)
            return;

        // Jalankan otomatis bila prefab Rock Pillar 01/02 belum ada atau formasi pemecah 7 pilar belum terpasang
        if (GameObject.Find("Waypoints") == null ||
            GameObject.Find("RockPillar_Row2_Center") == null ||
            GameObject.Find("Reef_Pillar_Center") != null ||
            AssetDatabase.LoadAssetAtPath<GameObject>(RockPillar01PrefabPath) == null ||
            AssetDatabase.LoadAssetAtPath<GameObject>(RockPillar02PrefabPath) == null)
        {
            BuildMap();
        }
    }

    [MenuItem("Tools/Rebuild Thesis Map")]
    public static void BuildMap()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath)
        {
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }

        // Hapus aset prosedural lama (Torus & RockPillarObstacle)
        if (AssetDatabase.LoadAssetAtPath<Object>(OldTorusMeshPath) != null)
            AssetDatabase.DeleteAsset(OldTorusMeshPath);
        if (AssetDatabase.LoadAssetAtPath<Object>(OldPillarMeshPath) != null)
            AssetDatabase.DeleteAsset(OldPillarMeshPath);

        // Pastikan model Rock Pillar 02 (.dae) sudah diimport oleh Unity
        AssetDatabase.ImportAsset(RockPillar02ModelPath, ImportAssetOptions.ForceSynchronousImport);

        GameObject mapObj = GameObject.Find("Map");
        GameObject flockObj = GameObject.Find("Flock");
        if (mapObj == null || flockObj == null)
        {
            Debug.LogError("[BuildThesisMap] Objek 'Map' atau 'Flock' tidak ditemukan di SampleScene.");
            return;
        }

        Transform mapT = mapObj.transform;

        // 1. Ukuran arena dalam 100 x 30 x 60 dengan dinding/atap/lantai tebal (3 unit) agar ikan tidak menembus keluar
        ConfigureBox(mapT.Find("Floor"), new Vector3(0f, -1.65f, 0f), Vector3.zero, new Vector3(106f, 3.0f, 66f));
        ConfigureBox(mapT.Find("Rooftop"), new Vector3(0f, 31.5f, 0f), Vector3.zero, new Vector3(106f, 3.0f, 66f));
        ConfigureBox(mapT.Find("Wall1"), new Vector3(51.5f, 15f, 0f), new Vector3(0f, 0f, 90f), new Vector3(36f, 3.0f, 66f));
        ConfigureBox(mapT.Find("Wall2"), new Vector3(-51.5f, 15f, 0f), new Vector3(0f, 0f, 90f), new Vector3(36f, 3.0f, 66f));
        ConfigureBox(mapT.Find("Wall3"), new Vector3(0f, 15f, 31.5f), new Vector3(0f, 90f, 90f), new Vector3(36f, 3.0f, 106f));
        ConfigureBox(mapT.Find("Wall4"), new Vector3(0f, 15f, -31.5f), new Vector3(0f, 90f, 90f), new Vector3(36f, 3.0f, 106f));

        // 2. Siapkan container Obstacle dan bersihkan rintangan lama
        Transform obstacleT = mapT.Find("Obstacle");
        if (obstacleT == null)
        {
            GameObject go = new GameObject("Obstacle");
            go.transform.SetParent(mapT, false);
            obstacleT = go.transform;
        }
        obstacleT.localPosition = Vector3.zero;
        obstacleT.localRotation = Quaternion.identity;
        obstacleT.localScale = Vector3.one;

        for (int i = obstacleT.childCount - 1; i >= 0; i--)
        {
            Object.DestroyImmediate(obstacleT.GetChild(i).gameObject);
        }

        // 3. Muat model Sketchfab Rock Pillar 01 & 02, buat material + simpan Prefab Variant di Assets/Models/
        GameObject pillar01Model = AssetDatabase.LoadAssetAtPath<GameObject>(RockPillar01ModelPath);
        GameObject pillar02Model = AssetDatabase.LoadAssetAtPath<GameObject>(RockPillar02ModelPath);
        Material pillar01Mat = GetOrCreatePillarMaterial(RockPillar01MatPath, RockPillar01BasePath, RockPillar01NormPath, RockPillar01AoPath);
        Material pillar02Mat = GetOrCreatePillarMaterial(RockPillar02MatPath, RockPillar02BasePath, RockPillar02NormPath, RockPillar02AoPath);

        GameObject pillar01Prefab = CreateOrUpdatePillarPrefab(pillar01Model, pillar01Mat, RockPillar01PrefabPath, "Rock Pillar 01");
        GameObject pillar02Prefab = CreateOrUpdatePillarPrefab(pillar02Model, pillar02Mat, RockPillar02PrefabPath, "Rock Pillar 02");

        GameObject coralPiecePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CoralPiecePrefabPath);
        GameObject coral32Prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Coral32PrefabPath);
        GameObject shipwreckPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ShipwreckPrefabPath);
        GameObject underwaterEnvPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(UnderwaterEnvPrefabPath);

        // =========================================================================
        // FORMASI PEMECAH KAWANAN (3-ROW STAGGERED PILLARS) DI TENGAH ARENA (100x30x60)
        // Tinggi pilar 28..29 unit (hampir menyentuh atap y=30) agar ikan TIDAK bisa
        // sekadar melompat lewat atas, melainkan benar-benar terpecah-pecah melewati
        // celah antar pilar lalu kembali berkumpul di zona terbuka A (-36) & B (+36).
        // =========================================================================
        GameObject p1 = pillar01Prefab;
        GameObject p2 = pillar02Prefab != null ? pillar02Prefab : pillar01Prefab;

        // Baris 1 (x = -12): 2 pilar di z = -7 dan z = +7
        PlaceFittedPillarModel(p2, null, obstacleT, "RockPillar_Row1_South", new Vector3(-12f, FloorTopLocalY, -7f), new Vector3(0f, 35f, 0f), 28.0f);
        PlaceFittedPillarModel(p1, null, obstacleT, "RockPillar_Row1_North", new Vector3(-12f, FloorTopLocalY, 7f), new Vector3(0f, 145f, 0f), 28.0f);

        // Baris 2 (x = 0): 3 pilar di z = -14, 0 (tepat di tengah), dan +14
        PlaceFittedPillarModel(p1, null, obstacleT, "RockPillar_Row2_South", new Vector3(0f, FloorTopLocalY, -14f), new Vector3(0f, 80f, 0f), 28.5f);
        PlaceFittedPillarModel(p2, null, obstacleT, "RockPillar_Row2_Center", new Vector3(0f, FloorTopLocalY, 0f), new Vector3(0f, 20f, 0f), 29.0f);
        PlaceFittedPillarModel(p1, null, obstacleT, "RockPillar_Row2_North", new Vector3(0f, FloorTopLocalY, 14f), new Vector3(0f, 220f, 0f), 28.5f);

        // Baris 3 (x = +12): 2 pilar di z = -7 dan z = +7
        PlaceFittedPillarModel(p1, null, obstacleT, "RockPillar_Row3_South", new Vector3(12f, FloorTopLocalY, -7f), new Vector3(0f, 260f, 0f), 28.0f);
        PlaceFittedPillarModel(p2, null, obstacleT, "RockPillar_Row3_North", new Vector3(12f, FloorTopLocalY, 7f), new Vector3(0f, 110f, 0f), 28.0f);

        // Landmark sisi selatan & utara (di luar koridor pilar agar tidak menutup celah renang)
        PlaceGroundedPrefab(
            shipwreckPrefab,
            obstacleT,
            "Shipwreck_SouthReef",
            new Vector3(0f, FloorTopLocalY, -23.5f),
            new Vector3(0f, 86f, 0f),
            Vector3.one * 0.54f);

        PlaceGroundedPrefab(
            underwaterEnvPrefab,
            obstacleT,
            "Underwater_NorthReef",
            new Vector3(0f, FloorTopLocalY, 23f),
            new Vector3(0f, 180f, 0f),
            Vector3.one * 0.40f);

        // Karang menengah (Coral 32) di dasar sekitar tepi zona tengah & sudut
        PlaceGroundedPrefab(coral32Prefab, obstacleT, "Coral_Base_SW", new Vector3(-20f, FloorTopLocalY, -16f), new Vector3(0f, 45f, 0f), Vector3.one * 0.32f);
        PlaceGroundedPrefab(coral32Prefab, obstacleT, "Coral_Base_NW", new Vector3(-20f, FloorTopLocalY, 16f), new Vector3(0f, 130f, 0f), Vector3.one * 0.32f);
        PlaceGroundedPrefab(coral32Prefab, obstacleT, "Coral_Base_SE", new Vector3(20f, FloorTopLocalY, -16f), new Vector3(0f, 215f, 0f), Vector3.one * 0.32f);
        PlaceGroundedPrefab(coral32Prefab, obstacleT, "Coral_Base_NE", new Vector3(20f, FloorTopLocalY, 16f), new Vector3(0f, 305f, 0f), Vector3.one * 0.32f);

        // Karang organik (coral fbx finished) di dasar celah & sudut arena
        Vector3[] coralPositions =
        {
            new Vector3(-6f, FloorTopLocalY, -3f),
            new Vector3(6f, FloorTopLocalY, 3f),
            new Vector3(-6f, FloorTopLocalY, 11f),
            new Vector3(6f, FloorTopLocalY, -11f),
            new Vector3(-37f, FloorTopLocalY, 22f),
            new Vector3(-35f, FloorTopLocalY, -22f),
            new Vector3(37f, FloorTopLocalY, -22f),
            new Vector3(35f, FloorTopLocalY, 22f)
        };
        float[] coralScales = { 160f, 160f, 150f, 150f, 145f, 140f, 145f, 140f };
        for (int i = 0; i < coralPositions.Length; i++)
        {
            PlaceGroundedPrefab(
                coralPiecePrefab,
                obstacleT,
                "Coral_Cluster_" + (i + 1),
                coralPositions[i],
                new Vector3(0f, i * 62f + 15f, 0f),
                Vector3.one * coralScales[i]);
        }

        // 4. Buat 2 Waypoint saja: Waypoint_A -> Waypoint_B (bolak-balik)
        Transform waypointsRoot = mapT.Find("Waypoints");
        if (waypointsRoot != null)
        {
            Object.DestroyImmediate(waypointsRoot.gameObject);
        }

        GameObject wpContainer = new GameObject("Waypoints");
        wpContainer.transform.SetParent(mapT, false);
        waypointsRoot = wpContainer.transform;

        Transform wpA = CreateWaypoint("Waypoint_A", waypointsRoot, new Vector3(-36f, 15f, 0f));
        Transform wpB = CreateWaypoint("Waypoint_B", waypointsRoot, new Vector3(36f, 15f, 0f));

        // 5. Konfigurasi Flock (kompak sebagai school of fish + optimal untuk Spatial Hashing & Hash Filter)
        flockObj.transform.position = mapT.TransformPoint(new Vector3(0f, 15f, 0f));

        Flock flock = flockObj.GetComponent<Flock>();
        if (flock != null)
        {
            SerializedObject so = new SerializedObject(flock);
            so.FindProperty("spawnBounds").vector3Value = new Vector3(10f, 5f, 12f);
            so.FindProperty("_minSpeed").floatValue = 2.8f;
            so.FindProperty("_maxSpeed").floatValue = 4.5f;

            so.FindProperty("_cohesionDistance").floatValue = 2.5f;
            so.FindProperty("_aligementDistance").floatValue = 2.5f;
            so.FindProperty("_avoidanceDistance").floatValue = 1.15f;
            so.FindProperty("_obstacleDistance").floatValue = 3.5f;
            so.FindProperty("_boundsDistance").floatValue = 55.0f;

            so.FindProperty("_cohesionWeight").floatValue = 1.2f;
            so.FindProperty("_aligementWeight").floatValue = 2.5f;
            so.FindProperty("_avoidanceWeight").floatValue = 2.2f;
            so.FindProperty("_boundsWeight").floatValue = 2.0f;
            so.FindProperty("_obstacleWeight").floatValue = 35.0f;

            so.FindProperty("neighbourSearchMode").enumValueIndex = (int)NeighbourSearchMode.SpatialHash;
            so.FindProperty("obstacleMode").enumValueIndex = (int)ObstacleAvoidanceMode.FibonacciRaysWithHashFilter;

            so.FindProperty("useWaypoints").boolValue = true;
            so.FindProperty("waypointReachDistance").floatValue = 10f;
            so.FindProperty("goalWeight").floatValue = 1.8f;
            so.FindProperty("loopWaypoints").boolValue = true;
            so.FindProperty("spawnAtFirstWaypoint").boolValue = true;

            SerializedProperty wpArray = so.FindProperty("waypoints");
            wpArray.arraySize = 2;
            wpArray.GetArrayElementAtIndex(0).objectReferenceValue = wpA;
            wpArray.GetArrayElementAtIndex(1).objectReferenceValue = wpB;

            SerializedProperty rootsProp = so.FindProperty("obstacleRoots");
            rootsProp.arraySize = 1;
            rootsProp.GetArrayElementAtIndex(0).objectReferenceValue = obstacleT;

            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(flock);
        }

        // 6. Posisikan Main Camera menghadap simetris ke seluruh jalur A -> rintangan tengah -> B
        GameObject camObj = GameObject.Find("Main Camera");
        if (camObj != null)
        {
            camObj.transform.position = mapT.TransformPoint(new Vector3(0f, 26f, -54f));
            camObj.transform.LookAt(mapT.TransformPoint(new Vector3(0f, 11f, 0f)));
            EditorUtility.SetDirty(camObj.transform);
        }

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        Debug.Log("[BuildThesisMap] Pilar prosedural berhasil diganti dengan Rock Pillar 01 & Rock Pillar 02 (Sketchfab) lengkap dengan MeshCollider dan tekstur!");
    }

    private static GameObject CreateOrUpdatePillarPrefab(GameObject sourceModel, Material mat, string prefabPath, string prefabName)
    {
        if (sourceModel == null)
        {
            Debug.LogWarning("[BuildThesisMap] Model sumber null untuk prefab " + prefabPath);
            return null;
        }

        GameObject temp = PrefabUtility.InstantiatePrefab(sourceModel) as GameObject;
        if (temp == null) return null;

        try
        {
            temp.name = prefabName;
            if (mat != null)
            {
                MeshRenderer[] renderers = temp.GetComponentsInChildren<MeshRenderer>(true);
                foreach (MeshRenderer mr in renderers)
                {
                    mr.sharedMaterial = mat;
                }
            }
            EnsureMeshColliders(temp);
            SetLayerAndStaticRecursively(temp, ObstacleLayer);

            GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(temp, prefabPath);
            return savedPrefab;
        }
        finally
        {
            Object.DestroyImmediate(temp);
        }
    }

    private static Material GetOrCreatePillarMaterial(string matPath, string baseTexPath, string normTexPath, string aoTexPath)
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, matPath);
        }

        Texture2D baseTex = AssetDatabase.LoadAssetAtPath<Texture2D>(baseTexPath);
        Texture2D normTex = AssetDatabase.LoadAssetAtPath<Texture2D>(normTexPath);
        Texture2D aoTex = AssetDatabase.LoadAssetAtPath<Texture2D>(aoTexPath);

        if (baseTex != null)
        {
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", baseTex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", baseTex);
        }
        if (normTex != null && mat.HasProperty("_BumpMap"))
        {
            mat.SetTexture("_BumpMap", normTex);
            mat.EnableKeyword("_NORMALMAP");
        }
        if (aoTex != null && mat.HasProperty("_OcclusionMap"))
        {
            mat.SetTexture("_OcclusionMap", aoTex);
        }

        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static void PlaceFittedPillarModel(
        GameObject modelPrefab,
        Material mat,
        Transform parent,
        string instanceName,
        Vector3 targetLocalCenterBottom,
        Vector3 localEuler,
        float targetHeight)
    {
        if (modelPrefab == null)
        {
            Debug.LogWarning("[BuildThesisMap] Model pilar null untuk " + instanceName);
            return;
        }

        GameObject inst = PrefabUtility.InstantiatePrefab(modelPrefab, parent) as GameObject;
        if (inst == null) return;

        inst.name = instanceName;
        inst.transform.localPosition = Vector3.zero;
        inst.transform.localEulerAngles = localEuler;
        inst.transform.localScale = Vector3.one;

        // Terapkan material tekstur bila tersedia
        if (mat != null)
        {
            MeshRenderer[] renderers = inst.GetComponentsInChildren<MeshRenderer>(true);
            foreach (MeshRenderer mr in renderers)
            {
                mr.sharedMaterial = mat;
            }
        }

        // Sesuaikan skala seragam agar tinggi pilar tepat sesuai targetHeight (18..22 unit)
        Bounds? rawBounds = CalculateHierarchyBounds(inst);
        if (rawBounds.HasValue && rawBounds.Value.size.y > 0.0001f)
        {
            float scaleFactor = targetHeight / rawBounds.Value.size.y;
            inst.transform.localScale = Vector3.one * scaleFactor;
        }

        // Posisikan dasar pilar tepat menempel di lantai pada titik target (X, Y, Z)
        Bounds? fittedBounds = CalculateHierarchyBounds(inst);
        if (fittedBounds.HasValue)
        {
            Bounds b = fittedBounds.Value;
            Vector3 currentBottomCenterWorld = new Vector3(b.center.x, b.min.y, b.center.z);
            Vector3 targetWorld = parent.TransformPoint(targetLocalCenterBottom);
            inst.transform.position += (targetWorld - currentBottomCenterWorld);
        }
        else
        {
            inst.transform.localPosition = targetLocalCenterBottom;
        }

        // Pastikan setiap child mesh memiliki MeshCollider non-convex
        EnsureMeshColliders(inst);
        SetLayerAndStaticRecursively(inst, ObstacleLayer);
    }

    private static void EnsureMeshColliders(GameObject root)
    {
        MeshFilter[] filters = root.GetComponentsInChildren<MeshFilter>(true);
        foreach (MeshFilter mf in filters)
        {
            if (mf.sharedMesh == null) continue;
            MeshCollider mc = mf.GetComponent<MeshCollider>();
            if (mc == null)
            {
                mc = mf.gameObject.AddComponent<MeshCollider>();
            }
            mc.sharedMesh = mf.sharedMesh;
            mc.convex = false;
            mc.isTrigger = false;
        }
    }

    private static void ConfigureBox(Transform t, Vector3 localPos, Vector3 localEuler, Vector3 localScale)
    {
        if (t == null) return;
        t.localPosition = localPos;
        t.localEulerAngles = localEuler;
        t.localScale = localScale;
        EditorUtility.SetDirty(t);
    }

    private static Transform CreateWaypoint(string name, Transform parent, Vector3 localPos)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        return go.transform;
    }

    private static void PlaceGroundedPrefab(
        GameObject prefab,
        Transform parent,
        string instanceName,
        Vector3 targetLocalCenterBottom,
        Vector3 localEuler,
        Vector3 localScale)
    {
        if (prefab == null)
        {
            Debug.LogWarning("[BuildThesisMap] Prefab null untuk " + instanceName);
            return;
        }

        GameObject inst = PrefabUtility.InstantiatePrefab(prefab, parent) as GameObject;
        if (inst == null) return;

        inst.name = instanceName;
        inst.transform.localPosition = Vector3.zero;
        inst.transform.localEulerAngles = localEuler;
        inst.transform.localScale = localScale;

        Bounds? worldBounds = CalculateHierarchyBounds(inst);
        if (worldBounds.HasValue)
        {
            Bounds b = worldBounds.Value;
            Vector3 currentBottomCenterWorld = new Vector3(b.center.x, b.min.y, b.center.z);
            Vector3 targetWorld = parent.TransformPoint(targetLocalCenterBottom);
            inst.transform.position += (targetWorld - currentBottomCenterWorld);
        }
        else
        {
            inst.transform.localPosition = targetLocalCenterBottom;
        }

        SetLayerAndStaticRecursively(inst, ObstacleLayer);
    }

    private static Bounds? CalculateHierarchyBounds(GameObject go)
    {
        Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
        if (renderers == null || renderers.Length == 0)
            return null;

        Bounds b = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
        {
            b.Encapsulate(renderers[i].bounds);
        }
        return b;
    }

    private static void SetLayerAndStaticRecursively(GameObject go, int layer)
    {
        go.layer = layer;
        GameObjectUtility.SetStaticEditorFlags(go, (StaticEditorFlags)(-1));
        foreach (Transform child in go.transform)
        {
            SetLayerAndStaticRecursively(child.gameObject, layer);
        }
    }
}
