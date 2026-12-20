using UnityEditor;
using UnityEngine;

namespace Cadence.Editor
{
    /// <summary>
    /// Hierarchy &amp; GameObject menu shortcuts for creating Cadence characters and traversal surfaces.
    /// </summary>
    public static class CadenceMenuItems
    {
        [MenuItem("GameObject/Cadence/Add Character Setup to Selected", false, 10)]
        public static void AddCharacterSetupToSelected()
        {
            var go = Selection.activeGameObject;
            if (go == null)
            {
                go = new GameObject("CadenceCharacter");
                Undo.RegisterCreatedObjectUndo(go, "Create CadenceCharacter");
                Selection.activeGameObject = go;
            }

            // Only add Animator on root if no child model (e.g., Vex_Model) already owns one.
            if (go.GetComponentInChildren<Animator>() == null) Undo.AddComponent<Animator>(go);
            if (go.GetComponent<CapsuleCollider>() == null) Undo.AddComponent<CapsuleCollider>(go);

            // A collider moved by transform without a Rigidbody is treated as a static collider that
            // is rebuilt every move (slow, and no trigger events). A kinematic Rigidbody avoids both.
            var rb = go.GetComponent<Rigidbody>();
            if (rb == null) rb = Undo.AddComponent<Rigidbody>(go);
            rb.isKinematic = true;
            rb.useGravity = false;
            if (go.GetComponent<CadenceAnimator>() == null) Undo.AddComponent<CadenceAnimator>(go);
            if (go.GetComponent<CadenceKinematicMotor>() == null) Undo.AddComponent<CadenceKinematicMotor>(go);
            if (go.GetComponent<CadenceInputReader>() == null) Undo.AddComponent<CadenceInputReader>(go);
            if (go.GetComponent<CadenceFootIK>() == null) Undo.AddComponent<CadenceFootIK>(go);
            if (go.GetComponent<CadenceWallSensor>() == null) Undo.AddComponent<CadenceWallSensor>(go);
            if (go.GetComponent<CadenceProceduralParkour>() == null) Undo.AddComponent<CadenceProceduralParkour>(go);
            if (go.GetComponent<CadenceCharacterController>() == null) Undo.AddComponent<CadenceCharacterController>(go);
        }

        [MenuItem("GameObject/Cadence/Create 3rd-Person Orbit Camera", false, 11)]
        public static void CreateOrbitCamera()
        {
            var cam = Camera.main;
            GameObject go;
            if (cam != null)
            {
                go = cam.gameObject;
            }
            else
            {
                go = new GameObject("Cadence Orbit Camera");
                Undo.RegisterCreatedObjectUndo(go, "Create Cadence Orbit Camera");
                Undo.AddComponent<Camera>(go);
                go.tag = "MainCamera";
            }

            if (go.GetComponent<CadenceOrbitCamera>() == null)
            {
                Undo.AddComponent<CadenceOrbitCamera>(go);
            }
            Selection.activeGameObject = go;
        }

        [MenuItem("GameObject/Cadence/Traversal Surfaces/Wall-Run Wall", false, 20)]
        public static void CreateWallRunWall()
        {
            var go = CreatePrimitiveSurface("WallRun_Wall", new Vector3(0.4f, 4f, 12f), new Vector3(0f, 2f, 0f));
            var surf = go.GetComponent<CadenceSurface>();
            surf.surfaceTag = "WallRun";
            surf.wallRunnable = true;
            surf.slideSurface = false;
        }

        [MenuItem("GameObject/Cadence/Traversal Surfaces/Climbable Wall", false, 21)]
        public static void CreateClimbWall()
        {
            var go = CreatePrimitiveSurface("Climbable_Wall", new Vector3(4f, 5f, 0.5f), new Vector3(0f, 2.5f, 0f));
            var surf = go.GetComponent<CadenceSurface>();
            surf.surfaceTag = "Climb";
            surf.climbable = true;
            surf.slideSurface = false;
        }

        [MenuItem("GameObject/Cadence/Traversal Surfaces/Vault Obstacle", false, 22)]
        public static void CreateVaultBox()
        {
            var go = CreatePrimitiveSurface("Vault_Box", new Vector3(3f, 1.0f, 0.8f), new Vector3(0f, 0.5f, 0f));
            var surf = go.GetComponent<CadenceSurface>();
            surf.surfaceTag = "Vault";
            surf.vaultable = true;
        }

        [MenuItem("GameObject/Cadence/Traversal Surfaces/Crawl Tunnel", false, 23)]
        public static void CreateCrawlTunnel()
        {
            var root = new GameObject("Crawl_Tunnel");
            Undo.RegisterCreatedObjectUndo(root, "Create Crawl Tunnel");

            var ceiling = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ceiling.name = "Tunnel_Ceiling";
            ceiling.transform.SetParent(root.transform, false);
            ceiling.transform.localPosition = new Vector3(0f, 1.35f, 0f);
            ceiling.transform.localScale = new Vector3(3f, 0.4f, 6f);
            var surf = ceiling.AddComponent<CadenceSurface>();
            surf.surfaceTag = "Crawl";
            surf.crawlable = true;

            Selection.activeGameObject = root;
        }

        [MenuItem("GameObject/Cadence/Traversal Surfaces/Slide Ramp", false, 24)]
        public static void CreateSlideRamp()
        {
            var go = CreatePrimitiveSurface("Slide_Ramp", new Vector3(4f, 0.35f, 10f), new Vector3(0f, 1.5f, 0f));
            go.transform.localRotation = Quaternion.Euler(20f, 0f, 0f);
            var surf = go.GetComponent<CadenceSurface>();
            surf.surfaceTag = "SlideRamp";
            surf.slideSurface = true;
            surf.slideSpeedMultiplier = 1.45f;
            surf.frictionMultiplier = 0.35f;
        }

        private static GameObject CreatePrimitiveSurface(string name, Vector3 scale, Vector3 pos)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Undo.RegisterCreatedObjectUndo(go, $"Create {name}");
            go.transform.position = pos;
            go.transform.localScale = scale;
            go.AddComponent<CadenceSurface>();
            Selection.activeGameObject = go;
            return go;
        }
    }
}
