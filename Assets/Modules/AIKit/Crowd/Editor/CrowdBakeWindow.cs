using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace AIKit.Crowd.EditorTools
{
    /// <summary>
    /// Window > AI Kit > Crowd Bake: every <see cref="CrowdBakeProfile"/> in the project (a game's own derived profiles
    /// too) with a Bake button each, a Bake All, and the last report.
    /// </summary>
    public sealed class CrowdBakeWindow : EditorWindow
    {
        private readonly List<CrowdBakeProfile> _profiles = new();
        private CrowdBakeProfile _chosen;
        private string _report = "";
        private Vector2 _scroll;

        [MenuItem("Window/AI Kit/Crowd Bake")]
        public static void Open() => GetWindow<CrowdBakeWindow>("Crowd Bake");

        private void OnEnable() => Find();

        private void OnFocus() => Find();

        private void Find()
        {
            _profiles.Clear();
            foreach (string guid in AssetDatabase.FindAssets("t:" + nameof(CrowdBakeProfile)))
            {
                var profile = AssetDatabase.LoadAssetAtPath<CrowdBakeProfile>(AssetDatabase.GUIDToAssetPath(guid));
                if (profile != null)
                    _profiles.Add(profile);
            }
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("Vertex animation textures for GPU crowds", EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                _chosen = (CrowdBakeProfile)EditorGUILayout.ObjectField("Profile", _chosen, typeof(CrowdBakeProfile), false);
                using (new EditorGUI.DisabledScope(_chosen == null))
                    if (GUILayout.Button("Bake", GUILayout.Width(80)))
                        Bake(_chosen);
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Profiles in the project", EditorStyles.boldLabel);
            foreach (CrowdBakeProfile profile in _profiles)
            {
                if (profile == null)
                    continue;
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.ObjectField(profile, typeof(CrowdBakeProfile), false);
                    if (GUILayout.Button("Bake", GUILayout.Width(80)))
                        Bake(profile);
                }
            }

            using (new EditorGUI.DisabledScope(_profiles.Count == 0))
                if (GUILayout.Button("Bake All"))
                {
                    _report = "";
                    foreach (CrowdBakeProfile profile in _profiles)
                        if (profile != null)
                            _report += profile.Bake() + "\n";
                    Debug.Log(_report);
                }

            EditorGUILayout.Space();
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            EditorGUILayout.HelpBox(_report == "" ? "Nothing baked yet." : _report, MessageType.None);
            EditorGUILayout.EndScrollView();
        }

        private void Bake(CrowdBakeProfile profile)
        {
            _report = profile.Bake();
            Debug.Log(_report);
        }
    }
}
