#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// Menu: Push Box > Setup Scene   (one click: materials + game object + camera + light)
public static class PushBoxSetup
{
    const string Folder = "Assets/PushBox";

    [MenuItem("Push Box/Setup Scene")]
    public static void Setup()
    {
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets", "PushBox");
        if (!AssetDatabase.IsValidFolder(Folder + "/Materials")) AssetDatabase.CreateFolder(Folder, "Materials");

        var old = Object.FindFirstObjectByType<PushBoxGame>();
        if (old != null) Object.DestroyImmediate(old.gameObject);

        var go = new GameObject("PushBoxGame");
        var g = go.AddComponent<PushBoxGame>();
        g.matFloorA   = Mat("FloorA",   new Color(0.12f, 0.14f, 0.24f), Color.black);
        g.matFloorB   = Mat("FloorB",   new Color(0.16f, 0.18f, 0.30f), Color.black);
        g.matWall     = Mat("Wall",     new Color(0.38f, 0.42f, 0.78f), Color.black);
        g.matCrate    = Mat("Crate",    new Color(0.90f, 0.55f, 0.18f), Color.black);
        g.matCrateDone= Mat("CrateDone",new Color(0.20f, 0.85f, 0.45f), new Color(0f, 0.35f, 0.12f));
        g.matTarget   = Mat("Target",   new Color(0.1f, 0.9f, 1f),      new Color(0f, 1.2f, 1.4f));
        g.matPlayer   = Mat("Player",   new Color(1f, 0.35f, 0.55f),    new Color(0.5f, 0.05f, 0.15f));

        var cam = Camera.main;
        if (cam == null)
        {
            var cg = new GameObject("Main Camera"); cg.tag = "MainCamera";
            cam = cg.AddComponent<Camera>(); cg.AddComponent<AudioListener>();
        }
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.03f, 0.03f, 0.08f);

        var light = Object.FindFirstObjectByType<Light>();
        if (light == null)
        {
            var lg = new GameObject("Directional Light");
            light = lg.AddComponent<Light>(); light.type = LightType.Directional;
        }
        light.transform.rotation = Quaternion.Euler(55f, -30f, 0f);
        light.intensity = 1.2f;

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
        AssetDatabase.SaveAssets();
        Debug.Log("Push Box ready. Press Play!  WASD/arrows move, Z undo, R restart.");
    }

    static Material Mat(string name, Color color, Color emission)
    {
        string path = Folder + "/Materials/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;
        bool urp = GraphicsSettings.currentRenderPipeline != null;
        var sh = urp ? Shader.Find("Universal Render Pipeline/Lit") : Shader.Find("Standard");
        if (sh == null) sh = Shader.Find("Standard");
        m = new Material(sh) { color = color };
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
        if (emission.maxColorComponent > 0.001f)
        {
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            m.SetColor("_EmissionColor", emission);
        }
        AssetDatabase.CreateAsset(m, path);
        return m;
    }
}
#endif
