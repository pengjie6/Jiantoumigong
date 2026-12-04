using System.Collections.Generic;
using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// PLAY MODE painter for Game view:
/// - Press/click on a Dot, drag across neighboring Dots (turns allowed), release to spawn an ArrowLine.
/// - Live preview via LineRenderer (optional).
/// - Mouse + single touch supported.
/// - Editor-only: buttons to save the painted arrows or the grid as prefabs under Assets/Prefabs.
/// </summary>
namespace MultiTechStudio.EscapeGame
{
    public class ArrowLineRuntimePainterL : MonoBehaviour
    {
        [Header("Refs")]
        public GridManager grid;                 // assign your GridManager (auto-fills if left empty)
        public GameObject arrowLinePrefab;       // prefab with LineRenderer + EdgeCollider2D + ArrowLine
        public LineRenderer previewLine;         // optional, for live preview
        public Camera gameCamera;                // assign your main camera here if Camera.main is null

        [Header("Picking")]
        public float pickRadius = 0.45f;         // world units for nearest-dot snapping

        [Header("Preview Style")]
        public int previewSortingOrder = 1000;
        public float previewWidth = 0.12f;

        // ---- runtime state ----
        Camera cam;
        bool dragging;
        readonly List<Dot> path = new();         // full path including start & all turns
        Dot lastDot;
        readonly List<ArrowLine> createdArrows = new();  // track arrows for undo

#if UNITY_EDITOR
        string status;
#endif
        void Awake()
        {
            cam = gameCamera != null ? gameCamera : Camera.main;
            if (!grid) grid = GridManager.I;

            if (previewLine)
            {
                previewLine.positionCount = 0;
                previewLine.sortingOrder = previewSortingOrder;
                previewLine.startWidth = previewWidth;
                previewLine.endWidth = previewWidth;
                previewLine.useWorldSpace = true;
            }
        }

        void Update()
        {
            if (!GameMode.IsDraw)
            { // disable painting in Play
                if (previewLine) previewLine.positionCount = 0;
                dragging = false;
                return;
            }
            // live status
#if UNITY_EDITOR
            status = $"cam={(cam ? cam.name : "NULL")} grid={(grid ? grid.name : "NULL")} dotsZ={(grid ? grid.dotsPlaneZ : 0):0.00} prefabOK={(arrowLinePrefab ? arrowLinePrefab.GetComponent<ArrowLine>() != null : false)} pathN={path.Count} dragging={dragging}";
#endif

            if (!cam || !grid || !arrowLinePrefab) return;

            if (PointerDownThisFrame())
            {
                var w = PointerWorld();
                var start = grid.GetNearestDotFromWorld(w, pickRadius);
#if UNITY_EDITOR
                status += $" | down @ {w} start={(start ? start.name : "NULL")}";
#endif
                if (start != null)
                {
                    dragging = true;
                    path.Clear();
                    path.Add(start);
                    lastDot = start;
                    UpdatePreview();
                }
            }

            if (dragging && PointerHeld())
            {
                var w = PointerWorld();
                var near = grid.GetNearestDotFromWorld(w, pickRadius);

                if (near && near != lastDot && IsCardinalNeighbour(lastDot.G, near.G))
                {
                    // A) allow immediate backtrack (undo last step)
                    if (path.Count >= 2 && near == path[path.Count - 2])
                    {
                        path.RemoveAt(path.Count - 1);
                        lastDot = path[path.Count - 1];
                        UpdatePreview();
                        return;
                    }

                    // B) BLOCK if 'near' is already somewhere in the path (prevent self-overlap/loops)
                    // (We’ve already handled the one-step backtrack above.)
                    if (path.Contains(near)) return;

                    // C) BLOCK if 'near' is occupied by another arrow
                    if (near.occupant != null) return;

                    // D) Safe to extend
                    path.Add(near);
                    lastDot = near;
                    UpdatePreview();
                }
            }


            if (dragging && PointerUpThisFrame())
            {
#if UNITY_EDITOR
                status += " | up";
#endif
                CommitArrowLine();
                dragging = false;
                path.Clear();
                UpdatePreview();
            }
        }

        // ---------------- Commit & Preview ----------------
        /// <summary>
        /// Instantiates a new arrow line from the current path after validating occupancy and loops.
        /// </summary>
        void CommitArrowLine()
        {
            if (!arrowLinePrefab || path.Count < 2) return;

            var clean = new List<Dot>(path.Count);
            var seen = new HashSet<Dot>();

            for (int i = 0; i < path.Count; i++)
            {
                var d = path[i];

                // Stop before first occupied-by-other
                if (d.occupant != null) break;

                // Stop before first repeat (prevents loops/self-overlap)
                if (seen.Contains(d)) break;

                clean.Add(d);
                seen.Add(d);
            }

            if (clean.Count < 2) return;

            var go = Instantiate(arrowLinePrefab);
            // keep the object tidy at z = -1 (ArrowLine also forces points to -1)
            var p = go.transform.position; p.z = -1f; go.transform.position = p;

            var al = go.GetComponent<ArrowLine>();
            al.nodes = clean;
            al.zOffset = -1f;
            al.occupyAllNodes = true;
            al.SyncVisualImmediate();

            // claim head (ArrowLine.Start will claim the rest if needed)
            var head = al.CurrentHead;
            if (head && head.occupant == null) head.occupant = al;

            // track for undo
            createdArrows.Add(al);
        }



        /// <summary>
        /// Updates the in-scene preview line so designers can see the current stroke while painting.
        /// </summary>
        void UpdatePreview()
        {
            if (!previewLine) return;

            if (path.Count < 1)
            {
                previewLine.positionCount = 0;
                return;
            }

            previewLine.positionCount = path.Count;
            for (int i = 0; i < path.Count; i++)
                previewLine.SetPosition(i, path[i].transform.position);
        }

        /// <summary>
        /// Removes the most recently placed arrow line and frees any occupied dots.
        /// </summary>
        void UndoLastArrow()
        {
            if (createdArrows.Count == 0)
            {
                Debug.Log("No arrows to undo.");
                return;
            }

            // Get the last arrow
            int lastIndex = createdArrows.Count - 1;
            var arrow = createdArrows[lastIndex];

            if (arrow != null)
            {
                // Release all nodes occupied by this arrow
                if (arrow.nodes != null)
                {
                    foreach (var dot in arrow.nodes)
                    {
                        if (dot && dot.occupant == arrow)
                        {
                            dot.occupant = null;
                        }
                    }
                }

                // Destroy the arrow GameObject
                Destroy(arrow.gameObject);
            }

            // Remove from tracking list
            createdArrows.RemoveAt(lastIndex);
            Debug.Log($"Undone last arrow. {createdArrows.Count} arrows remaining.");
        }

        // ---------------- Helpers ----------------
        /// <summary>
        /// Returns true if the second grid coordinate is horizontally or vertically adjacent to the first.
        /// </summary>
        bool IsCardinalNeighbour(Vector2Int a, Vector2Int b)
        {
            var d = b - a;
            return (Mathf.Abs(d.x) == 1 && d.y == 0) || (Mathf.Abs(d.y) == 1 && d.x == 0);
        }

        bool PointerDownThisFrame()
        {
            if (Input.touchCount > 0) return Input.GetTouch(0).phase == TouchPhase.Began;
            return Input.GetMouseButtonDown(0);
        }
        bool PointerHeld()
        {
            if (Input.touchCount > 0)
            {
                var ph = Input.GetTouch(0).phase;
                return ph == TouchPhase.Moved || ph == TouchPhase.Stationary;
            }
            return Input.GetMouseButton(0);
        }
        bool PointerUpThisFrame()
        {
            if (Input.touchCount > 0)
            {
                var ph = Input.GetTouch(0).phase;
                return ph == TouchPhase.Ended || ph == TouchPhase.Canceled;
            }
            return Input.GetMouseButtonUp(0);
        }

        /// <summary>
        /// Converts the active pointer position into world space aligned with the grid plane.
        /// </summary>
        Vector3 PointerWorld()
        {
            Vector3 s = (Input.touchCount > 0) ? (Vector3)Input.GetTouch(0).position : Input.mousePosition;
            var w = cam ? cam.ScreenToWorldPoint(s) : s;
            w.z = grid ? grid.dotsPlaneZ : 0f; // project to grid plane
            return w;
        }

        // ---------------- Editor-only SAVE buttons (show in Play mode Game view) ----------------
#if UNITY_EDITOR
        [Header("Editor Save (Play Mode)")]
        public string levelAssetName = "New Level";  // Leave empty to use scene name

        void OnGUI()
        {
            // Draw simple UI in Game view (Editor only)
            const float pad = 10f;
            const float gap = 20f; // Gap between left and right boxes
            const float boxWidth = 280f;
            const float boxHeight = 120f;
            const float statusBoxWidth = 500f;
            const float statusBoxHeight = 60f;

            // Left side GUI box
            float leftX = pad;
            GUILayout.BeginArea(new Rect(leftX, pad, boxWidth, boxHeight), GUI.skin.box);
            GUILayout.Label("Runtime Painter (Editor Only Save)");

            // Undo button
            GUILayout.BeginHorizontal();
            GUI.enabled = createdArrows.Count > 0;
            if (GUILayout.Button($"↶ Undo ({createdArrows.Count})"))
                UndoLastArrow();
            GUI.enabled = true;
            GUILayout.EndHorizontal();

            if (GUILayout.Button("💾 Save Arrows as Level Asset"))
                SaveArrowsAsLevel();

            GUILayout.EndArea();

            // Right side GUI - Status label in a box
            // Position it after the left box with a gap, but ensure it doesn't go off-screen
            float rightX = leftX + boxWidth + gap;
            float maxRightX = Screen.width - statusBoxWidth - pad;
            // Use the smaller value to ensure it doesn't overlap and doesn't go off-screen
            rightX = Mathf.Min(rightX, maxRightX);
            
            GUILayout.BeginArea(new Rect(rightX, pad, statusBoxWidth, statusBoxHeight), GUI.skin.box);
            GUILayout.Label("Status:");
            GUILayout.Label(status);
            GUILayout.EndArea();
        }

        /// <summary>
        /// Ensures the provided Unity project folder path exists, creating any missing segments.
        /// </summary>
        void EnsureFolderExists(string folder)
        {
            if (!AssetDatabase.IsValidFolder(folder))
            {
                // Create nested folders if needed
                var parts = folder.Split('/');
                string cur = parts[0];
                for (int i = 1; i < parts.Length; i++)
                {
                    string next = cur + "/" + parts[i];
                    if (!AssetDatabase.IsValidFolder(next))
                        AssetDatabase.CreateFolder(cur, parts[i]);
                    cur = next;
                }
            }
        }

        /// <summary>
        /// Serialises all active arrow lines into a reusable level asset for the editor workflow.
        /// </summary>
        public void SaveArrowsAsLevel()
        {
            string levelsFolderPath = "Assets/MultiTech Studio/Escape Game/Levels";
            EnsureFolderExists(levelsFolderPath);

            // Collect all ArrowLine instances in scene
            var arrows = FindObjectsByType<ArrowLine>(FindObjectsSortMode.None);
            if (arrows.Length == 0)
            {
                Debug.LogWarning("No ArrowLine objects to save.");
                return;
            }

            if (!grid)
            {
                Debug.LogWarning("No GridManager assigned.");
                return;
            }

            // Determine level name
            string levelName = string.IsNullOrEmpty(levelAssetName)
                ? UnityEngine.SceneManagement.SceneManager.GetActiveScene().name
                : levelAssetName;

            string assetPath = $"{levelsFolderPath}/{levelName}.asset";

            LevelAsset levelAsset = AssetDatabase.LoadAssetAtPath<LevelAsset>(assetPath);
            if (levelAsset == null)
            {
                levelAsset = ScriptableObject.CreateInstance<LevelAsset>();
                AssetDatabase.CreateAsset(levelAsset, assetPath);
            }

            // Populate level name
            levelAsset.levelName = levelName;

            // Capture camera size
            var mainCam = Camera.main;
            if (mainCam != null && mainCam.orthographic)
            {
                levelAsset.camSize = mainCam.orthographicSize;
            }
            else
            {
                Debug.LogWarning("Main Camera not found or not orthographic. Using default camSize.");
            }

            // Populate grid data
            levelAsset.grid = new GridDef
            {
                width = grid.width,
                height = grid.height,
                spacing = grid.spacing,
                origin = grid.origin
            };

            // Populate arrows data
            levelAsset.arrows.Clear();
            int totalPathPoints = 0;

            foreach (var arrow in arrows)
            {
                if (arrow.nodes == null || arrow.nodes.Count == 0) continue;

                var arrowDef = new ArrowLineDef
                {
                    path = new List<Vector2Int>(),
                    stepTime = arrow.stepTime,
                    zOffset = arrow.zOffset,
                    occupyAllNodes = arrow.occupyAllNodes,
                    headZ = arrow.headZ,
                    lineColor = GetLineColor(arrow),
                    hitColor = arrow.hitColor,
                    startIndex = arrow.StartIndexPublic
                };

                // Convert Dot list to Vector2Int grid coordinates
                foreach (var dot in arrow.nodes)
                {
                    if (dot != null)
                    {
                        arrowDef.path.Add(dot.G);
                    }
                }

                totalPathPoints += arrowDef.path.Count;
                levelAsset.arrows.Add(arrowDef);
            }

            // Populate meta info
            levelAsset.arrowCount = levelAsset.arrows.Count;
            levelAsset.dotsCount = grid.width * grid.height;
            levelAsset.totalPathPoints = totalPathPoints;

            // Save the asset
            EditorUtility.SetDirty(levelAsset);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"Saved level asset at: {assetPath}");
            Selection.activeObject = levelAsset;
        }

        // Helper method to get line color from ArrowLine
        /// <summary>
        /// Retrieves the primary colour from the line renderer attached to the supplied arrow.
        /// </summary>
        private Color GetLineColor(ArrowLine arrow)
        {
            var lr = arrow.GetComponent<LineRenderer>();
            if (lr != null)
            {
                if (lr.material.HasProperty("_Color"))
                    return lr.material.color;
                else
                    return lr.startColor;
            }
            return Color.black;
        }
#endif
    }
}
//电子邮件puhalskijsemen@gmail.com
//源码网站 开vpn全局模式打开 https://web3incubators.com/
//电报https://t.me/gamecode999
//网页客服 https://web3incubators.com/kefu.html
