using System.Collections.Generic;
using UnityEngine;

/// <summary>Builds and switches between the two low-poly teaching spaces.</summary>
public sealed class VRSpaceController : MonoBehaviour
{
    public enum Space { SmallClassroom, Auditorium }

    [Header("Scene setup")]
    [SerializeField] private Space startSpace = Space.SmallClassroom;
    [SerializeField] private Transform environmentRoot;
    [SerializeField] private bool buildBothSpaces = true;

    private readonly Dictionary<Space, GameObject> roots = new Dictionary<Space, GameObject>();
    private Material wallMat, floorMat, trimMat, seatMat, stageMat, screenMat;
    private Material[] npcMats;

    public Space ActiveSpace { get; private set; }

    private void Awake()
    {
        if (environmentRoot == null) environmentRoot = transform;
        CreateMaterials();
        BuildSpace(Space.SmallClassroom);
        if (buildBothSpaces) BuildSpace(Space.Auditorium);
        SwitchTo(startSpace, false);
    }

    public void ShowSmallClassroom() => SwitchTo(Space.SmallClassroom);
    public void ShowAuditorium() => SwitchTo(Space.Auditorium);

    public void SwitchTo(Space next, bool buildIfMissing = true)
    {
        if (!roots.ContainsKey(next))
        {
            if (!buildIfMissing) return;
            BuildSpace(next);
        }

        foreach (KeyValuePair<Space, GameObject> entry in roots)
            entry.Value.SetActive(entry.Key == next);

        ActiveSpace = next;
    }

    private void BuildSpace(Space space)
    {
        if (roots.ContainsKey(space)) return;

        GameObject root = new GameObject(space == Space.SmallClassroom ? "Space_SmallClassroom" : "Space_Auditorium");
        root.transform.SetParent(environmentRoot, false);
        root.transform.localPosition = Vector3.zero;
        roots.Add(space, root);

        bool auditorium = space == Space.Auditorium;
        float width = auditorium ? 18f : 10f;
        float depth = auditorium ? 22f : 14f;
        int rows = auditorium ? 7 : 3;
        int columns = auditorium ? 8 : 4;

        AddBox(root.transform, "Floor", new Vector3(0f, -0.12f, depth * 0.42f), new Vector3(width, 0.24f, depth), floorMat);
        AddBox(root.transform, "BackWall", new Vector3(0f, 2.5f, depth), new Vector3(width, 5f, 0.25f), wallMat);
        AddBox(root.transform, "LeftWall", new Vector3(-width * 0.5f, 2.5f, depth * 0.5f), new Vector3(0.25f, 5f, depth), wallMat);
        AddBox(root.transform, "RightWall", new Vector3(width * 0.5f, 2.5f, depth * 0.5f), new Vector3(0.25f, 5f, depth), wallMat);

        // A simple raised stage and one large slide surface. Place authored slide UI on ScreenAnchor.
        float stageZ = depth - 2.4f;
        AddBox(root.transform, "Stage", new Vector3(0f, auditorium ? 0.28f : 0.16f, stageZ),
            new Vector3(auditorium ? 10f : 6f, auditorium ? 0.56f : 0.32f, 3f), stageMat);
        float stageTop = auditorium ? 0.56f : 0.32f;
        AddBox(root.transform, "Lectern", new Vector3(-1.2f, stageTop + 0.55f, stageZ - 0.15f),
            new Vector3(0.72f, 1.1f, 0.55f), trimMat);
        AddBox(root.transform, "Screen", new Vector3(0f, auditorium ? 4.1f : 3.2f, depth - 0.5f),
            new Vector3(auditorium ? 9f : 5.5f, auditorium ? 4.2f : 2.8f, 0.12f), screenMat);
        GameObject presenterAnchor = new GameObject("PresenterAnchor");
        presenterAnchor.transform.SetParent(root.transform, false);
        presenterAnchor.transform.localPosition = new Vector3(1.1f, stageTop, stageZ - 1.15f);
        CreatePrimitive(presenterAnchor.transform, PrimitiveType.Capsule, "PresenterBody",
            new Vector3(0f, 0.92f, 0f), new Vector3(0.5f, 0.88f, 0.38f), npcMats[0]);
        CreatePrimitive(presenterAnchor.transform, PrimitiveType.Sphere, "PresenterHead",
            new Vector3(0f, 1.91f, 0f), new Vector3(0.4f, 0.44f, 0.4f), npcMats[1]);
        GameObject screenAnchor = new GameObject("ScreenAnchor");
        screenAnchor.transform.SetParent(root.transform, false);
        screenAnchor.transform.localPosition = new Vector3(0f, auditorium ? 4.1f : 3.2f, depth - 0.42f);

        // Audience sits in front of the stage. Use shared low-poly primitives and no colliders.
        float spacingX = auditorium ? 1.65f : 1.7f;
        float spacingZ = auditorium ? 2.05f : 2.25f;
        float firstZ = auditorium ? 3.3f : 2.8f;
        for (int row = 0; row < rows; row++)
        {
            int rowCount = columns - (auditorium && row % 2 == 1 ? 1 : 0);
            float rowWidth = (rowCount - 1) * spacingX;
            for (int col = 0; col < rowCount; col++)
            {
                float x = col * spacingX - rowWidth * 0.5f;
                float z = firstZ + row * spacingZ;
                AddSeatAndNpc(root.transform, x, z, presenterAnchor.transform, row * columns + col);
            }
        }

        AddSoftLights(root.transform, auditorium, width, depth);
        root.SetActive(false);
    }

    private void AddSeatAndNpc(Transform parent, float x, float z, Transform presenter, int variant)
    {
        Transform seat = new GameObject("Seat").transform;
        seat.SetParent(parent, false);
        seat.localPosition = new Vector3(x, 0f, z);
        AddBox(seat, "SeatBase", new Vector3(0f, 0.48f, 0f), new Vector3(0.82f, 0.12f, 0.72f), seatMat);
        AddBox(seat, "SeatBack", new Vector3(0f, 0.92f, 0.31f), new Vector3(0.82f, 0.82f, 0.12f), seatMat);

        GameObject npc = new GameObject("AudienceNPC");
        npc.transform.SetParent(seat, false);
        npc.transform.localPosition = new Vector3(0f, 0f, -0.08f);
        int colorIndex = variant % npcMats.Length;
        CreatePrimitive(npc.transform, PrimitiveType.Capsule, "Torso", new Vector3(0f, 0.98f, -0.02f),
            new Vector3(0.42f, 0.52f, 0.32f), npcMats[colorIndex]);
        GameObject head = CreatePrimitive(npc.transform, PrimitiveType.Sphere, "Head", new Vector3(0f, 1.62f, -0.08f),
            new Vector3(0.38f, 0.42f, 0.38f), npcMats[(colorIndex + 1) % npcMats.Length]);
        Material eyeMat = npcMats[3];
        CreatePrimitive(head.transform, PrimitiveType.Sphere, "Eye_L", new Vector3(-0.2f, 0.06f, 0.52f),
            new Vector3(0.25f, 0.18f, 0.1f), eyeMat);
        CreatePrimitive(head.transform, PrimitiveType.Sphere, "Eye_R", new Vector3(0.2f, 0.06f, 0.52f),
            new Vector3(0.25f, 0.18f, 0.1f), eyeMat);
        AudienceLook look = head.AddComponent<AudienceLook>();
        look.Initialize(presenter, variant * 0.17f);
    }

    private void AddSoftLights(Transform parent, bool auditorium, float width, float depth)
    {
        // Keep light count low. Bake these lights for a production scene; use one real-time light in prototype.
        GameObject key = new GameObject("KeyLight");
        key.transform.SetParent(parent, false);
        key.transform.localPosition = new Vector3(-2f, 6f, 3f);
        Light light = key.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = auditorium ? 0.75f : 0.9f;
        light.color = new Color(1f, 0.91f, 0.78f);
        light.shadows = LightShadows.None;

        GameObject fill = new GameObject("AmbientFill");
        fill.transform.SetParent(parent, false);
        fill.transform.localPosition = new Vector3(0f, 4f, depth * 0.55f);
        Light fillLight = fill.AddComponent<Light>();
        fillLight.type = LightType.Point;
        fillLight.range = width * 0.9f;
        fillLight.intensity = auditorium ? 1.1f : 0.8f;
        fillLight.shadows = LightShadows.None;
    }

    private void CreateMaterials()
    {
        wallMat = MakeMaterial("Warm plaster", new Color(0.72f, 0.68f, 0.58f));
        floorMat = MakeMaterial("Matte floor", new Color(0.24f, 0.28f, 0.29f));
        trimMat = MakeMaterial("Trim", new Color(0.23f, 0.19f, 0.16f));
        seatMat = MakeMaterial("Seat", new Color(0.13f, 0.25f, 0.34f));
        stageMat = MakeMaterial("Stage", new Color(0.32f, 0.22f, 0.16f));
        screenMat = MakeMaterial("Slide screen", new Color(0.86f, 0.9f, 0.92f));
        npcMats = new[]
        {
            MakeMaterial("NPC teal", new Color(0.22f, 0.48f, 0.46f)),
            MakeMaterial("NPC ochre", new Color(0.72f, 0.43f, 0.22f)),
            MakeMaterial("NPC blue", new Color(0.28f, 0.38f, 0.62f)),
            MakeMaterial("NPC plum", new Color(0.52f, 0.30f, 0.46f))
        };
    }

    private static Material MakeMaterial(string name, Color color)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        Material material = new Material(shader) { name = name, color = color, enableInstancing = true };
        return material;
    }

    private static void AddBox(Transform parent, string name, Vector3 localPosition, Vector3 localScale, Material material)
    {
        GameObject box = CreatePrimitive(parent, PrimitiveType.Cube, name, localPosition, localScale, material);
        box.isStatic = true;
    }

    private static GameObject CreatePrimitive(Transform parent, PrimitiveType type, string name,
        Vector3 localPosition, Vector3 localScale, Material material)
    {
        GameObject obj = GameObject.CreatePrimitive(type);
        obj.name = name;
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = localPosition;
        obj.transform.localScale = localScale;
        Renderer renderer = obj.GetComponent<Renderer>();
        renderer.sharedMaterial = material;
        Collider collider = obj.GetComponent<Collider>();
        if (collider != null) Destroy(collider);
        return obj;
    }
}
