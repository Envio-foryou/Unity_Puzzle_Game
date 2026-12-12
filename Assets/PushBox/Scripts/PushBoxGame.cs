using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Push-Box Puzzle (Sokoban style). Put this on ONE empty GameObject.
/// Move with WASD / arrows. Push every crate onto a cyan target.
/// Z = undo, R = restart level. Builds each level from text at runtime.
/// </summary>
public class PushBoxGame : MonoBehaviour
{
    [Header("Materials (filled in by the setup menu)")]
    public Material matFloorA, matFloorB, matWall, matCrate, matCrateDone, matTarget, matPlayer;

    // Legend:  #=wall  -=empty space  (space)=floor  T=target  B=crate  P=player
    static readonly string[][] Levels =
    {
        new[] { "######",
                "#P   #",
                "# B  #",
                "#   T#",
                "######" },

        new[] { "-#######",
                "-#  T  #",
                "##  #  #",
                "#P B B #",
                "#  T## #",
                "#      #",
                "########" },

        new[] { "--#####--",
                "###   ###",
                "#   B T #",
                "# #B# T #",
                "#  P B T#",
                "#   #   #",
                "#########" },
    };
    // best possible number of moves for each level above
    static readonly int[] Par = { 6, 24, 27 };

    struct Snapshot { public Vector2Int player; public Vector2Int[] crates; public int moves; }

    int levelIndex, moves, totalMoves;
    bool[,] blocked;
    int width, height;
    Vector2Int player;
    readonly List<Vector2Int> crates = new List<Vector2Int>();
    readonly List<Transform> crateObjs = new List<Transform>();
    readonly List<Vector2Int> targets = new List<Vector2Int>();
    readonly Stack<Snapshot> history = new Stack<Snapshot>();
    Transform playerObj, levelRoot;
    bool moving, levelDone, gameDone;
    string toast = "";
    float toastTimer;

    void Start() { LoadLevel(0); }

    // ------------------------------------------------------------------ input
    void Update()
    {
        if (toastTimer > 0) toastTimer -= Time.deltaTime; else toast = "";
        var kb = Keyboard.current;
        if (kb == null) return;

        if (gameDone) { if (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame) { totalMoves = 0; LoadLevel(0); } return; }
        if (levelDone) { if (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame) NextLevel(); return; }

        if (kb.rKey.wasPressedThisFrame) { LoadLevel(levelIndex); return; }
        if (kb.zKey.wasPressedThisFrame || kb.uKey.wasPressedThisFrame) { Undo(); return; }
        if (moving) return;

        Vector2Int d = Vector2Int.zero;
        if (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame) d = new Vector2Int(0, -1);   // up the screen = lower row
        else if (kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame) d = new Vector2Int(0, 1);
        else if (kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame) d = new Vector2Int(-1, 0);
        else if (kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame) d = new Vector2Int(1, 0);
        if (d != Vector2Int.zero) TryMove(d);
    }

    // ------------------------------------------------------------------ rules
    int CrateAt(Vector2Int p) { for (int i = 0; i < crates.Count; i++) if (crates[i] == p) return i; return -1; }
    bool IsBlocked(Vector2Int p) { return p.x < 0 || p.y < 0 || p.x >= width || p.y >= height || blocked[p.x, p.y]; }

    void TryMove(Vector2Int d)
    {
        Vector2Int np = player + d;
        if (IsBlocked(np)) return;

        int ci = CrateAt(np);
        if (ci >= 0)
        {
            Vector2Int cn = np + d;
            if (IsBlocked(cn) || CrateAt(cn) >= 0) return;      // can't push
            history.Push(Snap());
            crates[ci] = cn;
            StartCoroutine(Slide(np, cn, ci, d));
        }
        else
        {
            history.Push(Snap());
            StartCoroutine(Slide(np, Vector2Int.zero, -1, d));
        }
        player = np;
        moves++;
    }

    IEnumerator Slide(Vector2Int playerTo, Vector2Int crateTo, int ci, Vector2Int d)
    {
        moving = true;
        Vector3 p0 = playerObj.position, p1 = Pos(playerTo, 0.35f);
        Vector3 c0 = Vector3.zero, c1 = Vector3.zero;
        if (ci >= 0) { c0 = crateObjs[ci].position; c1 = Pos(crateTo, 0.43f); }
        const float time = 0.12f;
        for (float t = 0; t < 1f; t += Time.deltaTime / time)
        {
            float e = Mathf.SmoothStep(0, 1, t);
            Vector3 pp = Vector3.Lerp(p0, p1, e);
            pp.y += Mathf.Sin(t * Mathf.PI) * 0.12f;     // little hop
            playerObj.position = pp;
            if (ci >= 0) crateObjs[ci].position = Vector3.Lerp(c0, c1, e);
            yield return null;
        }
        playerObj.position = p1;
        if (ci >= 0) crateObjs[ci].position = c1;
        RefreshCrateColors();
        moving = false;
        CheckWin();
    }

    void CheckWin()
    {
        foreach (var c in crates) if (!targets.Contains(c)) return;
        levelDone = true;
        totalMoves += moves;
        if (levelIndex >= Levels.Length - 1) gameDone = true;
    }

    void Undo()
    {
        if (history.Count == 0 || moving) return;
        var s = history.Pop();
        player = s.player;
        for (int i = 0; i < crates.Count; i++) crates[i] = s.crates[i];
        moves = s.moves;
        playerObj.position = Pos(player, 0.35f);
        for (int i = 0; i < crates.Count; i++) crateObjs[i].position = Pos(crates[i], 0.43f);
        RefreshCrateColors();
        toast = "Undo"; toastTimer = 0.8f;
    }

    Snapshot Snap() { return new Snapshot { player = player, crates = crates.ToArray(), moves = moves }; }

    void NextLevel()
    {
        if (levelIndex < Levels.Length - 1) LoadLevel(levelIndex + 1);
    }

    // ------------------------------------------------------------------ building
    Vector3 Pos(Vector2Int g, float y) { return new Vector3(g.x, y, height - 1 - g.y); }

    void LoadLevel(int index)
    {
        StopAllCoroutines();
        if (levelRoot != null) Destroy(levelRoot.gameObject);
        levelRoot = new GameObject("Level").transform;
        levelIndex = index; moves = 0; moving = false; levelDone = false; gameDone = false;
        history.Clear(); crates.Clear(); crateObjs.Clear(); targets.Clear();

        string[] map = Levels[index];
        height = map.Length; width = 0;
        foreach (var l in map) width = Mathf.Max(width, l.Length);
        blocked = new bool[width, height];

        for (int r = 0; r < height; r++)
            for (int c = 0; c < width; c++)
            {
                char ch = c < map[r].Length ? map[r][c] : '-';
                var g = new Vector2Int(c, r);
                if (ch == '-') { blocked[c, r] = true; continue; }
                if (ch == '#') { blocked[c, r] = true; Cube("Wall", Pos(g, 0.35f), new Vector3(1f, 0.7f, 1f), matWall); continue; }

                // floor tile (checkerboard)
                Cube("Floor", Pos(g, -0.05f), new Vector3(1f, 0.1f, 1f), ((c + r) % 2 == 0) ? matFloorA : matFloorB);

                if (ch == 'T')
                {
                    targets.Add(g);
                    var t = Cube("Target", Pos(g, 0.02f), new Vector3(0.55f, 0.04f, 0.55f), matTarget);
                    Destroy(t.GetComponent<Collider>());
                }
                if (ch == 'B')
                {
                    crates.Add(g);
                    var cr = Cube("Crate", Pos(g, 0.43f), new Vector3(0.86f, 0.86f, 0.86f), matCrate);
                    crateObjs.Add(cr.transform);
                }
                if (ch == 'P') player = g;
            }

        var pl = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        pl.name = "Player"; pl.transform.SetParent(levelRoot);
        pl.transform.position = Pos(player, 0.35f);
        pl.transform.localScale = new Vector3(0.7f, 0.7f, 0.7f);
        pl.GetComponent<Renderer>().sharedMaterial = matPlayer;
        Destroy(pl.GetComponent<Collider>());
        playerObj = pl.transform;

        RefreshCrateColors();
        FrameCamera();
    }

    GameObject Cube(string name, Vector3 pos, Vector3 scale, Material m)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name; go.transform.SetParent(levelRoot);
        go.transform.position = pos; go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = m;
        Destroy(go.GetComponent<Collider>());
        return go;
    }

    void RefreshCrateColors()
    {
        for (int i = 0; i < crates.Count; i++)
            crateObjs[i].GetComponent<Renderer>().sharedMaterial = targets.Contains(crates[i]) ? matCrateDone : matCrate;
    }

    void FrameCamera()
    {
        var cam = Camera.main;
        if (cam == null) return;
        Vector3 center = new Vector3((width - 1) / 2f, 0f, (height - 1) / 2f);
        float size = Mathf.Max(width, height * 1.6f) + 3f;
        cam.fieldOfView = 45f;
        cam.transform.position = center + new Vector3(0f, size * 0.95f, -size * 0.22f);
        cam.transform.LookAt(center);
    }

    // ------------------------------------------------------------------ UI
    void OnGUI()
    {
        var big = new GUIStyle(GUI.skin.label) { fontSize = 28, fontStyle = FontStyle.Bold };
        big.normal.textColor = Color.white;
        var mid = new GUIStyle(big) { fontSize = 20, alignment = TextAnchor.UpperCenter };
        var right = new GUIStyle(big) { alignment = TextAnchor.UpperRight };
        GUI.skin.button.fontSize = 22;

        GUI.Label(new Rect(20, 12, 500, 40), "Level " + (levelIndex + 1) + " / " + Levels.Length, big);
        GUI.Label(new Rect(20, 50, 500, 40), "Moves: " + moves + "   (best possible: " + Par[levelIndex] + ")", mid.Left());
        GUI.Label(new Rect(Screen.width - 520, 12, 500, 40), "Crates: " + CratesDone() + " / " + crates.Count, right);
        GUI.Label(new Rect(0, Screen.height - 50, Screen.width, 40),
                  "Push every crate onto a cyan target     WASD / arrows = move     Z = undo     R = restart", mid);
        if (toast != "") GUI.Label(new Rect(0, 90, Screen.width, 40), toast, mid);

        if (!levelDone)
        {
            if (GUI.Button(new Rect(Screen.width - 330, 60, 150, 44), "Undo (Z)")) Undo();
            if (GUI.Button(new Rect(Screen.width - 170, 60, 150, 44), "Restart (R)")) LoadLevel(levelIndex);
            return;
        }

        float w = 440, h = 270, x = (Screen.width - w) / 2, y = (Screen.height - h) / 2;
        var box = new GUIStyle(GUI.skin.box) { fontSize = 32, fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperCenter };
        var c = new GUIStyle(big) { alignment = TextAnchor.UpperCenter, fontSize = 24 };
        if (gameDone)
        {
            GUI.Box(new Rect(x, y, w, h), "ALL LEVELS SOLVED!", box);
            GUI.Label(new Rect(x, y + 70, w, 40), "Total moves: " + totalMoves, c);
            if (GUI.Button(new Rect(x + 60, y + 160, w - 120, 56), "Play Again")) { totalMoves = 0; LoadLevel(0); }
        }
        else
        {
            GUI.Box(new Rect(x, y, w, h), "LEVEL COMPLETE!", box);
            string rating = moves <= Par[levelIndex] ? "Perfect!" : "Can you do it in " + Par[levelIndex] + "?";
            GUI.Label(new Rect(x, y + 70, w, 40), "Moves: " + moves, c);
            GUI.Label(new Rect(x, y + 105, w, 40), rating, c);
            if (GUI.Button(new Rect(x + 60, y + 170, w - 120, 56), "Next Level (Enter)")) NextLevel();
        }
    }

    int CratesDone() { int n = 0; foreach (var c in crates) if (targets.Contains(c)) n++; return n; }
}

static class GUIStyleExt
{
    public static GUIStyle Left(this GUIStyle s) { return new GUIStyle(s) { alignment = TextAnchor.UpperLeft }; }
}
