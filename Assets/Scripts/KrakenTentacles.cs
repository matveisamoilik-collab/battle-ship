using UnityEngine;

// The Kraken ship's eight waving tentacles (three per side, two trailing off the stern), drawn as one
// mesh whose vertices are recomputed every frame. Buffers are reused, so there is no garbage.
// Submesh 0 = skin, submesh 1 = the paler inner side of the curl.
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class KrakenTentacles : MonoBehaviour
{
    const int Rings = 16, Segs = 8;

    struct Arm
    {
        public Vector3 root, outward, side; // ship-local; side = axis the arm sways along
        public float   length, radius, startAngle, endAngle, phase;
    }

    Arm[]     arms;
    Mesh      mesh;
    Vector3[] verts, normals;

    public void Init(Material skin, Material belly)
    {
        arms = new Arm[8];
        float[] rootZ = { 2.6f, 0.2f, -2.2f };
        int n = 0;
        for (int s = -1; s <= 1; s += 2)
        {
            for (int i = 0; i < rootZ.Length; i++)
                arms[n++] = new Arm
                {
                    root = new Vector3(s * 1.7f, 0.55f, rootZ[i]), outward = Vector3.right * s, side = Vector3.back,
                    length = 4.6f - 0.25f * i, radius = 0.42f, startAngle = -18f, endAngle = 165f, phase = i * 1.3f + s * 0.7f
                };
            arms[n++] = new Arm
            {
                root = new Vector3(s * 1.1f, 0.5f, -5.7f), outward = Vector3.back, side = Vector3.right * s,
                length = 3.4f, radius = 0.36f, startAngle = -15f, endAngle = 120f, phase = 4f + s
            };
        }

        int perArm = (Rings + 1) * Segs;
        verts   = new Vector3[arms.Length * perArm];
        normals = new Vector3[verts.Length];
        // Ring vertex j sits at angle j/Segs from the inner normal, so the faces next to j = 0 are the inner side
        const int bellyFaces = 2;
        var skinTris  = new int[arms.Length * Rings * (Segs - bellyFaces) * 6];
        var bellyTris = new int[arms.Length * Rings * bellyFaces * 6];
        int si = 0, bi = 0;
        for (int a = 0; a < arms.Length; a++)
        for (int i = 0; i < Rings; i++)
        for (int j = 0; j < Segs; j++)
        {
            int v0 = a * perArm + i * Segs + j;
            int v1 = a * perArm + i * Segs + (j + 1) % Segs;
            int v2 = v0 + Segs, v3 = v1 + Segs;
            if (j == 0 || j == Segs - 1) AddQuad(bellyTris, ref bi, v0, v1, v2, v3);
            else                         AddQuad(skinTris,  ref si, v0, v1, v2, v3);
        }

        mesh = new Mesh { name = "KrakenTentacles" };
        mesh.MarkDynamic();
        Pose(0f);
        mesh.vertices     = verts;
        mesh.normals      = normals;
        mesh.subMeshCount = 2;
        mesh.SetTriangles(skinTris, 0);
        mesh.SetTriangles(bellyTris, 1);
        mesh.bounds = new Bounds(new Vector3(0f, 1.5f, -1.5f), new Vector3(16f, 12f, 18f)); // covers every pose

        GetComponent<MeshFilter>().sharedMesh        = mesh;
        GetComponent<MeshRenderer>().sharedMaterials = new[] { skin, belly };
    }

    static void AddQuad(int[] t, ref int k, int v0, int v1, int v2, int v3)
    {
        t[k++] = v0; t[k++] = v1; t[k++] = v2;
        t[k++] = v1; t[k++] = v3; t[k++] = v2;
    }

    void LateUpdate()
    {
        if (mesh == null) return;
        Pose(Time.time);
        mesh.SetVertices(verts);
        mesh.SetNormals(normals);
    }

    void OnDestroy()
    {
        if (mesh != null) Destroy(mesh);
    }

    void Pose(float time)
    {
        int v = 0;
        foreach (var arm in arms)
        {
            Vector3 p    = arm.root;
            float   step = arm.length / Rings;
            for (int i = 0; i <= Rings; i++)
            {
                float t     = (float)i / Rings;
                float pitch = Mathf.Lerp(arm.startAngle, arm.endAngle, t * t * (1.6f - 0.6f * t))
                            + Mathf.Sin(time * 1.7f + arm.phase - t * 3f) * 22f * t;
                float yaw   = 20f * t + Mathf.Sin(time * 1.2f + arm.phase * 1.7f + t * 2f) * 18f * t;
                pitch *= Mathf.Deg2Rad;
                yaw   *= Mathf.Deg2Rad;

                Vector3 inPlane = arm.outward * Mathf.Cos(pitch) + Vector3.up * Mathf.Sin(pitch);
                Vector3 tangent = inPlane * Mathf.Cos(yaw) + arm.side * Mathf.Sin(yaw);
                Vector3 inner   = Vector3.up * Mathf.Cos(pitch) - arm.outward * Mathf.Sin(pitch); // inside of the curl
                Vector3 binorm  = Vector3.Cross(tangent, inner);
                float   r       = Mathf.Lerp(arm.radius, 0.03f, Mathf.Pow(t, 1.2f));

                for (int j = 0; j < Segs; j++)
                {
                    float   a = j * Mathf.PI * 2f / Segs;
                    Vector3 d = inner * Mathf.Cos(a) + binorm * Mathf.Sin(a);
                    verts[v]   = p + d * r;
                    normals[v] = d;
                    v++;
                }
                p += tangent * step;
            }
        }
    }
}
