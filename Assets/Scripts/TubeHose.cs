using UnityEngine;

/// <summary>
/// Draws a round, flexible hose between two points and updates it every frame.
/// One end stays fixed (e.g. the suction unit), the other follows a grabbable
/// object (e.g. the suction catheter), so pulling the catheter "stretches" the hose.
///
/// Setup:
///   1. Empty GameObject at Position 0/0/0, Rotation 0/0/0, Scale 1/1/1.
///   2. Add this component (MeshFilter + MeshRenderer are added automatically).
///   3. Start Point = empty object where the hose leaves the fixed device.
///      End Point   = empty object at the catheter's top nozzle.
///      The hose leaves each point along that point's GREEN (Y) arrow.
///   4. Give the Mesh Renderer a material (e.g. transparent light blue plastic).
/// </summary>
[ExecuteAlways]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class TubeHose : MonoBehaviour
{
    [Header("Ends")]
    public Transform startPoint;
    public Transform endPoint;

    [Header("Shape")]
    [Tooltip("Hose radius in metres (0.004 = 8 mm thick).")]
    public float radius = 0.004f;
    [Tooltip("Real length of the hose. When the ends are closer than this, the hose hangs down.")]
    public float hoseLength = 1.5f;
    [Tooltip("How far the hose comes straight out of each end before it bends.")]
    public float endStiffness = 0.12f;
    [Range(4, 64)] public int lengthSegments = 32;
    [Range(3, 16)] public int radialSegments = 10;

    Mesh mesh;
    Vector3[] vertices;
    Vector3[] normals;
    int builtLength, builtRadial;

    void OnEnable()
    {
        BuildMesh();
    }

    void OnDisable()
    {
        if (mesh != null)
        {
            if (Application.isPlaying) Destroy(mesh);
            else DestroyImmediate(mesh);
        }
        mesh = null;
    }

    void BuildMesh()
    {
        if (mesh == null)
        {
            mesh = new Mesh { name = "TubeHose" };
            mesh.hideFlags = HideFlags.DontSave;
            mesh.MarkDynamic();
            GetComponent<MeshFilter>().sharedMesh = mesh;
        }

        int ringCount = lengthSegments + 1;
        int ringVerts = radialSegments + 1;
        vertices = new Vector3[ringCount * ringVerts];
        normals = new Vector3[vertices.Length];
        var uvs = new Vector2[vertices.Length];
        var triangles = new int[lengthSegments * radialSegments * 6];

        int t = 0;
        for (int i = 0; i < ringCount; i++)
        {
            for (int j = 0; j < ringVerts; j++)
            {
                uvs[i * ringVerts + j] = new Vector2(j / (float)radialSegments, i / (float)lengthSegments);

                if (i < lengthSegments && j < radialSegments)
                {
                    int a = i * ringVerts + j;   // this ring
                    int b = a + ringVerts;       // next ring
                    int c = a + 1;               // this ring, next angle
                    int d = b + 1;               // next ring, next angle
                    // Winding chosen so the faces point outwards.
                    triangles[t++] = a; triangles[t++] = c; triangles[t++] = b;
                    triangles[t++] = c; triangles[t++] = d; triangles[t++] = b;
                }
            }
        }

        mesh.Clear();
        mesh.vertices = vertices;
        mesh.normals = normals;
        mesh.uv = uvs;
        mesh.triangles = triangles;
        builtLength = lengthSegments;
        builtRadial = radialSegments;
    }

    void LateUpdate()
    {
        if (startPoint == null || endPoint == null) return;
        if (mesh == null || builtLength != lengthSegments || builtRadial != radialSegments) BuildMesh();

        // Cubic Bezier curve: leaves each end along its green arrow, then sags with the slack.
        Vector3 p0 = startPoint.position;
        Vector3 p3 = endPoint.position;
        float distance = Vector3.Distance(p0, p3);
        float slack = Mathf.Max(0f, hoseLength - distance);
        float k = Mathf.Min(endStiffness, distance * 0.4f);
        Vector3 sag = Vector3.down * slack * 0.6f;
        Vector3 p1 = p0 + startPoint.up * k + sag;
        Vector3 p2 = p3 + endPoint.up * k + sag;

        int ringVerts = radialSegments + 1;
        Vector3 normal = Vector3.zero;

        for (int i = 0; i <= lengthSegments; i++)
        {
            float s = i / (float)lengthSegments;
            Vector3 centre = Bezier(p0, p1, p2, p3, s);
            Vector3 tangent = BezierTangent(p0, p1, p2, p3, s);
            if (tangent.sqrMagnitude < 1e-8f)
                tangent = (p3 - p0).sqrMagnitude > 1e-8f ? p3 - p0 : Vector3.up;
            tangent.Normalize();

            // Keep the ring orientation smooth along the hose (no sudden twists).
            if (i == 0)
            {
                Vector3 reference = Mathf.Abs(Vector3.Dot(tangent, Vector3.up)) > 0.9f ? Vector3.right : Vector3.up;
                normal = Vector3.Cross(tangent, reference).normalized;
            }
            else
            {
                normal -= Vector3.Dot(normal, tangent) * tangent;
                if (normal.sqrMagnitude < 1e-8f) normal = Vector3.Cross(tangent, Vector3.right);
                normal.Normalize();
            }
            Vector3 binormal = Vector3.Cross(tangent, normal);

            for (int j = 0; j <= radialSegments; j++)
            {
                float angle = j / (float)radialSegments * Mathf.PI * 2f;
                Vector3 dir = normal * Mathf.Cos(angle) + binormal * Mathf.Sin(angle);
                int index = i * ringVerts + j;
                vertices[index] = transform.InverseTransformPoint(centre + dir * radius);
                normals[index] = transform.InverseTransformDirection(dir);
            }
        }

        mesh.vertices = vertices;
        mesh.normals = normals;
        mesh.RecalculateBounds();
    }

    static Vector3 Bezier(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t)
    {
        float u = 1f - t;
        return u * u * u * a + 3f * u * u * t * b + 3f * u * t * t * c + t * t * t * d;
    }

    static Vector3 BezierTangent(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t)
    {
        float u = 1f - t;
        return 3f * u * u * (b - a) + 6f * u * t * (c - b) + 3f * t * t * (d - c);
    }
}
