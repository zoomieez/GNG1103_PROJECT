using UnityEngine;
using UnityEngine.Rendering;
using Newtonsoft.Json.Linq;
using System;
using System.IO;
using System.Collections.Generic;

public class SatellitePathVisualizer : MonoBehaviour
{
    [Header("References")]
    public SatelliteController satelliteController;
    public SatelliteDataManager dataManager;
    [Header("Orbit Appearance")]
    [Range(0.05f, 1f)] public float dashLength = 0.65f;
    public float lineWidth = 6f;
    public Color lineColor = new Color(0.65f, 0.65f, 0.65f);
    public Color receivedColor = new Color(0.25f, 0.8f, 1f);
    public float maxGapSeconds = 15f;
    public int maxLivePoints = 2000;
    [Header("Runtime Diagnostics")]
    public int recordedPoints;
    public int receivedPoints;
    public int visibleDashes;
    public float pathErrorKm;
    public bool hasPath;
    public bool isStale;
    public string pathStatus = "WAITING";

    [SerializeField] private bool pathVisible = true;
    public bool PathVisible => pathVisible;

    public void SetPathVisible(bool visible)
    {
        pathVisible = visible;
        if (pathObject != null) pathObject.SetActive(visible);
        dirty = true;
        if (!visible) { visibleDashes = 0; hasPath = false; }
        else lastBuild = Time.unscaledTime - 1f;
    }

    struct Sample { public Vector3 km; public float met, radius; public int seq; }
    readonly List<Sample> planned = new List<Sample>();
    readonly List<Sample> received = new List<Sample>();
    readonly List<Vector3> vertices = new List<Vector3>();
    readonly List<int> futureIndices = new List<int>();
    readonly List<int> receivedIndices = new List<int>();
    Mesh mesh;
    Material futureMaterial, receivedMaterial;
    GameObject pathObject;
    bool dirty = true;
    float lastBuild;
    float lastScale = -1f;
    float lastRenderedMet = -1f;

    void Start()
    {
        if (satelliteController == null) { enabled = false; return; }
        if (dataManager == null) dataManager = satelliteController.dataManager;
        if (dataManager == null || !satelliteController.useTelemetry) { enabled = false; return; }
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        if (shader == null) { Debug.LogError("Orbit shader missing."); enabled = false; return; }
        futureMaterial = new Material(shader); futureMaterial.color = lineColor;
        receivedMaterial = new Material(shader); receivedMaterial.color = receivedColor;
        pathObject = new GameObject("Telemetry Orbit Mesh");
        pathObject.transform.SetParent(transform, false);
        mesh = new Mesh { name = "Telemetry Orbit", indexFormat = IndexFormat.UInt32 };
        mesh.MarkDynamic();
        pathObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = pathObject.AddComponent<MeshRenderer>();
        renderer.sharedMaterials = new[] { futureMaterial, receivedMaterial };
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        if (dataManager.inputMode == SatelliteDataManager.InputMode.FilePlayback) LoadPlan();
        pathObject.SetActive(pathVisible);
        dataManager.OnValidFrame += Accept;
        if (dataManager.LatestFrame != null) Accept(dataManager.LatestFrame);
    }

    bool ReadSample(JObject frame, out Sample s)
    {
        s = default;
        try
        {
            if ((string)frame["type"] != "state" || (string)frame["schema"] != "smo-vr/1") return false;
            JArray p = frame.SelectToken("orbit.pos_eci_km") as JArray;
            if (p == null || p.Count != 3) return false;
            s.km = new Vector3((float)p[0], (float)p[2], (float)p[1]);
            s.met = (float)frame["met_s"];
            s.seq = (int)frame["seq"];
            s.radius = (float)frame.SelectToken("earth.radius_km");
            float alt = (float)frame.SelectToken("orbit.alt_km");
            return Finite(s.km.x) && Finite(s.km.y) && Finite(s.km.z) && Finite(s.met) && Finite(s.radius) && Finite(alt)
                && s.seq >= 0 && s.met >= 0 && s.radius > 0 && alt >= 0 && Mathf.Abs(s.km.magnitude - s.radius - alt) <= 1f;
        }
        catch { return false; }
    }
    bool Finite(float x) => !float.IsNaN(x) && !float.IsInfinity(x);

    void LoadPlan()
    {
        try
        {
            foreach (string line in File.ReadLines(Path.Combine(Application.streamingAssetsPath, dataManager.fileName)))
            {
                try
                {
                    if (!ReadSample(JObject.Parse(line), out Sample s)) continue;
                    if (planned.Count > 0 && (s.met <= planned[planned.Count - 1].met || s.seq <= planned[planned.Count - 1].seq)) continue;
                    planned.Add(s);
                }
                catch { }
            }
        }
        catch (Exception e) { Debug.LogWarning("Orbit preview unavailable: " + e.Message); }
        recordedPoints = planned.Count;
    }

    void Accept(JObject frame)
    {
        if (!ReadSample(frame, out Sample s)) return;
        if (received.Count > 0 && s.seq <= received[received.Count - 1].seq) return;
        received.Add(s);
        if (planned.Count == 0 && received.Count > Mathf.Max(2, maxLivePoints)) received.RemoveAt(0);
        receivedPoints = received.Count;
        dirty = true;
    }

    Vector3 World(Sample s) => satelliteController.EarthCenter + s.km * (satelliteController.earthRadiusUnits / s.radius);
    bool Connected(Sample a, Sample b) => b.seq == a.seq + 1 && b.met > a.met && b.met - a.met <= maxGapSeconds;

    void LateUpdate()
    {
        if (mesh == null || !satelliteController.hasTelemetry) return;
        isStale = dataManager.isStale;
        pathStatus = isStale ? "STALE - HOLDING" : dataManager.playbackFinished ? "PLAYBACK COMPLETE" : planned.Count > 0 ? "RECORDED + RECEIVED" : "RECEIVED ONLY";
        float met = satelliteController.renderedMissionTime;
        if (pathObject.activeSelf != pathVisible) SetPathVisible(pathVisible);
        if (!pathVisible)
        {
            pathStatus = "HIDDEN";
            MeasureError(met);
            return;
        }
        if (Mathf.Abs(met - lastRenderedMet) > 0.05f || lastScale != satelliteController.unitsPerKm) dirty = true;
        if (dirty && Time.unscaledTime - lastBuild >= 0.1f)
        {
            Rebuild(met);
            lastBuild = Time.unscaledTime;
            lastRenderedMet = met;
            lastScale = satelliteController.unitsPerKm;
            dirty = false;
        }
        MeasureError(met);
    }

    void Rebuild(float met)
    {
        vertices.Clear(); futureIndices.Clear(); receivedIndices.Clear(); visibleDashes = 0;
        // Preview only the part of the recorded file not yet rendered.
        if (!isStale && !dataManager.playbackFinished)
            for (int i = 1; i < planned.Count; i++)
            {
                Sample a = planned[i - 1], b = planned[i];
                if (!Connected(a, b) || b.met <= met) continue;
                float start = Mathf.Clamp01((met - a.met) / (b.met - a.met));
                AddDash(a, b, start, 1f, futureIndices);
            }
        for (int i = 1; i < received.Count; i++)
        {
            Sample a = received[i - 1], b = received[i];
            if (!Connected(a, b) || a.met >= met) continue;
            float end = Mathf.Clamp01((met - a.met) / (b.met - a.met));
            AddDash(a, b, 0f, end, receivedIndices);
        }
        mesh.Clear(); mesh.SetVertices(vertices); mesh.subMeshCount = 2;
        mesh.SetTriangles(futureIndices, 0); mesh.SetTriangles(receivedIndices, 1);
        mesh.RecalculateBounds();
        hasPath = visibleDashes > 0;
    }

    void AddDash(Sample a, Sample b, float from, float to, List<int> indices)
    {
        // Preserve the same dash phase on both sides of the rendered time.
        to = Mathf.Min(to, Mathf.Clamp01(dashLength));
        if (to <= from) return;
        Vector3 p = Vector3.Lerp(World(a), World(b), from);
        Vector3 q = Vector3.Lerp(World(a), World(b), to);
        Vector3 direction = (q - p).normalized;
        if (direction.sqrMagnitude < 0.5f) return;
        Vector3 u = Vector3.Cross(direction, Vector3.up);
        if (u.sqrMagnitude < 0.001f) u = Vector3.Cross(direction, Vector3.right);
        u = u.normalized * lineWidth * 0.5f;
        Vector3 v = Vector3.Cross(direction, u.normalized) * lineWidth * 0.5f;
        int n = vertices.Count;
        foreach (Vector3 center in new[] { p, q })
        {
            vertices.Add(pathObject.transform.InverseTransformPoint(center + u + v));
            vertices.Add(pathObject.transform.InverseTransformPoint(center - u + v));
            vertices.Add(pathObject.transform.InverseTransformPoint(center - u - v));
            vertices.Add(pathObject.transform.InverseTransformPoint(center + u - v));
        }
        for (int j = 0; j < 4; j++)
        {
            int k = (j + 1) % 4;
            indices.Add(n + j); indices.Add(n + k); indices.Add(n + j + 4);
            indices.Add(n + k); indices.Add(n + k + 4); indices.Add(n + j + 4);
        }
        visibleDashes++;
    }

    void MeasureError(float met)
    {
        pathErrorKm = -1f; // No comparable segment.
        if (received.Count == 0 || satelliteController.unitsPerKm <= 0f) return;
        for (int i = received.Count - 1; i >= 0; i--)
        {
            Sample b = received[i];
            if (Mathf.Abs(b.met - met) < 0.001f)
            { pathErrorKm = Vector3.Distance(World(b), satelliteController.transform.position) / satelliteController.unitsPerKm; return; }
            if (i == 0 || b.met < met) break;
            Sample a = received[i - 1];
            if (a.met <= met && Connected(a, b))
            {
                Vector3 expected = Vector3.Lerp(World(a), World(b), (met - a.met) / (b.met - a.met));
                pathErrorKm = Vector3.Distance(expected, satelliteController.transform.position) / satelliteController.unitsPerKm;
                return;
            }
        }
    }

    void OnDestroy()
    {
        if (dataManager != null) dataManager.OnValidFrame -= Accept;
        if (pathObject != null) Destroy(pathObject);
        if (mesh != null) Destroy(mesh);
        if (futureMaterial != null) Destroy(futureMaterial);
        if (receivedMaterial != null) Destroy(receivedMaterial);
    }
}
