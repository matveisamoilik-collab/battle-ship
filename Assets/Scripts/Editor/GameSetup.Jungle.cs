using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Level 8 — Jungle Temple: jungle island with palm trees and a giant ancient stone head, and the enemy
// stone ship overgrown with lianas. Models come from 3d/level8/build_jungle.py (Blender, Unity-axis baked).
public static partial class GameSetup
{
    const string JungleDir = "Assets/Models/JungleTemple/";
    static readonly string[] JungleModels = { "JungleIsland", "StoneHead", "StoneShip" };
    const string StoneShipVisualPath = "Assets/Prefabs/StoneShipVisual.prefab";

    // Layout — must match 3d/level8/build_jungle.py
    const float L8IslandRadius  = 23.5f;  // ship collision radius (waterline r ≈ 22.5, shore rocks reach ≈ 24)
    const float L8TorpedoRadius = 22f;    // island torpedo capsule
    // FBX exported like DreadholdBoat imports turned 180° about Y; turn it back so the stone head faces −Z
    // (toward the player spawn) and the ship's bow faces +Z.
    const float L8YawFix = 180f;
    // Stone head (separate model so StatueHealBeam can turn it): pivot = neck base centre (HEAD_PIVOT in
    // the Python script); right eye socket relative to the pivot, a little in front of the socket.
    static readonly Vector3 L8HeadPivot   = new Vector3(0f, 10.8f, -5f);
    static readonly Vector3 L8HeadEyeLocal = new Vector3(-1.2f, 5.4f, -2.45f);

    static void AddJungleMaterials(Dictionary<string, Material> d)
    {
        // Keys match the Blender material slot names
        d["L8_Sand"]          = MakeMat("L8_Sand",          new Color(0.86f, 0.76f, 0.52f));
        d["L8_Grass"]         = MakeMat("L8_Grass",         new Color(0.28f, 0.52f, 0.16f));
        d["L8_Rock"]          = MakeMat("L8_Rock",          new Color(0.42f, 0.40f, 0.36f));
        d["L8_Statue"]        = MakeMat("L8_Statue",        new Color(0.56f, 0.53f, 0.46f));
        d["L8_StatueDark"]    = MakeMat("L8_StatueDark",    new Color(0.12f, 0.11f, 0.10f));
        d["L8_Moss"]          = MakeMat("L8_Moss",          new Color(0.30f, 0.45f, 0.15f));
        d["L8_PalmTrunk"]     = MakeMat("L8_PalmTrunk",     new Color(0.50f, 0.36f, 0.20f));
        d["L8_PalmLeaf"]      = MakeMat("L8_PalmLeaf",      new Color(0.20f, 0.55f, 0.14f));
        d["L8_Coconut"]       = MakeMat("L8_Coconut",       new Color(0.35f, 0.22f, 0.10f));
        d["L8_Wood"]          = MakeMat("L8_Wood",          new Color(0.45f, 0.30f, 0.16f));
        d["L8_Vine"]          = MakeMat("L8_Vine",          new Color(0.22f, 0.36f, 0.12f));
        d["L8_Leaf"]          = MakeMat("L8_Leaf",          new Color(0.18f, 0.48f, 0.14f));
        d["L8_Bush"]          = MakeMat("L8_Bush",          new Color(0.16f, 0.40f, 0.12f));
        d["L8_ShipStone"]     = MakeMat("L8_ShipStone",     new Color(0.45f, 0.43f, 0.40f));
        d["L8_ShipStoneDark"] = MakeMat("L8_ShipStoneDark", new Color(0.25f, 0.24f, 0.23f));
    }

    static void ImportJungleModels()
    {
        string projectRoot = System.IO.Path.GetDirectoryName(Application.dataPath);
        string dir = System.IO.Path.Combine(projectRoot, "3d", "level8");
        foreach (string n in JungleModels)
            ImportModel(System.IO.Path.Combine(dir, n + ".fbx"), JungleDir + n + ".fbx", bakeAxis: true);
    }

    static void BuildJungleTemple(Dictionary<string, Material> mats, Transform root)
    {
        var islandModel = AssetDatabase.LoadAssetAtPath<GameObject>(JungleDir + "JungleIsland.fbx");
        if (islandModel == null)
        {
            Debug.LogWarning("[ShipButtlr] JungleIsland.fbx missing — run 3d/level8/build_jungle.py in Blender, then Build All again.");
            return;
        }

        var island = new GameObject("JungleIsland");
        island.transform.SetParent(root, false);
        island.tag = "Island";
        island.AddComponent<IslandData>().radius = L8IslandRadius;
        var cap = island.AddComponent<CapsuleCollider>();
        cap.radius = L8TorpedoRadius;
        cap.height = 80f;
        cap.center = Vector3.zero;

        var model = PlaceModel(islandModel, island.transform, Vector3.zero, Quaternion.Euler(0f, L8YawFix, 0f),
                               "IslandModel", mats);
        LogBounds(model, "JungleIsland");
        var b = WorldBounds(model);
        CheckOrientation("JungleIsland upright", b.size.y > 15f && b.size.y < 30f && b.size.x > 40f && b.size.z > 40f,
                         $"size={b.size} (expect ≈ 47 × 24 × 47)");
        var headModel = AssetDatabase.LoadAssetAtPath<GameObject>(JungleDir + "StoneHead.fbx");
        if (headModel != null)
        {
            // Pivot carries no rotation of its own, so StatueHealBeam can yaw it around the neck axis
            var pivot = new GameObject("StoneHead");
            pivot.transform.SetParent(island.transform, false);
            pivot.transform.localPosition = L8HeadPivot;
            PlaceModel(headModel, pivot.transform, Vector3.zero, Quaternion.Euler(0f, L8YawFix, 0f), "HeadModel", mats);
            var eye = new GameObject("Eye");
            eye.transform.SetParent(pivot.transform, false);
            eye.transform.localPosition = L8HeadEyeLocal;
            var hb = WorldBounds(pivot);
            CheckOrientation("StoneHead seated on the torso", Mathf.Abs(hb.min.y - 10.8f) < 0.6f && hb.max.y > 19f
                             && Mathf.Abs(hb.center.x) < 0.6f && hb.center.z < -3.5f && hb.center.z > -6.5f,
                             $"bounds min={hb.min} max={hb.max} (expect y 10.8…≈20.5, centre x≈0, z≈−5)");
        }
        else
            Debug.LogWarning("[ShipButtlr] StoneHead.fbx missing — run 3d/level8/build_jungle.py in Blender, then Build All again.");

        Vector3 face = MaterialCentroid(island, "L8_StatueDark");
        CheckOrientation("JungleIsland stone head faces −Z (player spawn)", face.z < -5f && face.y > 10f,
                         $"dark face features centre at {face} (expect z ≈ −7.3, y ≈ 14)");
    }

    // Prefab used by BotShip on Level 8: a plain root with the stone ship model turned bow +Z and L8 materials
    static GameObject CreateStoneShipVisualPrefab(Dictionary<string, Material> mats)
    {
        var shipModel = AssetDatabase.LoadAssetAtPath<GameObject>(JungleDir + "StoneShip.fbx");
        if (shipModel == null)
        {
            Debug.LogWarning("[ShipButtlr] StoneShip.fbx missing — run 3d/level8/build_jungle.py in Blender, then Build All again.");
            return null;
        }
        var go = new GameObject("StoneShipVisual");
        PlaceModel(shipModel, go.transform, Vector3.zero, Quaternion.Euler(0f, L8YawFix, 0f), "Model", mats);

        var b  = WorldBounds(go);
        var hi = HighestVertex(go);
        CheckOrientation("StoneShip upright", b.size.y > 6f && b.size.y < 10f && b.min.y > -1.5f,
                         $"size={b.size} min.y={b.min.y:F2} (expect height ≈ 8.3, keel ≈ −0.9)");
        CheckOrientation("StoneShip length along Z", b.size.z > 11f && b.size.z > b.size.x * 1.8f,
                         $"size.x={b.size.x:F2} size.z={b.size.z:F2} (expect ≈ 6 × 13)");
        CheckOrientation("StoneShip bow toward +Z", hi.z < 0f,
                         $"highest point (stern mast) at z={hi.z:F2} (expect z < 0)");

        var prefab = SavePrefab(go, StoneShipVisualPath);
        Object.DestroyImmediate(go);
        return prefab;
    }

    // World-space centre of the vertices drawn with the given material slot
    static Vector3 MaterialCentroid(GameObject go, string matName)
    {
        Vector3 sum = Vector3.zero;
        int n = 0;
        foreach (var mr in go.GetComponentsInChildren<MeshRenderer>(true))
        {
            var mf = mr.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) continue;
            var mesh = mf.sharedMesh;
            var verts = mesh.vertices;
            var shared = mr.sharedMaterials;
            for (int s = 0; s < mesh.subMeshCount && s < shared.Length; s++)
            {
                if (shared[s] == null || !shared[s].name.StartsWith(matName)) continue;
                foreach (int i in mesh.GetIndices(s))
                {
                    sum += mf.transform.TransformPoint(verts[i]);
                    n++;
                }
            }
        }
        return n > 0 ? sum / n : Vector3.zero;
    }
}
