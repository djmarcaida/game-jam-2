using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using KnownIssues.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace KnownIssues.Feedback.EditorTools
{
    /// <summary>
    /// Builds all P4 Feedback assets (WAV clips, MainAudioMixer with Paused snapshot, URP particle
    /// materials/prefabs, SteamVent, FeedbackSystems) and rebuilds Room_v1_1.prefab in place while
    /// keeping root fileIDs stable for Main.unity.
    /// </summary>
    public static class P4AssetBuilder
    {
        const string AudioFolder = "Assets/_Project/Feedback/Audio";
        const string MaterialsFolder = "Assets/_Project/Feedback/Materials";
        const string PrefabsFolder = "Assets/_Project/Feedback/Prefabs";

        public const string MixerPath = AudioFolder + "/MainAudioMixer.mixer";
        public const string SparksPrefabPath = PrefabsFolder + "/FX_KnobSparks.prefab";
        public const string GlitchPrefabPath = PrefabsFolder + "/FX_FakeScreenGlitch.prefab";
        public const string BotTrailPrefabPath = PrefabsFolder + "/FX_BotTrail.prefab";
        public const string SteamVentPrefabPath = PrefabsFolder + "/SteamVent.prefab";
        public const string FeedbackSystemsPrefabPath = PrefabsFolder + "/FeedbackSystems.prefab";

        const string Room2Path = "Assets/_Project/Rooms/Room_v1_1/Room_v1_1.prefab";
        const string SandboxP4Path = "Assets/_Project/Scenes/Sandbox/Sandbox_P4_Feedback.unity";

        const string FloorMatPath = "Assets/_Project/Shared/Materials/M_Floor.mat";
        const string WallMatPath = "Assets/_Project/Shared/Materials/M_Wall.mat";
        const string TrimMatPath = "Assets/_Project/Shared/Materials/M_Trim.mat";
        const string AccentMatPath = "Assets/_Project/Shared/Materials/M_Accent.mat";

        const float RoomWidth = 14f;
        const float RoomHeight = 5f;
        const float RoomLength = 18f;
        const float DoorWidth = 3f;
        const float DoorHeight = 3.5f;
        const float WallThickness = 0.3f;

        [MenuItem("Working as Intended/P4/Rebuild Feedback and Room v1.1")]
        public static void BuildAll()
        {
            EnsureFolder(AudioFolder);
            EnsureFolder(MaterialsFolder);
            EnsureFolder(PrefabsFolder);

            P4WavGenerator.GenerateAll();
            AssetDatabase.Refresh();

            AudioMixer mixer = EnsureMainAudioMixer();
            if (mixer == null)
            {
                throw new InvalidOperationException("MainAudioMixer creation failed.");
            }

            Material sparksMat = EnsureParticleMaterial("M_FX_Sparks", new Color(1f, 0.78f, 0.2f, 1f), additive: true);
            Material steamMat = EnsureParticleMaterial("M_FX_Steam", new Color(0.88f, 0.94f, 0.98f, 0.48f), additive: false);
            Material glitchMat = EnsureParticleMaterial("M_FX_Glitch", new Color(0.15f, 0.95f, 0.95f, 0.85f), additive: true);

            GameObject sparksPrefab = EnsureSparksPrefab(sparksMat);
            EnsureGlitchPrefab(glitchMat);
            EnsureBotTrailPrefab(sparksMat);
            GameObject ventPrefab = EnsureSteamVentPrefab(steamMat, mixer);
            GameObject feedbackSystemsPrefab = EnsureFeedbackSystemsPrefab(mixer, sparksPrefab.GetComponent<ParticleSystem>());

            RebuildRoom2(ventPrefab);
            UpdateP4Sandbox(feedbackSystemsPrefab);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[P4AssetBuilder] Feedback assets, MainAudioMixer, Room_v1_1, and Sandbox_P4_Feedback built cleanly.");
        }

        static AudioMixer EnsureMainAudioMixer()
        {
            Type mixerCtrlType = FindEditorType("UnityEditor.Audio.AudioMixerController");
            Type groupCtrlType = FindEditorType("UnityEditor.Audio.AudioMixerGroupController");
            Type snapshotCtrlType = FindEditorType("UnityEditor.Audio.AudioMixerSnapshotController");
            Type effectCtrlType = FindEditorType("UnityEditor.Audio.AudioMixerEffectController");

            if (mixerCtrlType == null || groupCtrlType == null || snapshotCtrlType == null || effectCtrlType == null)
            {
                throw new InvalidOperationException("Could not find UnityEditor.AudioMixerController types via reflection.");
            }

            Object controller = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
            if (controller == null)
            {
                MethodInfo createMethod = mixerCtrlType.GetMethod("CreateMixerControllerAtPath",
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                if (createMethod == null)
                {
                    throw new InvalidOperationException("AudioMixerController.CreateMixerControllerAtPath not found.");
                }

                controller = (Object)createMethod.Invoke(null, new object[] { MixerPath });
            }

            if (controller == null)
            {
                throw new InvalidOperationException($"Failed to create or load AudioMixer at {MixerPath}.");
            }

            Object masterGroup = mixerCtrlType.GetProperty("masterGroup")?.GetValue(controller) as Object;
            if (masterGroup == null)
            {
                throw new InvalidOperationException("AudioMixer masterGroup is null.");
            }

            Object musicGroup = FindOrCreateGroup(mixerCtrlType, groupCtrlType, controller, masterGroup, "Music");
            Object worldGroup = FindOrCreateGroup(mixerCtrlType, groupCtrlType, controller, masterGroup, "World");
            Object sfxGroup = FindOrCreateGroup(mixerCtrlType, groupCtrlType, controller, masterGroup, "SFX");
            FindOrCreateGroup(mixerCtrlType, groupCtrlType, controller, masterGroup, "UI");

            Object worldLowpass = FindOrCreateLowpass(mixerCtrlType, groupCtrlType, effectCtrlType, controller, worldGroup);
            Object musicLowpass = FindOrCreateLowpass(mixerCtrlType, groupCtrlType, effectCtrlType, controller, musicGroup);
            Object sfxLowpass = FindOrCreateLowpass(mixerCtrlType, groupCtrlType, effectCtrlType, controller, sfxGroup);

            Array snapshots = mixerCtrlType.GetProperty("snapshots")?.GetValue(controller) as Array;
            if (snapshots == null || snapshots.Length == 0)
            {
                throw new InvalidOperationException("AudioMixer has no initial snapshot.");
            }

            Object normalSnap = (Object)snapshots.GetValue(0);
            normalSnap.name = "Normal";
            EditorUtility.SetDirty(normalSnap);

            Object pausedSnap = FindSnapshot(snapshots, "Paused");
            if (pausedSnap == null)
            {
                pausedSnap = CreateSnapshot(mixerCtrlType, controller, normalSnap, "Paused");
            }

            // Configure Normal snapshot (full bandwidth, 0 dB)
            SetGroupVolume(groupCtrlType, worldGroup, controller, normalSnap, 0f);
            SetGroupVolume(groupCtrlType, musicGroup, controller, normalSnap, 0f);
            SetGroupVolume(groupCtrlType, sfxGroup, controller, normalSnap, 0f);
            SetEffectParameter(effectCtrlType, worldLowpass, controller, normalSnap, "Cutoff freq", 22000f);
            SetEffectParameter(effectCtrlType, musicLowpass, controller, normalSnap, "Cutoff freq", 22000f);
            SetEffectParameter(effectCtrlType, sfxLowpass, controller, normalSnap, "Cutoff freq", 22000f);

            // Configure Paused snapshot (muffled low-pass at 650 Hz and -10 dB; UI group stays unmuffled)
            SetGroupVolume(groupCtrlType, worldGroup, controller, pausedSnap, -10f);
            SetGroupVolume(groupCtrlType, musicGroup, controller, pausedSnap, -10f);
            SetGroupVolume(groupCtrlType, sfxGroup, controller, pausedSnap, -10f);
            SetEffectParameter(effectCtrlType, worldLowpass, controller, pausedSnap, "Cutoff freq", 650f);
            SetEffectParameter(effectCtrlType, musicLowpass, controller, pausedSnap, "Cutoff freq", 650f);
            SetEffectParameter(effectCtrlType, sfxLowpass, controller, pausedSnap, "Cutoff freq", 650f);

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(MixerPath, ImportAssetOptions.ForceUpdate);

            AudioMixer mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
            if (mixer == null || mixer.FindMatchingGroups("World").Length == 0 || mixer.FindMatchingGroups("UI").Length == 0
                || mixer.FindSnapshot("Normal") == null || mixer.FindSnapshot("Paused") == null)
            {
                throw new InvalidOperationException("MainAudioMixer validation failed after save.");
            }

            return mixer;
        }

        static Object FindOrCreateGroup(Type mixerCtrlType, Type groupCtrlType, Object controller, Object parentGroup, string groupName)
        {
            PropertyInfo childrenProp = groupCtrlType.GetProperty("children");
            if (childrenProp?.GetValue(parentGroup) is Array existing)
            {
                foreach (Object child in existing)
                {
                    if (child != null && child.name == groupName)
                    {
                        return child;
                    }
                }
            }

            MethodInfo createGroup = mixerCtrlType.GetMethod("CreateNewGroup", new[] { typeof(string), typeof(bool) });
            MethodInfo addChild = mixerCtrlType.GetMethod("AddChildToParent", new[] { groupCtrlType, groupCtrlType });
            if (createGroup == null || addChild == null)
            {
                throw new InvalidOperationException("Missing CreateNewGroup or AddChildToParent on AudioMixerController.");
            }

            Object newGroup = (Object)createGroup.Invoke(controller, new object[] { groupName, false });
            addChild.Invoke(controller, new object[] { newGroup, parentGroup });
            return newGroup;
        }

        static Object FindOrCreateLowpass(Type mixerCtrlType, Type groupCtrlType, Type effectCtrlType, Object controller, Object group)
        {
            PropertyInfo effectsProp = groupCtrlType.GetProperty("effects");
            if (effectsProp?.GetValue(group) is Array existing)
            {
                foreach (Object effect in existing)
                {
                    if (effect != null && effect.name.Contains("Lowpass", StringComparison.OrdinalIgnoreCase))
                    {
                        return effect;
                    }
                }
            }

            Object lowpass = (Object)Activator.CreateInstance(effectCtrlType, "Lowpass");
            MethodInfo insertEffect = groupCtrlType.GetMethod("InsertEffect", new[] { effectCtrlType, typeof(int) });
            if (insertEffect != null)
            {
                insertEffect.Invoke(group, new object[] { lowpass, 0 });
                return lowpass;
            }

            MethodInfo addEffect = mixerCtrlType.GetMethod("AddEffectToGroup", new[] { effectCtrlType, groupCtrlType });
            if (addEffect != null)
            {
                addEffect.Invoke(controller, new object[] { lowpass, group });
                return lowpass;
            }

            throw new InvalidOperationException("Could not attach Lowpass effect to AudioMixerGroupController.");
        }

        static Object FindSnapshot(Array snapshots, string name)
        {
            foreach (Object snap in snapshots)
            {
                if (snap != null && snap.name == name)
                {
                    return snap;
                }
            }

            return null;
        }

        static Object CreateSnapshot(Type mixerCtrlType, Object controller, Object sourceSnapshot, string name)
        {
            MethodInfo clone = mixerCtrlType.GetMethod("CloneNewSnapshotFromTarget", new[] { typeof(bool) })
                ?? mixerCtrlType.GetMethod("CreateNewSnapshot", Type.EmptyTypes);
            if (clone == null)
            {
                throw new InvalidOperationException("No snapshot creation method found on AudioMixerController.");
            }

            PropertyInfo targetProp = mixerCtrlType.GetProperty("TargetSnapshot");
            targetProp?.SetValue(controller, sourceSnapshot);

            object[] args = clone.GetParameters().Length == 1 ? new object[] { false } : Array.Empty<object>();
            Object created = clone.Invoke(controller, args) as Object;
            if (created == null)
            {
                Array snaps = mixerCtrlType.GetProperty("snapshots")?.GetValue(controller) as Array;
                created = snaps != null && snaps.Length > 0 ? (Object)snaps.GetValue(snaps.Length - 1) : null;
            }

            if (created == null)
            {
                throw new InvalidOperationException($"Failed to create snapshot '{name}'.");
            }

            created.name = name;
            EditorUtility.SetDirty(created);
            return created;
        }

        static void SetGroupVolume(Type groupCtrlType, Object group, Object controller, Object snapshot, float db)
        {
            MethodInfo setVol = groupCtrlType.GetMethod("SetValueForVolume");
            setVol?.Invoke(group, new object[] { controller, snapshot, db });
        }

        static void SetEffectParameter(Type effectCtrlType, Object effect, Object controller, Object snapshot, string param, float value)
        {
            MethodInfo setParam = effectCtrlType.GetMethod("SetValueForParameter");
            setParam?.Invoke(effect, new object[] { controller, snapshot, param, value });
        }

        static Type FindEditorType(string fullName)
        {
            Type t = typeof(Editor).Assembly.GetType(fullName)
                ?? typeof(AudioImporter).Assembly.GetType(fullName);
            if (t != null)
            {
                return t;
            }

            foreach (AssemblyName refName in typeof(Editor).Assembly.GetReferencedAssemblies())
            {
                try
                {
                    Assembly asm = Assembly.Load(refName);
                    t = asm.GetType(fullName);
                    if (t != null)
                    {
                        return t;
                    }
                }
                catch
                {
                    // Ignore unloaded optional editor modules.
                }
            }

            return null;
        }

        static Material EnsureParticleMaterial(string matName, Color tint, bool additive)
        {
            string path = $"{MaterialsFolder}/{matName}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool isNew = mat == null;
            if (isNew)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                if (shader == null)
                {
                    throw new InvalidOperationException("URP Particles/Unlit shader not found.");
                }

                mat = new Material(shader) { name = matName };
            }

            mat.SetColor("_BaseColor", tint);
            mat.SetFloat("_Surface", 1f); // Transparent
            mat.SetFloat("_Blend", additive ? 2f : 0f); // 2 = Additive, 0 = Alpha
            mat.renderQueue = (int)RenderQueue.Transparent;
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");

            if (isNew)
            {
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                EditorUtility.SetDirty(mat);
            }

            return mat;
        }

        static GameObject EnsureSparksPrefab(Material mat)
        {
            return SavePrefab(SparksPrefabPath, () =>
            {
                var go = new GameObject("FX_KnobSparks");
                ParticleSystem ps = go.AddComponent<ParticleSystem>();
                var main = ps.main;
                main.playOnAwake = false;
                main.loop = false;
                main.useUnscaledTime = true;
                main.duration = 0.35f;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.45f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 5.5f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.25f), new Color(0.2f, 0.95f, 1f));
                main.gravityModifier = 0.65f;
                main.simulationSpace = ParticleSystemSimulationSpace.World;

                var emission = ps.emission;
                emission.rateOverTime = 0f;

                var shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Sphere;
                shape.radius = 0.15f;

                var renderer = go.GetComponent<ParticleSystemRenderer>();
                renderer.sharedMaterial = mat;
                renderer.renderMode = ParticleSystemRenderMode.Stretch;
                renderer.lengthScale = 2.4f;
                return go;
            });
        }

        static void EnsureGlitchPrefab(Material mat)
        {
            SavePrefab(GlitchPrefabPath, () =>
            {
                var root = new GameObject("FX_FakeScreenGlitch");
                CreateGlitchEdge(root.transform, "Edge_Top", new Vector3(0f, 0.29f, 0f), new Vector3(0.95f, 0.03f, 0.02f), mat);
                CreateGlitchEdge(root.transform, "Edge_Bottom", new Vector3(0f, -0.29f, 0f), new Vector3(0.95f, 0.03f, 0.02f), mat);
                CreateGlitchEdge(root.transform, "Edge_Left", new Vector3(-0.50f, 0f, 0f), new Vector3(0.05f, 0.56f, 0.02f), mat);
                CreateGlitchEdge(root.transform, "Edge_Right", new Vector3(0.50f, 0f, 0f), new Vector3(0.05f, 0.56f, 0.02f), mat);
                return root;
            });
        }

        static void CreateGlitchEdge(Transform parent, string edgeName, Vector3 localPos, Vector3 boxScale, Material mat)
        {
            var go = new GameObject(edgeName);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = true;
            main.loop = true;
            main.useUnscaledTime = true;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.06f, 0.18f);
            main.startSpeed = 0.05f;
            main.startSize3D = true;
            main.startSizeX = new ParticleSystem.MinMaxCurve(0.04f, 0.14f);
            main.startSizeY = new ParticleSystem.MinMaxCurve(0.008f, 0.025f);
            main.startSizeZ = 0.02f;
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.1f, 0.95f, 1f, 0.9f), new Color(1f, 0.2f, 0.75f, 0.9f));

            var emission = ps.emission;
            emission.rateOverTime = 24f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = boxScale;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = mat;
        }

        static void EnsureBotTrailPrefab(Material mat)
        {
            SavePrefab(BotTrailPrefabPath, () =>
            {
                var go = new GameObject("FX_BotTrail");
                ParticleSystem ps = go.AddComponent<ParticleSystem>();
                var main = ps.main;
                main.playOnAwake = true;
                main.loop = true;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.startLifetime = 0.45f;
                main.startSpeed = 0.2f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.1f);
                main.startColor = new Color(1f, 0.3f, 0.2f, 0.65f);

                var emission = ps.emission;
                emission.rateOverTime = 14f;

                var shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Sphere;
                shape.radius = 0.12f;

                go.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat;
                return go;
            });
        }

        static GameObject EnsureSteamVentPrefab(Material steamMat, AudioMixer mixer)
        {
            AudioMixerGroup worldGroup = mixer.FindMatchingGroups("World")[0];
            AudioClip hissClip = LoadClip("Loop_Steam_Hiss.wav");
            AudioClip ventBurstClip = LoadClip("SFX_KnobVent_Burst.wav");
            Material trimMat = AssetDatabase.LoadAssetAtPath<Material>(TrimMatPath);
            Material accentMat = AssetDatabase.LoadAssetAtPath<Material>(AccentMatPath);

            return SavePrefab(SteamVentPrefabPath, () =>
            {
                var root = new GameObject("SteamVent");
                BoxCollider trigger = root.AddComponent<BoxCollider>();
                trigger.isTrigger = true;
                trigger.center = new Vector3(0f, 1.5f, 0f);
                trigger.size = new Vector3(2.4f, 3.0f, 2.4f);

                // Grate visual base
                Block(root.transform, "GrateFrame", new Vector3(0f, 0.05f, 0f), new Vector3(2.2f, 0.1f, 2.2f), trimMat, false);
                for (int i = -2; i <= 2; i++)
                {
                    Block(root.transform, $"GrateBar_{i + 2}", new Vector3(i * 0.4f, 0.11f, 0f), new Vector3(0.1f, 0.04f, 1.9f), accentMat, false);
                }

                // Steam particles
                var fxGo = new GameObject("SteamParticles");
                fxGo.transform.SetParent(root.transform, false);
                fxGo.transform.localPosition = new Vector3(0f, 0.15f, 0f);
                fxGo.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
                ParticleSystem ps = fxGo.AddComponent<ParticleSystem>();
                var main = ps.main;
                main.playOnAwake = true;
                main.loop = true;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 1.15f);
                main.startSpeed = 2.0f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.45f, 1.1f);
                main.startColor = new Color(0.92f, 0.96f, 1f, 0.42f);

                var emission = ps.emission;
                emission.rateOverTime = 12f;

                var shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = new Vector3(1.6f, 1.6f, 0.1f);
                fxGo.GetComponent<ParticleSystemRenderer>().sharedMaterial = steamMat;

                // Hiss audio source
                var audioGo = new GameObject("SteamHissAudio");
                audioGo.transform.SetParent(root.transform, false);
                AudioSource hiss = audioGo.AddComponent<AudioSource>();
                hiss.outputAudioMixerGroup = worldGroup;
                hiss.clip = hissClip;
                hiss.loop = true;
                hiss.playOnAwake = false;
                hiss.spatialBlend = 1f;
                hiss.rolloffMode = AudioRolloffMode.Linear;
                hiss.minDistance = 2f;
                hiss.maxDistance = 22f;

                SteamVent vent = root.AddComponent<SteamVent>();
                vent.Configure(ps, hiss, threshold: 0.45f, minLift: 4.5f, maxLift: 7.4f);

                VentKnob knob = root.AddComponent<VentKnob>();
                knob.Configure(vent);

                KnobFeedback fb = root.AddComponent<KnobFeedback>();
                fb.Configure(ventBurstClip, null, new Vector2(0.8f, 1.35f), 0.9f, 22, false);

                return root;
            });
        }

        static GameObject EnsureFeedbackSystemsPrefab(AudioMixer mixer, ParticleSystem defaultSparks)
        {
            AudioMixerGroup musicGroup = mixer.FindMatchingGroups("Music")[0];
            AudioMixerGroup worldGroup = mixer.FindMatchingGroups("World")[0];
            AudioMixerGroup sfxGroup = mixer.FindMatchingGroups("SFX")[0];
            AudioMixerGroup uiGroup = mixer.FindMatchingGroups("UI")[0];

            return SavePrefab(FeedbackSystemsPrefabPath, () =>
            {
                var root = new GameObject("FeedbackSystems");

                FeedbackRouter router = root.AddComponent<FeedbackRouter>();
                router.Configure(
                    worldGroup,
                    sfxGroup,
                    LoadClip("SFX_KnobSpark_Default.wav"),
                    LoadClip("SFX_Player_Damage.wav"),
                    LoadClip("SFX_Player_Respawn.wav"),
                    defaultSparks,
                    cooldown: 0.12f);

                var uiSourceGo = new GameObject("UIAudioSource");
                uiSourceGo.transform.SetParent(root.transform, false);
                AudioSource uiSource = uiSourceGo.AddComponent<AudioSource>();
                uiSource.outputAudioMixerGroup = uiGroup;
                uiSource.playOnAwake = false;
                uiSource.spatialBlend = 0f;

                PauseAudioController pauseAudio = root.AddComponent<PauseAudioController>();
                pauseAudio.Configure(
                    mixer,
                    mixer.FindSnapshot("Normal"),
                    mixer.FindSnapshot("Paused"),
                    uiSource,
                    LoadClip("SFX_RealPause_Chime.wav"),
                    LoadClip("SFX_Menu_Open.wav"),
                    LoadClip("SFX_Menu_Close.wav"),
                    LoadClip("SFX_Level_Complete.wav"));

                var ambientGo = new GameObject("AmbientHum");
                ambientGo.transform.SetParent(root.transform, false);
                AudioSource ambient = ambientGo.AddComponent<AudioSource>();
                ambient.outputAudioMixerGroup = worldGroup;
                ambient.clip = LoadClip("Loop_Ambient_Hum.wav");
                ambient.loop = true;
                ambient.playOnAwake = true;
                ambient.spatialBlend = 0f;
                ambient.volume = 0.16f;

                var musicGo = new GameObject("BackgroundMusic");
                musicGo.transform.SetParent(root.transform, false);
                AudioSource music = musicGo.AddComponent<AudioSource>();
                music.outputAudioMixerGroup = musicGroup;
                music.clip = LoadClip("Loop_Background_Music.wav");
                music.loop = true;
                music.playOnAwake = true;
                music.spatialBlend = 0f;
                music.volume = 0.14f;

                return root;
            });
        }

        static void RebuildRoom2(GameObject ventPrefab)
        {
            Material floorMat = AssetDatabase.LoadAssetAtPath<Material>(FloorMatPath);
            Material wallMat = AssetDatabase.LoadAssetAtPath<Material>(WallMatPath);
            Material trimMat = AssetDatabase.LoadAssetAtPath<Material>(TrimMatPath);
            Material accentMat = AssetDatabase.LoadAssetAtPath<Material>(AccentMatPath);

            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(Room2Path);
            if (existing == null)
            {
                throw new InvalidOperationException($"{Room2Path} missing.");
            }

            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(existing, out _, out long rootGoIdBefore);
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(existing.GetComponent<RoomController>(), out _, out long roomCtrlIdBefore);

            GameObject root = PrefabUtility.LoadPrefabContents(Room2Path);
            try
            {
                Transform respawn = root.transform.Find("RespawnPoint");
                for (int i = root.transform.childCount - 1; i >= 0; i--)
                {
                    Transform child = root.transform.GetChild(i);
                    if (child != respawn)
                    {
                        Object.DestroyImmediate(child.gameObject);
                    }
                }

                if (respawn == null)
                {
                    respawn = Child(root.transform, "RespawnPoint");
                }

                respawn.localPosition = new Vector3(0f, 0.05f, 1.5f);
                respawn.localRotation = Quaternion.identity;

                BoxCollider bounds = root.GetComponent<BoxCollider>();
                bounds.isTrigger = true;
                bounds.center = new Vector3(0f, RoomHeight / 2f, RoomLength / 2f);
                bounds.size = new Vector3(RoomWidth - 0.1f, RoomHeight, RoomLength);

                // Shell & puzzle geometry (18m long)
                Transform geo = Child(root.transform, "Geometry");
                float halfW = RoomWidth / 2f;
                float sideW = (RoomWidth - DoorWidth) / 2f;

                Block(geo, "Ceiling", new Vector3(0f, RoomHeight + 0.1f, RoomLength / 2f), new Vector3(RoomWidth, 0.2f, RoomLength), wallMat, true);
                Block(geo, "Wall_Left", new Vector3(-(halfW + WallThickness / 2f), RoomHeight / 2f, RoomLength / 2f), new Vector3(WallThickness, RoomHeight, RoomLength), wallMat, true);
                Block(geo, "Wall_Right", new Vector3(halfW + WallThickness / 2f, RoomHeight / 2f, RoomLength / 2f), new Vector3(WallThickness, RoomHeight, RoomLength), wallMat, true);
                Block(geo, "EntryWall_Left", new Vector3(-(DoorWidth / 2f + sideW / 2f), RoomHeight / 2f, 0f), new Vector3(sideW, RoomHeight, WallThickness), wallMat, true);
                Block(geo, "EntryWall_Right", new Vector3(DoorWidth / 2f + sideW / 2f, RoomHeight / 2f, 0f), new Vector3(sideW, RoomHeight, WallThickness), wallMat, true);
                Block(geo, "EntryWall_Lintel", new Vector3(0f, (DoorHeight + RoomHeight) / 2f, 0f), new Vector3(DoorWidth, RoomHeight - DoorHeight, WallThickness), trimMat, true);

                // Entry floor z=0..5.2, pit z=5.2..8.6, mid floor z=8.6..13.4 with a 1.5m JumpStep ("Brightness"), high platform z=13.4..15.6 (2.85m high, "Master Volume" vent), exit floor z=15.6..18
                Block(geo, "Floor_Entry", new Vector3(0f, -0.1f, 2.6f), new Vector3(RoomWidth, 0.2f, 5.2f), floorMat, true);
                Block(geo, "Floor_Mid", new Vector3(0f, -0.1f, 11.0f), new Vector3(RoomWidth, 0.2f, 4.8f), floorMat, true);
                Block(geo, "JumpStep", new Vector3(0f, 0.75f, 10.1f), new Vector3(RoomWidth, 1.50f, 0.9f), trimMat, true);
                Block(geo, "HighPlatform", new Vector3(0f, 1.425f, 14.5f), new Vector3(RoomWidth, 2.85f, 2.2f), trimMat, true);
                Block(geo, "Floor_Exit", new Vector3(0f, -0.1f, 16.8f), new Vector3(RoomWidth, 0.2f, 2.4f), floorMat, true);

                // Constant lighting (explicitly NOT linked to the lying "Brightness" slider)
                Transform lights = Child(root.transform, "Lights");
                CreatePointLight(lights, "Light_Entry", new Vector3(0f, RoomHeight - 0.6f, 3.5f), 14f, 3.8f);
                CreatePointLight(lights, "Light_Mid", new Vector3(0f, RoomHeight - 0.6f, 11.2f), 14f, 4.0f);
                CreatePointLight(lights, "Light_Exit", new Vector3(0f, RoomHeight - 0.6f, 16.2f), 12f, 3.5f);

                // Patch note pedestal
                GameObject pedestal = Block(root.transform, "PatchNotePedestal", new Vector3(-4.0f, 0.55f, 2.5f), new Vector3(0.7f, 1.1f, 0.7f), trimMat, false);
                pedestal.AddComponent<PatchNotePickup>();
                Block(pedestal.transform, "PatchNoteCard", new Vector3(0f, 0.527f, 0f), new Vector3(0.714f, 0.036f, 0.514f), accentMat, false);

                // KillVolume under pit
                Transform kill = Child(root.transform, "PitKillVolume");
                kill.localPosition = new Vector3(0f, -4.5f, RoomLength / 2f);
                BoxCollider killCol = kill.gameObject.AddComponent<BoxCollider>();
                killCol.size = new Vector3(RoomWidth, 2f, RoomLength);
                killCol.isTrigger = true;
                kill.gameObject.AddComponent<KillVolume>();

                // Drawbridge ("Subtitles" toggle, visually inverted by ConventionBreak.InvertedToggles)
                Transform bridgePivot = Child(root.transform, "BridgePivot");
                bridgePivot.localPosition = new Vector3(0f, 0f, 5.2f);
                bridgePivot.localRotation = Quaternion.Euler(-80f, 0f, 0f);
                float span = 3.6f;
                GameObject bridgeDeck = Block(bridgePivot, "Bridge", new Vector3(0f, -0.1f, span / 2f), new Vector3(DoorWidth, 0.2f, span), accentMat, false);
                TransformKnob bridgeKnob = bridgePivot.gameObject.AddComponent<TransformKnob>();
                ConfigureTransformKnob(
                    bridgeKnob,
                    bridgePivot,
                    bridgePivot.localPosition,
                    bridgePivot.localPosition,
                    new Vector3(-80f, 0f, 0f),
                    Vector3.zero,
                    0.8f,
                    bridgeDeck.transform,
                    "Extends (1) or retracts (0) the drawbridge over the pit.");
                bridgePivot.gameObject.AddComponent<KnobFeedback>().Configure(
                    LoadClip("SFX_KnobBridge_Servo.wav"), null, new Vector2(0.9f, 1.15f), 0.9f, 20, false);

                // Steam vent ("Master Volume" slider) in front of the 2.85m HighPlatform
                var ventInstance = (GameObject)PrefabUtility.InstantiatePrefab(ventPrefab, root.transform);
                ventInstance.transform.localPosition = new Vector3(0f, 0f, 12.0f);
                VentKnob ventKnob = ventInstance.GetComponent<VentKnob>();

                // Lying "Brightness" -> PlayerJumpKnob, honest "Field of View" -> PlayerFovKnob
                PlayerJumpKnob jumpKnob = Child(root.transform, "JumpKnob").gameObject.AddComponent<PlayerJumpKnob>();
                ConfigureKnobMetadata(jumpKnob, null, "Player jump height, 0.8 m to 2.4 m.");
                jumpKnob.gameObject.AddComponent<KnobFeedback>().Configure(
                    LoadClip("SFX_KnobJump_Chirp.wav"), null, new Vector2(0.85f, 1.35f), 0.85f, 16, true);

                PlayerFovKnob fovKnob = Child(root.transform, "FovKnob").gameObject.AddComponent<PlayerFovKnob>();
                ConfigureKnobMetadata(fovKnob, null, "Player camera field of view, 55 to 100 degrees.");
                fovKnob.gameObject.AddComponent<KnobFeedback>().Configure(
                    LoadClip("SFX_KnobFov_Whoosh.wav"), null, new Vector2(0.85f, 1.25f), 0.8f, 14, true);

                var note = new PatchNote("v1.1", "Relabelled",
                    new[] { "Settings labels rewritten for clarity." },
                    new[] { "Some labels describe a different setting." },
                    unlocksSettings: false);

                RoomController room = root.GetComponent<RoomController>();
                ConfigureRoomController(room, "v1.1", "Relabelled", new Color(0.85f, 0.6f, 0.15f), note,
                    ConventionBreak.InvertedToggles, respawn, new[]
                    {
                        SettingBinding.Slider("Brightness", jumpKnob, 0.15f, honest: false),
                        SettingBinding.Toggle("Subtitles", bridgeKnob, false, honest: false),
                        SettingBinding.Slider("Master Volume", ventKnob, 0.10f, honest: false),
                        SettingBinding.Slider("Field of View", fovKnob, 0.35f, honest: true),
                    });

                PrefabUtility.SaveAsPrefabAsset(root, Room2Path, out bool saved);
                if (!saved)
                {
                    throw new InvalidOperationException($"Failed to save {Room2Path}.");
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            GameObject after = AssetDatabase.LoadAssetAtPath<GameObject>(Room2Path);
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(after, out _, out long rootGoIdAfter);
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(after.GetComponent<RoomController>(), out _, out long roomCtrlIdAfter);
            if (rootGoIdBefore != rootGoIdAfter || roomCtrlIdBefore != roomCtrlIdAfter)
            {
                throw new InvalidOperationException("Room_v1_1 root fileIDs changed during rebuild.");
            }
        }

        static void UpdateP4Sandbox(GameObject feedbackSystemsPrefab)
        {
            Scene scene = EditorSceneManager.OpenScene(SandboxP4Path, OpenSceneMode.Single);
            if (Object.FindAnyObjectByType<FeedbackRouter>() == null)
            {
                PrefabUtility.InstantiatePrefab(feedbackSystemsPrefab);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
        }

        static GameObject SavePrefab(string path, Func<GameObject> build)
        {
            GameObject instance = build();
            try
            {
                PrefabUtility.SaveAsPrefabAsset(instance, path, out bool saved);
                if (!saved)
                {
                    throw new InvalidOperationException($"Could not save prefab {path}.");
                }
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }

            return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        static AudioClip LoadClip(string fileName)
        {
            string path = $"{P4WavGenerator.ClipsFolder}/{fileName}";
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (clip == null)
            {
                throw new InvalidOperationException($"Missing generated AudioClip at {path}.");
            }

            return clip;
        }

        static Light CreatePointLight(Transform parent, string name, Vector3 pos, float range, float intensity)
        {
            Transform t = Child(parent, name);
            t.localPosition = pos;
            Light l = t.gameObject.AddComponent<Light>();
            l.type = LightType.Point;
            l.range = range;
            l.intensity = intensity;
            l.color = new Color(1f, 0.95f, 0.86f);
            l.shadows = LightShadows.None;
            return l;
        }

        static Transform Child(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        static GameObject Block(Transform parent, string name, Vector3 center, Vector3 size, Material mat, bool isStatic)
        {
            GameObject block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.name = name;
            block.transform.SetParent(parent, false);
            block.transform.localPosition = center;
            block.transform.localScale = size;
            block.GetComponent<MeshRenderer>().sharedMaterial = mat;
            block.isStatic = isStatic;
            return block;
        }

        static void ConfigureKnobMetadata(SettingKnob knob, Transform feedbackPoint, string trueEffect)
        {
            var so = new SerializedObject(knob);
            so.FindProperty("feedbackPoint").objectReferenceValue = feedbackPoint;
            so.FindProperty("trueEffect").stringValue = trueEffect ?? "";
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void ConfigureTransformKnob(TransformKnob knob, Transform moved, Vector3 posZero, Vector3 posOne,
            Vector3 rotZero, Vector3 rotOne, float seconds, Transform feedbackPoint, string trueEffect)
        {
            var so = new SerializedObject(knob);
            so.FindProperty("target").objectReferenceValue = moved;
            so.FindProperty("positionAtZero").vector3Value = posZero;
            so.FindProperty("positionAtOne").vector3Value = posOne;
            so.FindProperty("rotationAtZero").vector3Value = rotZero;
            so.FindProperty("rotationAtOne").vector3Value = rotOne;
            so.FindProperty("secondsToMove").floatValue = Mathf.Max(0.01f, seconds);
            so.FindProperty("feedbackPoint").objectReferenceValue = feedbackPoint;
            so.FindProperty("trueEffect").stringValue = trueEffect ?? "";
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void ConfigureRoomController(RoomController room, string version, string roomName, Color accent,
            PatchNote note, ConventionBreak breaks, Transform respawn, IReadOnlyList<SettingBinding> newSettings)
        {
            var so = new SerializedObject(room);
            so.FindProperty("version").stringValue = version;
            so.FindProperty("roomName").stringValue = roomName;
            so.FindProperty("accentColor").colorValue = accent;
            so.FindProperty("conventionBreaks").intValue = (int)breaks;
            so.FindProperty("respawnPoint").objectReferenceValue = respawn;
            SerializedProperty toastProp = so.FindProperty("firstSettingToast");
            if (toastProp != null)
            {
                toastProp.stringValue = "Everything is working as intended.";
            }

            SerializedProperty noteProp = so.FindProperty("patchNote");
            noteProp.FindPropertyRelative("version").stringValue = note.Version;
            noteProp.FindPropertyRelative("title").stringValue = note.Title;
            noteProp.FindPropertyRelative("unlocksSettings").boolValue = note.UnlocksSettings;
            WriteStringArray(noteProp.FindPropertyRelative("changes"), note.Changes);
            WriteStringArray(noteProp.FindPropertyRelative("knownIssues"), note.KnownIssues);

            SerializedProperty settingsProp = so.FindProperty("settings");
            settingsProp.arraySize = newSettings.Count;
            for (int i = 0; i < newSettings.Count; i++)
            {
                SettingBinding b = newSettings[i];
                SerializedProperty elem = settingsProp.GetArrayElementAtIndex(i);
                elem.FindPropertyRelative("label").stringValue = b.Label;
                elem.FindPropertyRelative("control").enumValueIndex = (int)b.Control;
                elem.FindPropertyRelative("invertValue").boolValue = false;
                elem.FindPropertyRelative("defaultRaw").floatValue = b.DefaultRaw;
                elem.FindPropertyRelative("target").objectReferenceValue = b.Target;
                elem.FindPropertyRelative("honest").boolValue = b.IsHonest;
                WriteStringArray(elem.FindPropertyRelative("options"), b.Options);
                elem.FindPropertyRelative("optionValues").arraySize = 0;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void WriteStringArray(SerializedProperty arrayProp, IReadOnlyList<string> values)
        {
            arrayProp.arraySize = values.Count;
            for (int i = 0; i < values.Count; i++)
            {
                arrayProp.GetArrayElementAtIndex(i).stringValue = values[i];
            }
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            int slash = path.LastIndexOf('/');
            string parent = path.Substring(0, slash);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, path.Substring(slash + 1));
        }
    }
}
