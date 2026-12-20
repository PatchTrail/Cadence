using UnityEditor;
using UnityEngine;

namespace Cadence.Editor
{
    /// <summary>
    /// Central Cadence setup, playground generator, and live Play Mode animation/traversal debugger.
    /// Open via Tools &gt; Cadence &gt; Setup &amp; Live Debugger.
    /// </summary>
    public class CadenceSetupWindow : EditorWindow
    {
        private Vector2 scrollPos;
        private CadenceCharacterController watchedController;

        [MenuItem("Tools/Cadence/Setup & Live Debugger", false, 10)]
        public static void Open()
        {
            var window = GetWindow<CadenceSetupWindow>("Cadence Studio");
            window.minSize = new Vector2(380f, 460f);
            window.Show();
        }

        private void OnInspectorUpdate()
        {
            if (Application.isPlaying)
            {
                Repaint();
            }
        }

        private void OnGUI()
        {
            scrollPos = EditorGUILayout.BeginScrollView(scrollPos);

            EditorGUILayout.LabelField("Cadence — Unity 6.7", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Clean-room Playables animation, BodyRegion masking, zero snap-back root motion, " +
                "surface-tagged traversal, and Foot IK toolkit.",
                MessageType.Info);

            EditorGUILayout.Space(6);
            DrawSetupSection();

            EditorGUILayout.Space(6);
            DrawPlaygroundSection();

            EditorGUILayout.Space(6);
            DrawLiveDebuggerSection();

            EditorGUILayout.Space(6);
            DrawSceneCountsSection();

            EditorGUILayout.EndScrollView();
        }

        private void DrawSetupSection()
        {
            EditorGUILayout.LabelField("Quick Setup", EditorStyles.boldLabel);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                string label = Selection.activeGameObject != null
                    ? $"Attach Full Cadence Rig to '{Selection.activeGameObject.name}'"
                    : "Create New Cadence Character";
                if (GUILayout.Button(label, GUILayout.Height(26)))
                {
                    CadenceMenuItems.AddCharacterSetupToSelected();
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Add 3rd-Person Orbit Camera")) CadenceMenuItems.CreateOrbitCamera();
                    if (GUILayout.Button("New Surface Profile")) CreateSurfaceProfileAsset();
                    if (GUILayout.Button("Open Clip Trimmer")) CadenceClipTrimmerWindow.Open();
                }

                EditorGUILayout.Space(4);
                EditorGUILayout.LabelField("Tag Selected Geometry As:", EditorStyles.miniBoldLabel);
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("WallRun")) TagSelectedSurface(wallRun: true);
                    if (GUILayout.Button("Climb")) TagSelectedSurface(climb: true);
                    if (GUILayout.Button("Vault")) TagSelectedSurface(vault: true);
                    if (GUILayout.Button("Crawl")) TagSelectedSurface(crawl: true);
                    if (GUILayout.Button("Slide")) TagSelectedSurface(slide: true);
                }
            }
        }

        private void DrawPlaygroundSection()
        {
            EditorGUILayout.LabelField("Test Course Generator", EditorStyles.boldLabel);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.HelpBox(
                    "Spawns a greybox traversal playground (floor, wall-run corridor, climbable wall, " +
                    "vault obstacle, low crawl tunnel, and slide ramp) using Unity primitives.",
                    MessageType.None);
                if (GUILayout.Button("Generate Greybox Traversal Playground", GUILayout.Height(26)))
                {
                    GeneratePlayground();
                }
            }
        }

        private void DrawLiveDebuggerSection()
        {
            EditorGUILayout.LabelField("Live Play Mode Debugger", EditorStyles.boldLabel);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                watchedController = (CadenceCharacterController)EditorGUILayout.ObjectField(
                    "Target Character",
                    watchedController,
                    typeof(CadenceCharacterController),
                    true);

                if (!Application.isPlaying)
                {
                    EditorGUILayout.LabelField("Enter Play Mode to inspect live animation layers, root motion weight, and wall state.");
                    return;
                }

                if (watchedController == null)
                {
                    watchedController = FindAnyObjectByType<CadenceCharacterController>(FindObjectsInactive.Exclude);
                }

                if (watchedController == null)
                {
                    EditorGUILayout.LabelField("No active CadenceCharacterController in the scene.");
                    return;
                }

                var anim = watchedController.GetComponent<CadenceAnimator>();
                var motor = watchedController.GetComponent<CadenceKinematicMotor>();

                EditorGUILayout.LabelField($"Move State: {watchedController.MoveState}");
                EditorGUILayout.LabelField($"Grounded: {watchedController.IsGrounded}   |   Speed: {watchedController.WorldVelocity.magnitude:0.00} m/s");
                EditorGUILayout.LabelField($"Wall Lean: {watchedController.WallLeanAngle:0.0}°   |   Slide Tilt: {watchedController.SlideTilt:0.0}°");
                if (watchedController.CurrentTarget != null)
                {
                    var tgt = watchedController.CurrentTarget;
                    EditorGUILayout.LabelField($"Target: {tgt.gameObject.name} [{tgt.kind}] ({watchedController.TargetDistance:0.0} m)");
                }
                if (motor != null)
                {
                    EditorGUILayout.LabelField($"Capsule Height: {motor.CurrentHeight:0.00} m");
                }

                if (anim != null)
                {
                    EditorGUILayout.LabelField($"Root Motion Weight: {anim.CurrentRootMotionWeight:0.00}");
                    EditorGUILayout.Space(4);
                    EditorGUILayout.LabelField("Active Layers:", EditorStyles.miniBoldLabel);
                    foreach (var layer in anim.Layers)
                    {
                        string clipName = layer.ActiveClip != null ? layer.ActiveClip.name : "(none)";
                        EditorGUILayout.LabelField(
                            $"  [{layer.Index}] {layer.Name} | w={layer.LayerWeight:0.00} | {clipName} ({layer.NormalizedTime * 100f:0}%) | {layer.ActivePriority}");
                    }
                }
            }
        }

        private void DrawSceneCountsSection()
        {
            EditorGUILayout.LabelField("Scene Overview", EditorStyles.boldLabel);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                int chars = FindObjectsByType<CadenceCharacterController>(FindObjectsInactive.Include).Length;
                int surfaces = FindObjectsByType<CadenceSurface>(FindObjectsInactive.Include).Length;
                EditorGUILayout.LabelField($"Characters: {chars}   |   Tagged Surfaces: {surfaces}");
            }
        }

        private static void TagSelectedSurface(
            bool wallRun = false,
            bool climb = false,
            bool crawl = false,
            bool vault = false,
            bool slide = false)
        {
            foreach (var go in Selection.gameObjects)
            {
                if (go == null) continue;
                var surf = go.GetComponent<CadenceSurface>();
                if (surf == null) surf = Undo.AddComponent<CadenceSurface>(go);
                else Undo.RecordObject(surf, "Tag CadenceSurface");

                surf.wallRunnable = wallRun;
                surf.climbable = climb;
                surf.crawlable = crawl;
                surf.vaultable = vault;
                surf.slideSurface = slide;
            }
        }

        private static void CreateSurfaceProfileAsset()
        {
            string path = EditorUtility.SaveFilePanelInProject(
                "Create Surface Profile",
                "SurfaceProfile",
                "asset",
                "Choose where to save the CadenceSurfaceProfile asset.");
            if (string.IsNullOrEmpty(path)) return;

            var asset = CreateInstance<CadenceSurfaceProfile>();
            AssetDatabase.CreateAsset(asset, path);
            AssetDatabase.SaveAssets();
            Selection.activeObject = asset;
            EditorGUIUtility.PingObject(asset);
        }

        private static void GeneratePlayground()
        {
            var root = new GameObject("Cadence_Traversal_Playground");
            Undo.RegisterCreatedObjectUndo(root, "Generate Cadence Playground");

            // Main floor
            MakeBox(root.transform, "Floor", new Vector3(0f, -0.5f, 10f), new Vector3(36f, 1f, 50f), Quaternion.identity, false, false, false, false, true);

            // Side-by-side wall-run corridor
            MakeBox(root.transform, "WallRun_Left", new Vector3(-3.5f, 2f, 10f), new Vector3(0.5f, 4f, 14f), Quaternion.identity, true, false, false, false, false);
            MakeBox(root.transform, "WallRun_Right", new Vector3(3.5f, 2f, 18f), new Vector3(0.5f, 4f, 14f), Quaternion.identity, true, false, false, false, false);

            // Climbable tower wall
            MakeBox(root.transform, "Climbable_Wall", new Vector3(9f, 2.5f, 12f), new Vector3(4f, 5f, 0.6f), Quaternion.identity, false, true, false, false, false);

            // Vault obstacle
            MakeBox(root.transform, "Vault_Block", new Vector3(-9f, 0.5f, 6f), new Vector3(4f, 1f, 0.8f), Quaternion.identity, false, false, false, true, false);

            // Low crawl tunnel ceiling
            MakeBox(root.transform, "Crawl_Ceiling", new Vector3(-9f, 1.35f, 14f), new Vector3(3.5f, 0.4f, 6f), Quaternion.identity, false, false, true, false, false);

            // Slide ramp
            var ramp = MakeBox(root.transform, "Slide_Ramp", new Vector3(9f, 1.7f, 2f), new Vector3(4f, 0.35f, 10f), Quaternion.Euler(20f, 0f, 0f), false, false, false, false, true);
            var rampSurf = ramp.GetComponent<CadenceSurface>();
            rampSurf.slideSpeedMultiplier = 1.5f;
            rampSurf.frictionMultiplier = 0.35f;

            Selection.activeGameObject = root;
        }

        private static GameObject MakeBox(
            Transform parent,
            string name,
            Vector3 position,
            Vector3 scale,
            Quaternion rotation,
            bool wallRun,
            bool climb,
            bool crawl,
            bool vault,
            bool slide)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = rotation;
            go.transform.localScale = scale;

            var surf = go.AddComponent<CadenceSurface>();
            surf.surfaceTag = name;
            surf.wallRunnable = wallRun;
            surf.climbable = climb;
            surf.crawlable = crawl;
            surf.vaultable = vault;
            surf.slideSurface = slide;
            return go;
        }
    }
}
