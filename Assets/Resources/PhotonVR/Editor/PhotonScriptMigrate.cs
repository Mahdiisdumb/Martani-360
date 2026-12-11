#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Photon.VR.Networking;

namespace Photon.VR.EditorTools
{
    public static class PhotonComponentMigrator
    {
        [MenuItem("Tools/PhotonVR/Migrate All Photon Scripts to Custom Networking")]
        public static void MigrateAll()
        {
            int replacedCount = 0;

            // 1. Migrate all prefabs in the project
            string[] prefabGuids = AssetDatabase.FindAssets("t:Prefab");
            foreach (string guid in prefabGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                if (root == null) continue;

                bool modified = MigrateGameObjectHierarchy(root, ref replacedCount);
                if (modified)
                {
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    Debug.Log($"[PhotonMigrator] Updated prefab: {path}");
                }
                PrefabUtility.UnloadPrefabContents(root);
            }

            // 2. Migrate open scene objects
            foreach (GameObject go in UnityEngine.Object.FindObjectsOfType<GameObject>(true))
            {
                MigrateGameObjectHierarchy(go, ref replacedCount);
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[PhotonMigrator] Completed! Replaced {replacedCount} Photon networked/voice components.");
        }

        private static bool MigrateGameObjectHierarchy(GameObject root, ref int count)
        {
            bool modified = false;
            Transform[] allTransforms = root.GetComponentsInChildren<Transform>(true);

            foreach (Transform t in allTransforms)
            {
                GameObject go = t.gameObject;
                Component[] components = go.GetComponents<Component>();

                bool needsCustomTransform = false;
                bool needsCustomSpeaker = false;
                bool needsCustomRecorder = false;

                for (int i = 0; i < components.Length; i++)
                {
                    Component comp = components[i];
                    if (comp == null)
                    {
                        // Missing script (e.g., stripped PhotonTransformView, PhotonView, Speaker, Recorder)
                        if (go.name == "Speaker" && go.GetComponent<AudioSource>() != null)
                            needsCustomSpeaker = true;
                        else if (go.name.Contains("Voice"))
                            needsCustomRecorder = true;
                        else if (go.name == "Head" || go.name == "LeftHand" || go.name == "RightHand" || go.name == "Cube")
                            needsCustomTransform = true;

                        GameObjectUtility.RemoveMonoBehavioursWithMissingScript(go);
                        modified = true;
                        count++;
                        continue;
                    }

                    string fullTypeName = comp.GetType().FullName ?? "";
                    if (fullTypeName.Contains("Photon.Pun.PhotonTransformView"))
                    {
                        needsCustomTransform = true;
                        UnityEngine.Object.DestroyImmediate(comp, true);
                        modified = true;
                        count++;
                    }
                    else if (fullTypeName.Contains("Photon.Voice.Unity.Speaker"))
                    {
                        needsCustomSpeaker = true;
                        UnityEngine.Object.DestroyImmediate(comp, true);
                        modified = true;
                        count++;
                    }
                    else if (fullTypeName.Contains("Photon.Voice.Unity.Recorder") || fullTypeName.Contains("Photon.Voice.PUN.PhotonVoiceNetwork"))
                    {
                        needsCustomRecorder = true;
                        UnityEngine.Object.DestroyImmediate(comp, true);
                        modified = true;
                        count++;
                    }
                    else if (fullTypeName.Contains("Photon.Pun.PhotonView"))
                    {
                        UnityEngine.Object.DestroyImmediate(comp, true);
                        modified = true;
                        count++;
                    }
                }

                if (needsCustomTransform && go.GetComponent<CustomNetworkTransform>() == null)
                {
                    var cnt = go.AddComponent<CustomNetworkTransform>();
                    cnt.ObjectId = go.name;
                    cnt.UseLocal = true;
                    modified = true;
                }

                if (needsCustomSpeaker && go.GetComponent<CustomVoiceSpeaker>() == null)
                {
                    go.AddComponent<CustomVoiceSpeaker>();
                    modified = true;
                }

                if (needsCustomRecorder && go.GetComponent<CustomVoiceRecorder>() == null)
                {
                    go.AddComponent<CustomVoiceRecorder>();
                    modified = true;
                }
            }

            return modified;
        }
    }
}
#endif