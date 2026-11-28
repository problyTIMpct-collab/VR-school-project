using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;

/// <summary>
/// Builds a sample classroom at runtime. Attach to an empty GameObject at the origin.
///
/// Designed to work together with the Google Cardboard XR rig (Hello Cardboard "Player" object):
///  - It does NOT rotate the camera. Head tracking comes from the Cardboard XR loader.
///  - It moves the camera's parent "rig" to the viewer position (and creates a rig if the
///    camera has no parent), because XR may overwrite the camera's own local position.
///  - It has no dependency on any other script.
/// </summary>
public class ClassroomSceneBuilder : MonoBehaviour
{
    [Header("Room dimensions")]
    public float roomWidth = 10f;
    public float roomDepth = 14f;
    public float roomHeight = 3.6f;

    [Header("Audience")]
    [Range(0f, 1f)] public float audienceFillRatio = 1f;
    [Range(0, 12)] public int audienceCount = 12;
    public int randomSeed = 2026;
    public bool animateAudience = true;

    [Header("Lighting")]
    [Range(0.2f, 2f)] public float sunIntensity = 0.9f;

    [Header("Viewer")]
    [Tooltip("Where the viewer's head starts, relative to this object. The room faces +Z (the board).")]
    public Vector3 viewerLocalPosition = new Vector3(0f, 1.6f, 5.8f);
    public bool placeViewer = true;

    [Header("Optional")]
    public bool showHintText = false;

    [Header("Rendering")]
    [Tooltip("Assign a URP/Lit material asset so its shader is included in player builds.")]
    public Material litTemplate;

    private Shader baseShader;
    private Material wallMat, floorMat, ceilingMat, woodMat, darkMat, boardMat, glassMat, frameMat, whiteMat, greenMat, blueMat, redMat, panelMat;
    private readonly List<Transform> audienceBodies = new List<Transform>();
    private readonly List<Transform> audienceHeads = new List<Transform>();
    private readonly List<Transform> raisedHands = new List<Transform>();
    private Transform presenterTarget;
    private Transform environmentRoot;

    public bool BuildCompleted { get; private set; }
    public string BuildStatus { get; private set; } = "Waiting for Start()";
    public string SelectedShaderName => baseShader != null ? baseShader.name : "NONE";

    void Start()
    {
        // This component may live on Main Camera. Never parent the room to that camera:
        // moving the XR rig would otherwise drag the entire classroom with the view.
        GameObject environment = new GameObject("Classroom Environment");
        environmentRoot = environment.transform;
        environmentRoot.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

        baseShader = FindDefaultLitShader();
        if (baseShader == null)
        {
            BuildStatus = "FAILED: no usable shader";
            Debug.LogError("[ClassroomSceneBuilder] No usable shader found, cannot build the classroom.");
            return;
        }

        BuildStatus = "Building classroom with " + baseShader.name;

        CreateMaterials();
        BuildRoom();
        BuildFrontWallFeatures();
        BuildFurniture();
        BuildAudience();
        BuildRoomDetails();
        BuildLighting();
        if (placeViewer) SetupViewer();
        if (showHintText) CreateHint();
        BuildCompleted = true;
        BuildStatus = "READY: classroom geometry created";
        Debug.Log("[ClassroomSceneBuilder] " + BuildStatus + " using " + baseShader.name);
    }

    void Update()
    {
        if (!animateAudience) return;
        float t = Time.time;
        for (int i = 0; i < audienceBodies.Count; i++)
        {
            Transform body = audienceBodies[i];
            body.localScale = new Vector3(0.38f, 0.52f + Mathf.Sin(t * 1.2f + i) * 0.012f, 0.28f);
            Transform head = audienceHeads[i];
            if (presenterTarget != null && i % 3 != 0)
            {
                Vector3 dir = presenterTarget.position - head.position; dir.y = 0;
                if (dir.sqrMagnitude > 0.01f) head.rotation = Quaternion.Slerp(head.rotation, Quaternion.LookRotation(dir), Time.deltaTime * 0.4f);
            }
        }
        for (int i = 0; i < raisedHands.Count; i++)
        {
            Transform hand = raisedHands[i];
            hand.localRotation = Quaternion.Euler(Mathf.Sin(t * 1.7f + i * 1.37f) * 4f, 0f, 0f);
        }
    }

    // ------------------------------------------------------------------ materials

    /// <summary>
    /// Prefer a serialized material so Unity retains its shader in player builds. Runtime-created
    /// primitive materials alone do not guarantee that URP/Lit survives shader stripping.
    /// </summary>
    Shader FindDefaultLitShader()
    {
        if (litTemplate != null && litTemplate.shader != null)
        {
            Debug.Log("[ClassroomSceneBuilder] Using template shader: " + litTemplate.shader.name);
            return litTemplate.shader;
        }

        Debug.LogWarning("[ClassroomSceneBuilder] Lit Template is not assigned; trying included shaders.");
        Shader found = Shader.Find("Universal Render Pipeline/Lit");
        if (found == null) found = Shader.Find("Universal Render Pipeline/Simple Lit");
        if (found == null) found = Shader.Find("Sprites/Default");
        if (found != null) return found;

        found = null;
        GameObject probe = GameObject.CreatePrimitive(PrimitiveType.Cube);
        probe.SetActive(false);
        Renderer probeRenderer = probe.GetComponent<Renderer>();
        if (probeRenderer != null && probeRenderer.sharedMaterial != null)
            found = probeRenderer.sharedMaterial.shader;
        Destroy(probe);

        return found;
    }

    void CreateMaterials()
    {
        wallMat = MakeMat("Warm white walls", new Color(0.88f, 0.87f, 0.82f));
        floorMat = MakeMat("Light wood floor", new Color(0.68f, 0.51f, 0.32f));
        ceilingMat = MakeMat("Ceiling", new Color(0.94f, 0.94f, 0.91f));
        woodMat = MakeMat("Desk wood", new Color(0.55f, 0.34f, 0.18f));
        darkMat = MakeMat("Furniture dark", new Color(0.12f, 0.14f, 0.16f));
        boardMat = MakeMat("Green board", new Color(0.035f, 0.22f, 0.16f));
        glassMat = MakeMat("Window glass", new Color(0.55f, 0.78f, 0.88f));
        frameMat = MakeMat("Window frame", new Color(0.91f, 0.91f, 0.87f));
        whiteMat = MakeMat("White", Color.white);
        greenMat = MakeMat("Plant green", new Color(0.18f, 0.42f, 0.22f));
        blueMat = MakeMat("Student blue", new Color(0.22f, 0.42f, 0.72f));
        redMat = MakeMat("Student coral", new Color(0.72f, 0.30f, 0.24f));
        panelMat = MakeMat("Emissive ceiling panels", new Color(0.94f, 0.91f, 0.78f));
        if (panelMat.HasProperty("_EmissionColor"))
        {
            panelMat.EnableKeyword("_EMISSION");
            panelMat.SetColor("_EmissionColor", new Color(0.9f, 0.78f, 0.55f) * 0.65f);
        }
    }

    Material MakeMat(string n, Color c)
    {
        Material m = new Material(baseShader);
        m.name = n;
        m.color = c;
        m.enableInstancing = true;
        if (c.a < 1f) MakeTransparent(m);
        return m;
    }

    void MakeTransparent(Material m)
    {
        if (m.HasProperty("_Surface")) // URP Lit
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetShaderPassEnabled("ShadowCaster", false);
            m.renderQueue = (int)RenderQueue.Transparent;
        }
        else if (m.HasProperty("_Mode")) // Built-in Standard
        {
            m.SetFloat("_Mode", 3f);
            m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.EnableKeyword("_ALPHABLEND_ON");
            m.renderQueue = (int)RenderQueue.Transparent;
        }
    }

    // ------------------------------------------------------------------ geometry

    void BuildRoom()
    {
        float w = roomWidth, d = roomDepth, h = roomHeight;
        Cube("Floor", new Vector3(0, -0.12f, 0), new Vector3(w, 0.24f, d), floorMat);
        Cube("Ceiling", new Vector3(0, h, 0), new Vector3(w, 0.18f, d), ceilingMat);
        Cube("Front wall", new Vector3(0, h / 2f, d / 2f), new Vector3(w, h, 0.18f), wallMat);
        Cube("Back wall", new Vector3(0, h / 2f, -d / 2f), new Vector3(w, h, 0.18f), wallMat);
        Cube("Left wall", new Vector3(-w / 2f, h / 2f, 0), new Vector3(0.18f, h, d), wallMat);
        Cube("Right wall", new Vector3(w / 2f, h / 2f, 0), new Vector3(0.18f, h, d), wallMat);
        // Skirting boards
        Cube("Front skirting", new Vector3(0, 0.08f, d / 2f - 0.11f), new Vector3(w, 0.16f, 0.06f), whiteMat);
        Cube("Back skirting", new Vector3(0, 0.08f, -d / 2f + 0.11f), new Vector3(w, 0.16f, 0.06f), whiteMat);
        Cube("Left skirting", new Vector3(-w / 2f + 0.11f, 0.08f, 0), new Vector3(0.06f, 0.16f, d), whiteMat);
        Cube("Right skirting", new Vector3(w / 2f - 0.11f, 0.08f, 0), new Vector3(0.06f, 0.16f, d), whiteMat);
    }

    void BuildFrontWallFeatures()
    {
        float frontZ = roomDepth / 2f - 0.16f;
        Cube("Class whiteboard", new Vector3(0, 2.15f, frontZ - 0.04f), new Vector3(4.8f, 1.35f, 0.08f), boardMat);
        Cube("Board tray", new Vector3(0, 1.43f, frontZ - 0.10f), new Vector3(4.9f, 0.07f, 0.18f), darkMat);
        Cube("Teacher desk top", new Vector3(-3.2f, 0.88f, frontZ - 1.25f), new Vector3(1.5f, 0.12f, 0.75f), woodMat);
        for (int x = -1; x <= 1; x += 2)
            for (int z = 0; z <= 1; z++)
                Cube("Teacher desk leg", new Vector3(-3.2f + x * 0.58f, 0.42f, frontZ - 1.5f + z * 0.48f), new Vector3(0.10f, 0.82f, 0.10f), darkMat);

        // Windows on both side walls
        for (int side = -1; side <= 1; side += 2)
        {
            for (int i = 0; i < 3; i++)
            {
                float z = -4.2f + i * 3.2f;
                Vector3 center = new Vector3(side * (roomWidth / 2f - 0.11f), 2.15f, z);
                Cube("Window glass", center, new Vector3(0.035f, 1.35f, 2.1f), glassMat);
                Cube("Window top frame", center + new Vector3(0, 0.72f, 0), new Vector3(0.10f, 0.10f, 2.2f), frameMat);
                Cube("Window bottom frame", center - new Vector3(0, 0.72f, 0), new Vector3(0.10f, 0.10f, 2.2f), frameMat);
                Cube("Window divider", center, new Vector3(0.10f, 1.45f, 0.08f), frameMat);
            }
        }
        // Door at rear-right side
        Cube("Door", new Vector3(roomWidth / 2f - 0.16f, 1.05f, -roomDepth / 2f + 1.1f), new Vector3(0.08f, 2.1f, 1.25f), woodMat);
        Cube("Door handle", new Vector3(roomWidth / 2f - 0.09f, 1.05f, -5.45f), new Vector3(0.08f, 0.08f, 0.08f), whiteMat);
    }

    void BuildFurniture()
    {
        // 4 rows x 3 columns of student desks, facing the board (+Z).
        for (int row = 0; row < 4; row++)
        {
            for (int col = 0; col < 3; col++)
            {
                float x = (col - 1) * 2.65f;
                float z = 3.0f - row * 2.55f;
                MakeDesk(x, z);
                MakeChair(x, z - 0.85f);
            }
        }
    }

    void BuildAudience()
    {
        presenterTarget = new GameObject("Presenter look target").transform;
        presenterTarget.SetParent(environmentRoot, false);
        presenterTarget.localPosition = viewerLocalPosition;
        System.Random rng = new System.Random(randomSeed);
        int count = Mathf.Clamp(Mathf.RoundToInt(audienceCount * audienceFillRatio), 0, 12);
        int made = 0;
        for (int row = 0; row < 4 && made < count; row++)
        for (int col = 0; col < 3 && made < count; col++)
        {
            float x = (col - 1) * 2.65f;
            float deskZ = 3.0f - row * 2.55f;
            float z = deskZ - 0.62f;
            GameObject person = new GameObject("Audience student " + made);
            person.transform.SetParent(environmentRoot, false);
            person.transform.localPosition = new Vector3(x, 0.82f, z);
            float height = 0.92f + (float)rng.NextDouble() * 0.18f;
            Material shirt = made % 3 == 0 ? blueMat : made % 3 == 1 ? redMat : greenMat;
            GameObject torso = Primitive(person.transform, PrimitiveType.Capsule, "Torso", new Vector3(0, 0.27f, 0), new Vector3(0.38f, 0.28f * height, 0.28f), shirt);
            audienceBodies.Add(torso.transform);
            GameObject head = Primitive(person.transform, PrimitiveType.Sphere, "Head", new Vector3(0, 0.72f * height, 0.02f), new Vector3(0.32f, 0.35f, 0.32f), whiteMat);
            audienceHeads.Add(head.transform);
            Primitive(person.transform, PrimitiveType.Sphere, "Hair", new Vector3(0, 0.84f * height, 0.02f), new Vector3(0.33f, 0.14f, 0.34f), darkMat);
            for (int s = -1; s <= 1; s += 2)
            {
                GameObject arm = Primitive(person.transform, PrimitiveType.Capsule, "Arm", new Vector3(s * 0.25f, 0.29f, 0.08f), new Vector3(0.11f, 0.25f, 0.11f), shirt);
                arm.transform.localRotation = Quaternion.Euler(0, 0, s * -12f);
                if (made % 5 == 0 && s == 1) { arm.transform.localPosition = new Vector3(0.34f, 0.65f, 0.05f); arm.transform.localRotation = Quaternion.Euler(0, 0, -12f); raisedHands.Add(arm.transform); }
            }
            made++;
        }
    }

    void BuildRoomDetails()
    {
        float z = roomDepth / 2f - 0.15f;
        Cube("Notice board", new Vector3(-3.5f, 2.1f, z - .08f), new Vector3(1.6f, 1.1f, .08f), woodMat);
        Cube("Poster A", new Vector3(-3.5f, 2.1f, z - .13f), new Vector3(1.25f, .78f, .03f), blueMat);
        Cube("Poster B", new Vector3(3.4f, 2.1f, z - .08f), new Vector3(1.2f, 1f, .08f), frameMat);
        Cube("Projector screen", new Vector3(3.35f, 2.15f, z - .12f), new Vector3(1.25f, .9f, .04f), whiteMat);
        // Clock on the left wall; plants at room corners.
        GameObject clock = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        clock.name = "Wall clock"; clock.transform.SetParent(environmentRoot, false);
        clock.transform.localPosition = new Vector3(-roomWidth/2f + .13f, 2.85f, 0);
        clock.transform.localRotation = Quaternion.Euler(0, 0, 90); clock.transform.localScale = new Vector3(.65f,.07f,.65f);
        clock.GetComponent<Renderer>().sharedMaterial = whiteMat; Destroy(clock.GetComponent<Collider>());
        foreach (int side in new[] {-1, 1})
        {
            Cube("Plant pot", new Vector3(side * (roomWidth/2f - .55f), .35f, -roomDepth/2f + .8f), new Vector3(.45f,.7f,.45f), woodMat);
            GameObject leaves = GameObject.CreatePrimitive(PrimitiveType.Sphere); leaves.name = "Plant";
            leaves.transform.SetParent(environmentRoot,false); leaves.transform.localPosition = new Vector3(side*(roomWidth/2f-.55f),.95f,-roomDepth/2f+.8f);
            leaves.transform.localScale = new Vector3(.8f,.9f,.8f); leaves.GetComponent<Renderer>().sharedMaterial=greenMat; Destroy(leaves.GetComponent<Collider>());
        }
        // Simple exterior skyline visible through side windows.
        for (int side=-1;side<=1;side+=2)
        {
            Cube("Outside sky", new Vector3(side*(roomWidth/2f+1f),2.15f,0), new Vector3(.1f,2f,roomDepth-2f), blueMat);
            for(int i=0;i<4;i++) Cube("Distant building",new Vector3(side*(roomWidth/2f+1.8f),.8f, -4f+i*2.6f),new Vector3(.7f,1.6f,1.3f),frameMat);
            for(int i=0;i<3;i++)
            {
                float tz=-3.5f+i*3f;
                Cube("Curtain",new Vector3(side*(roomWidth/2f-.18f),2.15f,tz),new Vector3(.16f,1.5f,.26f),redMat);
                GameObject tree=GameObject.CreatePrimitive(PrimitiveType.Capsule); tree.name="Low poly tree"; tree.transform.SetParent(environmentRoot,false);
                tree.transform.localPosition=new Vector3(side*(roomWidth/2f+1.3f),1.2f,tz); tree.transform.localScale=new Vector3(.7f,1.2f,.7f);
                tree.GetComponent<Renderer>().sharedMaterial=greenMat; Destroy(tree.GetComponent<Collider>());
            }
        }
    }

    GameObject Primitive(Transform parent, PrimitiveType type, string name, Vector3 pos, Vector3 scale, Material mat)
    {
        GameObject g=GameObject.CreatePrimitive(type); g.name=name; g.transform.SetParent(parent,false);
        g.transform.localPosition=pos; g.transform.localScale=scale;
        g.GetComponent<Renderer>().sharedMaterial=mat; Destroy(g.GetComponent<Collider>()); return g;
    }

    void MakeDesk(float x, float z)
    {
        Cube("Student desk top", new Vector3(x, 0.78f, z), new Vector3(1.65f, 0.12f, 0.78f), woodMat);
        for (int sx = -1; sx <= 1; sx += 2)
            for (int sz = -1; sz <= 1; sz += 2)
                Cube("Desk leg", new Vector3(x + sx * 0.68f, 0.38f, z + sz * 0.28f), new Vector3(0.09f, 0.76f, 0.09f), darkMat);
    }

    void MakeChair(float x, float z)
    {
        Cube("Chair seat", new Vector3(x, 0.48f, z), new Vector3(0.72f, 0.10f, 0.68f), darkMat);
        Cube("Chair back", new Vector3(x, 0.91f, z - 0.29f), new Vector3(0.72f, 0.82f, 0.10f), darkMat);
        for (int sx = -1; sx <= 1; sx += 2)
            for (int sz = -1; sz <= 1; sz += 2)
                Cube("Chair leg", new Vector3(x + sx * 0.28f, 0.23f, z + sz * 0.25f), new Vector3(0.07f, 0.46f, 0.07f), darkMat);
    }

    void BuildLighting()
    {
        // Without ambientMode = Flat, Unity ignores ambientLight and uses the skybox instead.
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.72f, 0.72f, 0.68f);

        GameObject lightObj = new GameObject("Classroom main light");
        lightObj.transform.SetParent(environmentRoot, false);
        Light l = lightObj.AddComponent<Light>();
        l.type = LightType.Directional;
        l.intensity = sunIntensity;
        l.shadows = LightShadows.Soft;
        l.shadowStrength = 0.55f;
        lightObj.transform.localRotation = Quaternion.Euler(50f, -25f, 0f);

        for (int i = 0; i < 3; i++)
            Cube("Ceiling light panel", new Vector3(0, roomHeight - 0.13f, -3.5f + i * 3.5f), new Vector3(2.2f, 0.04f, 0.55f), panelMat);
    }

    // ------------------------------------------------------------------ viewer

    void SetupViewer()
    {
        Camera cam = Camera.main;
        if (cam == null) cam = FindAnyObjectByType<Camera>();
        if (cam == null)
        {
            GameObject go = new GameObject("Main Camera");
            go.tag = "MainCamera";
            cam = go.AddComponent<Camera>();
            go.AddComponent<AudioListener>();
        }

        // Move the rig (the camera's parent), not the camera itself: an XR pose driver on the
        // camera may overwrite the camera's own local position every frame.
        Transform rig = cam.transform.parent;
        if (rig == null)
        {
            rig = new GameObject("Viewer rig").transform;
            cam.transform.SetParent(rig, false);
            cam.transform.localPosition = Vector3.zero;
            cam.transform.localRotation = Quaternion.identity;
        }

        rig.position = environmentRoot.TransformPoint(viewerLocalPosition);
        rig.rotation = environmentRoot.rotation * Quaternion.Euler(0f, 180f, 0f); // face audience (-Z); board remains behind

        // Rotation and field of view are left to the XR loader on purpose.
        cam.nearClipPlane = 0.05f;
    }

    void CreateHint()
    {
        Font font = null;
        try { font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch (System.Exception) { }
        if (font == null) font = Font.CreateDynamicFontFromOSFont("Arial", 32);
        if (font == null) return;

        GameObject hint = new GameObject("VR instructions");
        hint.transform.SetParent(environmentRoot, false);
        hint.transform.localPosition = new Vector3(0, 2.7f, -5.4f);

        TextMesh tm = hint.AddComponent<TextMesh>();
        tm.font = font;
        tm.text = "CLASSROOM VR\nMove your head to look around";
        tm.characterSize = 0.10f;
        tm.fontSize = 32;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.color = Color.white;

        MeshRenderer mr = hint.GetComponent<MeshRenderer>();
        if (mr != null) mr.sharedMaterial = font.material;
    }

    // ------------------------------------------------------------------ helper

    GameObject Cube(string n, Vector3 localPos, Vector3 scale, Material mat)
    {
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = n;
        g.transform.SetParent(environmentRoot, false);
        g.transform.localPosition = localPos;
        g.transform.localScale = scale;

        // Static scenery in a viewer does not need physics colliders.
        Collider col = g.GetComponent<Collider>();
        if (col != null) Destroy(col);

        // sharedMaterial: one material shared by all cubes instead of a copy per object.
        g.GetComponent<Renderer>().sharedMaterial = mat;
        return g;
    }
}
