using UnityEditor;
using UnityEngine;

namespace Cadence.Editor
{
    /// <summary>
    /// Simple in-Unity AnimationClip trimmer and retimer for creating derivative .anim assets
    /// without leaving the Editor (trim start/end seconds, adjust playback speed, toggle looping).
    /// Open via Tools &gt; Cadence &gt; Clip Trimmer &amp; Retimer.
    /// </summary>
    public class CadenceClipTrimmerWindow : EditorWindow
    {
        private AnimationClip sourceClip;
        private float startTime;
        private float endTime = 1f;
        private float speedMultiplier = 1f;
        private bool loopTime;
        private string outputName = "";

        [MenuItem("Tools/Cadence/Clip Trimmer & Retimer", false, 20)]
        public static void Open()
        {
            var window = GetWindow<CadenceClipTrimmerWindow>("Clip Trimmer");
            window.minSize = new Vector2(340f, 250f);
            window.Show();
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("Cadence Clip Trimmer & Retimer", EditorStyles.boldLabel);
            EditorGUI.BeginChangeCheck();
            sourceClip = (AnimationClip)EditorGUILayout.ObjectField("Source Clip", sourceClip, typeof(AnimationClip), false);
            if (EditorGUI.EndChangeCheck() && sourceClip != null)
            {
                startTime = 0f;
                endTime = sourceClip.length;
                outputName = $"{sourceClip.name}_Trimmed";
            }

            if (sourceClip == null)
            {
                EditorGUILayout.HelpBox("Assign an AnimationClip to trim, retime, and save a derivative .anim asset.", MessageType.Info);
                return;
            }

            float length = Mathf.Max(0.01f, sourceClip.length);
            EditorGUILayout.LabelField($"Source Length: {length:0.000}s @ {sourceClip.frameRate:0.##} fps");
            EditorGUILayout.MinMaxSlider("Trim Range (s)", ref startTime, ref endTime, 0f, length);
            startTime = EditorGUILayout.FloatField("Start Time (s)", Mathf.Clamp(startTime, 0f, length));
            endTime = EditorGUILayout.FloatField("End Time (s)", Mathf.Clamp(endTime, startTime + 0.01f, length));
            speedMultiplier = EditorGUILayout.Slider("Speed Multiplier", speedMultiplier, 0.1f, 3f);
            loopTime = EditorGUILayout.Toggle("Loop Time", loopTime);
            outputName = EditorGUILayout.TextField("Output Name", outputName);

            EditorGUILayout.Space(8);
            if (GUILayout.Button("Save Derivative .anim Asset", GUILayout.Height(28)))
            {
                ExportTrimmedClip();
            }
        }

        private void ExportTrimmedClip()
        {
            string defaultName = string.IsNullOrWhiteSpace(outputName) ? $"{sourceClip.name}_Trimmed" : outputName;
            string path = EditorUtility.SaveFilePanelInProject(
                "Save Trimmed AnimationClip",
                defaultName,
                "anim",
                "Choose where to save the trimmed AnimationClip.");
            if (string.IsNullOrEmpty(path)) return;

            var result = new AnimationClip
            {
                name = defaultName,
                frameRate = sourceClip.frameRate
            };

            float speed = Mathf.Max(0.05f, speedMultiplier);
            float duration = Mathf.Max(0.01f, (endTime - startTime) / speed);

            foreach (var binding in AnimationUtility.GetCurveBindings(sourceClip))
            {
                AnimationCurve srcCurve = AnimationUtility.GetEditorCurve(sourceClip, binding);
                if (srcCurve == null) continue;

                var dstCurve = new AnimationCurve();
                int sampleCount = Mathf.Max(2, Mathf.CeilToInt(duration * sourceClip.frameRate) + 1);
                for (int i = 0; i < sampleCount; i++)
                {
                    float tOut = Mathf.Min(duration, i / sourceClip.frameRate);
                    float tIn = Mathf.Clamp(startTime + tOut * speed, startTime, endTime);
                    dstCurve.AddKey(tOut, srcCurve.Evaluate(tIn));
                }

                AnimationUtility.SetEditorCurve(result, binding, dstCurve);
            }

            var settings = AnimationUtility.GetAnimationClipSettings(result);
            settings.loopTime = loopTime;
            settings.startTime = 0f;
            settings.stopTime = duration;
            AnimationUtility.SetAnimationClipSettings(result, settings);

            AssetDatabase.CreateAsset(result, path);
            AssetDatabase.SaveAssets();
            Selection.activeObject = result;
            EditorGUIUtility.PingObject(result);
        }
    }
}
