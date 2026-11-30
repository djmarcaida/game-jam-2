using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace KnownIssues.Bots.EditorTools
{
    /// <summary>
    /// Regenerates the P2 assets: bot and room materials, the bot and door animations, Bot.prefab, the
    /// Room_v1_2 prefab (edited in place, NavMesh baked) and the LevelExit placement in Sandbox_P2_Bots,
    /// then self-checks the puzzle and throws on failure so a batch run exits non-zero.
    /// Batch: Unity -batchmode -quit -projectPath . -executeMethod KnownIssues.Bots.EditorTools.Room3Builder.BuildAll
    /// Previews: -executeMethod KnownIssues.Bots.EditorTools.Room3Builder.CapturePreviews [-room3PreviewDir path]
    /// </summary>
    public static class Room3Builder
    {
        [MenuItem("Working as Intended/P2/Rebuild Bots and Room v1.2")]
        public static void BuildAll()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            // Start from an empty scene so no open scene holds instances of the prefabs being rebuilt.
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            MaterialLibrary materials = MaterialLibrary.Ensure();
            AnimatorController botController = AnimationAssets.BuildBotController();
            AnimatorController doorController = AnimationAssets.BuildDoorController();
            BuildUtil.SaveFolder(AnimationAssets.Folder);

            GameObject botPrefab = BotPrefabBuilder.Build(materials, botController);
            Room3RoomBuilder.Build(materials, botPrefab, doorController);
            BuildUtil.SaveFolder(Room3RoomBuilder.Folder);

            string summary = Room3SelfCheck.AdjustSandboxAndVerify();
            Debug.Log(summary);
        }

        [MenuItem("Working as Intended/P2/Capture Room v1.2 Previews")]
        public static void CapturePreviews()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            string folder = Room3Preview.Capture();
            Debug.Log($"[Room3Builder] Previews written to {folder}");
        }
    }
}
