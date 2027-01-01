using UnityEngine;

/// <summary>
/// Procedural starter cockpit for Race Legends.
/// Attach to the vehicle root, then use the component context menu:
/// Build Race Legends Cockpit.
/// Assumes vehicle forward is local +Z and up is local +Y.
/// All dimensions/positions are exposed for adjustment in the Inspector.
/// </summary>
[DisallowMultipleComponent]
public class RaceLegendsCockpitBuilder : MonoBehaviour
{
    [Header("Cockpit placement (vehicle local space)")]
    public Vector3 cockpitOffset = new Vector3(0f, 0f, 0.15f);
    public float dashboardHeight = 0.72f;
    public float dashboardWidth = 1.65f;
    public float dashboardDepth = 0.62f;
    public float wheelHeight = 0.91f;
    public float wheelForward = 0.28f;
    public float wheelRadius = 0.31f;
    public float pillarHeight = 1.15f;
    public bool buildOnStart = false;

    [Header("Style")]
    public bool sciFiStyle = false;
    public Color bodyColour = new Color(0.035f, 0.055f, 0.075f);
    public Color trimColour = new Color(0.18f, 0.23f, 0.29f);
    public Color accentColour = new Color(0.0f, 0.72f, 1.0f);
    public Color highlightColour = new Color(1.0f, 0.68f, 0.05f);

    [Header("Telemetry hookup")]
    public RaceLegendsCockpitTelemetry telemetry;

    Transform root;
    Transform wheelPivot;
    Material bodyMat, trimMat, accentMat, glassMat, displayMat, whiteMat, yellowMat;
    TextMesh speedDisplay, gearDisplay, rpmDisplay, boostDisplay;

    void Start()
    {
        if (buildOnStart && transform.Find("RaceLegends_Cockpit") == null)
            BuildCockpit();
    }

    [ContextMenu("Build Race Legends Cockpit")]
    public void BuildCockpit()
    {
        Transform old = transform.Find("RaceLegends_Cockpit");
        if (old) DestroyImmediate(old.gameObject);

        root = new GameObject("RaceLegends_Cockpit").transform;
        root.SetParent(transform, false);
        root.localPosition = cockpitOffset;
        root.localRotation = Quaternion.identity;

        CreateMaterials();
        BuildDashboard();
        BuildSteeringWheel();
        BuildPillarsAndBonnet();
        BuildInstrumentCluster();

        if (telemetry == null) telemetry = GetComponent<RaceLegendsCockpitTelemetry>();
        if (telemetry == null) telemetry = gameObject.AddComponent<RaceLegendsCockpitTelemetry>();
        telemetry.steeringWheel = wheelPivot;
        telemetry.wheelCentreLocalRotation = wheelPivot.localRotation;
        telemetry.speedText = speedDisplay;
        telemetry.gearText = gearDisplay;
        telemetry.rpmText = rpmDisplay;
        telemetry.boostText = boostDisplay;
    }

    void CreateMaterials()
    {
        bodyMat = MakeMat("Cockpit_Matte_Charcoal", bodyColour, 0.05f, 0.35f);
        trimMat = MakeMat("Cockpit_Metallic_Trim", trimColour, 0.65f, 0.55f);
        accentMat = MakeMat("Cockpit_Emissive_Accent", accentColour, 0.1f, 0.4f, accentColour * 2.2f);
        glassMat = MakeMat("Cockpit_Tinted_Glass", new Color(0.04f, 0.10f, 0.14f, 0.25f), 0.1f, 0.2f);
        displayMat = MakeMat("Cockpit_Display_Black", new Color(0.005f, 0.012f, 0.022f), 0.2f, 0.25f);
        whiteMat = MakeMat("Cockpit_Display_White", Color.white, 0f, 0.2f);
        yellowMat = MakeMat("Cockpit_Yellow_Accent", highlightColour, 0.1f, 0.35f, highlightColour * 1.5f);
    }

    Material MakeMat(string matName, Color colour, float metallic, float smooth, Color? emission = null)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        Material m = new Material(shader);
        m.name = matName;
        m.color = colour;
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
        if (emission.HasValue)
        {
            if (m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
            }
        }
        return m;
    }

    GameObject Part(string partName, PrimitiveType type, Vector3 localPos, Vector3 localScale, Material mat, Transform parent = null)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = partName;
        go.transform.SetParent(parent ? parent : root, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = localScale;
        Renderer r = go.GetComponent<Renderer>();
        r.sharedMaterial = mat;
        Collider c = go.GetComponent<Collider>();
        if (c) DestroyImmediate(c);
        return go;
    }

    void BuildDashboard()
    {
        float w = dashboardWidth, h = dashboardHeight, d = dashboardDepth;
        Part("Dashboard_Main_Sculpt", PrimitiveType.Cube, new Vector3(0, h, 0.02f), new Vector3(w, 0.22f, d), bodyMat);
        Part("Dashboard_Top_Cowl", PrimitiveType.Cube, new Vector3(0, h + 0.105f, 0.12f), new Vector3(w * 0.94f, 0.055f, d * 0.72f), trimMat);
        Part("Dashboard_Fascia", PrimitiveType.Cube, new Vector3(0, h - 0.13f, -0.12f), new Vector3(w * 0.97f, 0.20f, 0.12f), bodyMat);
        Part("Dashboard_Cyan_Lightbar", PrimitiveType.Cube, new Vector3(0, h + 0.01f, 0.30f), new Vector3(w * 0.86f, 0.018f, 0.025f), accentMat);
        Part("Dashboard_Left_Wing", PrimitiveType.Cube, new Vector3(-w * 0.42f, h - 0.05f, 0.04f), new Vector3(0.22f, 0.18f, 0.52f), trimMat).transform.localRotation = Quaternion.Euler(0, 0, -12);
        Part("Dashboard_Right_Wing", PrimitiveType.Cube, new Vector3(w * 0.42f, h - 0.05f, 0.04f), new Vector3(0.22f, 0.18f, 0.52f), trimMat).transform.localRotation = Quaternion.Euler(0, 0, 12);

        // Slim illuminated trim bars on each side.
        Part("Accent_Left", PrimitiveType.Cube, new Vector3(-w * 0.43f, h + 0.015f, 0.22f), new Vector3(0.025f, 0.025f, 0.30f), accentMat);
        Part("Accent_Right", PrimitiveType.Cube, new Vector3(w * 0.43f, h + 0.015f, 0.22f), new Vector3(0.025f, 0.025f, 0.30f), accentMat);
    }

    void BuildSteeringWheel()
    {
        wheelPivot = new GameObject("SteeringWheel_Pivot").transform;
        wheelPivot.SetParent(root, false);
        wheelPivot.localPosition = new Vector3(0, wheelHeight, wheelForward);
        wheelPivot.localRotation = Quaternion.identity;

        CreateTorus("SteeringWheel_Rim", wheelPivot, wheelRadius, 0.045f, bodyMat, 48, 10);
        Part("SteeringWheel_Hub", PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.19f, 0.055f, 0.19f), trimMat, wheelPivot)
            .transform.localRotation = Quaternion.Euler(90, 0, 0);
        Part("SteeringWheel_Logo", PrimitiveType.Cube, new Vector3(0, 0, -0.042f), new Vector3(0.12f, 0.012f, 0.075f), displayMat, wheelPivot);
        Part("SteeringWheel_CentreMarker", PrimitiveType.Cube, new Vector3(0, wheelRadius - 0.012f, 0), new Vector3(0.055f, 0.07f, 0.025f), yellowMat, wheelPivot);

        // Three spokes in the wheel plane.
        Part("SteeringWheel_Spoke_Left", PrimitiveType.Cube, new Vector3(-0.105f, -0.035f, 0), new Vector3(0.19f, 0.045f, 0.045f), trimMat, wheelPivot).transform.localRotation = Quaternion.Euler(0, 0, -22);
        Part("SteeringWheel_Spoke_Right", PrimitiveType.Cube, new Vector3(0.105f, -0.035f, 0), new Vector3(0.19f, 0.045f, 0.045f), trimMat, wheelPivot).transform.localRotation = Quaternion.Euler(0, 0, 22);
        Part("SteeringWheel_Spoke_Bottom", PrimitiveType.Cube, new Vector3(0, -0.16f, 0), new Vector3(0.055f, 0.23f, 0.045f), trimMat, wheelPivot);
    }

    void BuildPillarsAndBonnet()
    {
        float topY = pillarHeight;
        GameObject left = Part("Windscreen_A_Pillar_Left", PrimitiveType.Cube, new Vector3(-0.79f, topY * 0.52f, 0.66f), new Vector3(0.13f, topY, 0.16f), bodyMat);
        left.transform.localRotation = Quaternion.Euler(-8, 0, -17);
        GameObject right = Part("Windscreen_A_Pillar_Right", PrimitiveType.Cube, new Vector3(0.79f, topY * 0.52f, 0.66f), new Vector3(0.13f, topY, 0.16f), bodyMat);
        right.transform.localRotation = Quaternion.Euler(-8, 0, 17);
        Part("Windscreen_Header", PrimitiveType.Cube, new Vector3(0, topY, 0.66f), new Vector3(1.55f, 0.11f, 0.15f), bodyMat);
        Part("Bonnet_Visible_Edge", PrimitiveType.Cube, new Vector3(0, 0.57f, 1.10f), new Vector3(1.35f, 0.075f, 0.40f), highlightColour == Color.clear ? trimMat : yellowMat);
        Part("Bonnet_Centre_Ridge", PrimitiveType.Cube, new Vector3(0, 0.62f, 1.10f), new Vector3(0.035f, 0.025f, 0.34f), trimMat);
    }

    void BuildInstrumentCluster()
    {
        float y = dashboardHeight + 0.15f;
        Part("InstrumentCluster_Housing", PrimitiveType.Cube, new Vector3(0, y, -0.16f), new Vector3(0.72f, 0.24f, 0.13f), displayMat);
        Part("InstrumentCluster_Cyan_Bezel", PrimitiveType.Cube, new Vector3(0, y + 0.125f, -0.145f), new Vector3(0.68f, 0.012f, 0.018f), accentMat);

        speedDisplay = CreateText("Speed_Readout", "000", new Vector3(0, y + 0.015f, -0.085f), 0.095f, accentColour, 0.002f);
        gearDisplay = CreateText("Gear_Readout", "GEAR 1", new Vector3(0, y - 0.085f, -0.085f), 0.035f, Color.white, 0.002f);

        // Compact left and right sub-dials.
        Part("Left_Dial", PrimitiveType.Cylinder, new Vector3(-0.43f, y, -0.12f), new Vector3(0.16f, 0.025f, 0.16f), accentMat).transform.localRotation = Quaternion.Euler(90, 0, 0);
        Part("Right_Dial", PrimitiveType.Cylinder, new Vector3(0.43f, y, -0.12f), new Vector3(0.16f, 0.025f, 0.16f), yellowMat).transform.localRotation = Quaternion.Euler(90, 0, 0);
        boostDisplay = CreateText("BOOST_Label", "BOOST 0%", new Vector3(-0.43f, y - 0.02f, -0.09f), 0.025f, Color.white, 0.001f);
        rpmDisplay = CreateText("RPM_Label", "RPM 0%", new Vector3(0.43f, y - 0.02f, -0.09f), 0.025f, Color.white, 0.001f);
    }

    TextMesh CreateText(string objectName, string value, Vector3 pos, float size, Color colour, float characterSize)
    {
        GameObject go = new GameObject(objectName);
        go.transform.SetParent(root, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.identity;
        TextMesh tm = go.AddComponent<TextMesh>();
        tm.text = value;
        tm.fontSize = 64;
        tm.characterSize = characterSize > 0 ? characterSize : size;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.color = colour;
        tm.fontStyle = FontStyle.Bold;
        return tm;
    }

    void CreateTorus(string objectName, Transform parent, float majorRadius, float tubeRadius, Material mat, int segments, int sides)
    {
        GameObject go = new GameObject(objectName);
        go.transform.SetParent(parent, false);
        Mesh mesh = new Mesh();
        mesh.name = objectName + "_Mesh";
        Vector3[] vertices = new Vector3[(segments + 1) * (sides + 1)];
        int[] triangles = new int[segments * sides * 6];
        int v = 0;
        for (int i = 0; i <= segments; i++)
        {
            float u = (float)i / segments * Mathf.PI * 2f;
            for (int j = 0; j <= sides; j++)
            {
                float t = (float)j / sides * Mathf.PI * 2f;
                float r = majorRadius + tubeRadius * Mathf.Cos(t);
                vertices[v++] = new Vector3(r * Mathf.Cos(u), r * Mathf.Sin(u), tubeRadius * Mathf.Sin(t));
            }
        }
        int ti = 0;
        for (int i = 0; i < segments; i++)
        for (int j = 0; j < sides; j++)
        {
            int a = i * (sides + 1) + j;
            int b = a + sides + 1;
            triangles[ti++] = a; triangles[ti++] = b; triangles[ti++] = a + 1;
            triangles[ti++] = a + 1; triangles[ti++] = b; triangles[ti++] = b + 1;
        }
        mesh.vertices = vertices;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        MeshFilter mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = mesh;
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
    }
}
