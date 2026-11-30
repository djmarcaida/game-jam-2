using System;
using System.IO;
using KnownIssues.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace KnownIssues.Bots.EditorTools
{
    /// <summary>
    /// Renders still previews of Room 3 from the player's eye height so the design can be checked without
    /// entering Play Mode. Writes PNGs to the folder after "-room3PreviewDir" on the command line, or to
    /// Temp/Room3Previews. Does not save the scene.
    /// </summary>
    internal static class Room3Preview
    {
        const int PreviewWidth = 1280;
        const int PreviewHeight = 720;

        public static string Capture()
        {
            EditorSceneManager.OpenScene(Room3SelfCheck.SandboxPath, OpenSceneMode.Single);
            RoomController room = Object.FindAnyObjectByType<RoomController>(FindObjectsInactive.Include);
            if (room == null)
            {
                throw new InvalidOperationException("The sandbox has no room.");
            }

            string folder = OutputFolder();
            Directory.CreateDirectory(folder);

            var cameraObject = new GameObject("Room3PreviewCamera") { hideFlags = HideFlags.HideAndDontSave };
            var renderTexture = new RenderTexture(PreviewWidth, PreviewHeight, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
            {
                antiAliasing = 4,
            };
            var readback = new Texture2D(PreviewWidth, PreviewHeight, TextureFormat.RGB24, false);
            try
            {
                Camera view = cameraObject.AddComponent<Camera>();
                view.fieldOfView = 70f;
                view.nearClipPlane = 0.05f;
                view.farClipPlane = 80f;
                view.clearFlags = CameraClearFlags.SolidColor;
                view.backgroundColor = Color.black;
                view.targetTexture = renderTexture;
                EnablePostProcessing(view);

                SetBots(room, BotState.Patrol, false);
                SetPlate(room, 0f);

                // The first render after loading lacks the ambient probe; render once and discard it.
                view.Render();
                Shot(room, view, renderTexture, readback, folder, "01_entry_eye", new Vector3(0f, 1.6f, 1.5f), new Vector3(0.9f, 1.3f, 12f));
                Shot(room, view, renderTexture, readback, folder, "02_gate", new Vector3(0f, 1.6f, 3.6f), new Vector3(1.8f, 1.2f, 12f));
                Shot(room, view, renderTexture, readback, folder, "03_field", new Vector3(0.4f, 1.6f, 6.2f), new Vector3(4.6f, 0.8f, 11.5f));
                Shot(room, view, renderTexture, readback, folder, "04_lane", new Vector3(0f, 1.6f, 8.6f), new Vector3(0f, 1.6f, 16.8f));
                Shot(room, view, renderTexture, readback, folder, "05_overview", new Vector3(-6.3f, 4.6f, 4.6f), new Vector3(2.5f, 0f, 12.5f));

                SetBots(room, BotState.Chase, false);
                SetPlate(room, 1f);
                Shot(room, view, renderTexture, readback, folder, "06_entry_powered_chase", new Vector3(0f, 1.6f, 1.5f), new Vector3(0.9f, 1.3f, 12f));
                Shot(room, view, renderTexture, readback, folder, "07_lane_powered_chase", new Vector3(0f, 1.6f, 8.6f), new Vector3(0f, 1.6f, 16.8f));

                Transform botB = room.transform.Find("Bots/Bot_B");
                if (botB != null)
                {
                    SetBots(room, BotState.Patrol, false);
                    Vector3 local = room.transform.InverseTransformPoint(botB.position);
                    Shot(room, view, renderTexture, readback, folder, "08_bot_closeup", local + new Vector3(1.4f, 1.7f, 2.6f),
                        local + new Vector3(0f, 1.2f, 0f));
                    SetBots(room, BotState.Return, false);
                    Shot(room, view, renderTexture, readback, folder, "09_bot_return", local + new Vector3(1.4f, 1.7f, 2.6f),
                        local + new Vector3(0f, 1.2f, 0f));
                }
            }
            finally
            {
                RenderTexture.active = null;
                Object.DestroyImmediate(cameraObject);
                Object.DestroyImmediate(renderTexture);
                Object.DestroyImmediate(readback);
            }

            return folder;
        }

        static void Shot(RoomController room, Camera view, RenderTexture target, Texture2D readback, string folder, string shotName,
            Vector3 localEye, Vector3 localLookAt)
        {
            Vector3 eye = room.transform.TransformPoint(localEye);
            Vector3 lookAt = room.transform.TransformPoint(localLookAt);
            view.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(lookAt - eye, Vector3.up));
            view.Render();
            RenderTexture.active = target;
            readback.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            readback.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(folder, shotName + ".png"), readback.EncodeToPNG());
        }

        /// <summary>
        /// Turns on URP post-processing (the sandbox volume has bloom and tonemapping) without a compile-time
        /// reference to the URP assembly. Previews then show HDR emission the way the game does.
        /// </summary>
        static void EnablePostProcessing(Camera view)
        {
            Type dataType = Type.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime");
            if (dataType == null)
            {
                Debug.LogWarning("[Room3Builder] URP camera data type not found; previews render without post-processing.");
                return;
            }

            Component data = view.GetComponent(dataType) ?? view.gameObject.AddComponent(dataType);
            var serialized = new SerializedObject(data);
            SerializedProperty post = serialized.FindProperty("m_RenderPostProcessing");
            if (post == null)
            {
                Debug.LogWarning("[Room3Builder] URP camera data has no m_RenderPostProcessing; previews render without post-processing.");
                return;
            }

            post.boolValue = true;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            view.allowHDR = true;
        }

        static void SetBots(RoomController room, BotState state, bool parked)
        {
            foreach (BotVisuals visuals in room.GetComponentsInChildren<BotVisuals>(true))
            {
                visuals.ApplyPreview(state, parked, false);
            }
        }

        static void SetPlate(RoomController room, float power)
        {
            foreach (PlateVisuals visuals in room.GetComponentsInChildren<PlateVisuals>(true))
            {
                visuals.ApplyPreview(power);
            }
        }

        static string OutputFolder()
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-room3PreviewDir")
                {
                    return args[i + 1];
                }
            }

            return Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "Room3Previews"));
        }
    }
}
