using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace KnownIssues.Bots.EditorTools
{
    /// <summary>
    /// The URP Lit materials for the bots and Room 3. Each is created once and updated in place on
    /// later runs, so its GUID (and every reference to it) stays stable.
    ///
    /// Colour meaning in Room 3 (the world never lies, even though the HUD swaps colours here):
    /// red = a bot or what a bot sees; gold = the plate-to-door circuit; cyan = the security field;
    /// rust (the room accent) is paint only and never a light.
    /// </summary>
    internal sealed class MaterialLibrary
    {
        public const string Folder = "Assets/_Project/Bots/Materials";
        const string SharedFolder = "Assets/_Project/Shared/Materials";

        public static readonly Color BotRed = new Color(1f, 0.09f, 0.04f);
        public static readonly Color Power = new Color(1f, 0.7f, 0.26f);
        public static readonly Color FieldCyan = new Color(0.35f, 0.78f, 1f);
        public static readonly Color Accent = new Color(0.75f, 0.25f, 0.2f);

        MaterialLibrary()
        {
        }

        // Bot
        public Material BotShell { get; private set; }
        public Material BotTrim { get; private set; }
        public Material BotSignal { get; private set; }

        // Room 3
        public Material Field { get; private set; }
        public Material FieldGlow { get; private set; }
        public Material BotLane { get; private set; }
        public Material PowerLine { get; private set; }
        public Material PlateBase { get; private set; }
        public Material AccentPaint { get; private set; }
        public Material HazardDark { get; private set; }
        public Material DoorPanel { get; private set; }
        public Material SignBoard { get; private set; }

        // Shared (read-only references)
        public Material Floor { get; private set; }
        public Material Wall { get; private set; }
        public Material Trim { get; private set; }

        public static MaterialLibrary Ensure()
        {
            BuildUtil.EnsureFolder(Folder);
            Shader lit = FindLit();
            var library = new MaterialLibrary
            {
                BotShell = Opaque(lit, "M_Bot_Shell", new Color(0.085f, 0.09f, 0.105f), 0.55f, 0.62f),
                BotTrim = Opaque(lit, "M_Bot_Trim", new Color(0.035f, 0.035f, 0.04f), 0.3f, 0.35f),
                BotSignal = Emissive(lit, "M_Bot_Signal", new Color(0.05f, 0.01f, 0.01f), BotRed * 1.4f),

                Field = TransparentEmissive(lit, "M_Room3_SecurityField", new Color(FieldCyan.r, FieldCyan.g, FieldCyan.b, 0.1f),
                    FieldCyan * 0.22f),
                FieldGlow = Emissive(lit, "M_Room3_FieldEmitter", new Color(0.05f, 0.1f, 0.12f), FieldCyan * 2.4f),
                BotLane = Emissive(lit, "M_Room3_BotLane", new Color(0.08f, 0.01f, 0.01f), BotRed * 1.6f),
                PowerLine = Emissive(lit, "M_Room3_PowerLine", new Color(0.12f, 0.08f, 0.03f), Power * 0.7f),
                PlateBase = Opaque(lit, "M_Room3_PlateBase", new Color(0.13f, 0.13f, 0.14f), 0.7f, 0.5f),
                AccentPaint = Opaque(lit, "M_Room3_Accent", Accent, 0f, 0.3f),
                HazardDark = Opaque(lit, "M_Room3_HazardDark", new Color(0.07f, 0.07f, 0.075f), 0f, 0.25f),
                DoorPanel = Opaque(lit, "M_Room3_DoorPanel", new Color(0.3f, 0.33f, 0.38f), 0.45f, 0.5f),
                SignBoard = Opaque(lit, "M_Room3_SignBoard", new Color(0.05f, 0.05f, 0.06f), 0.2f, 0.4f),

                Floor = Shared("M_Floor"),
                Wall = Shared("M_Wall"),
                Trim = Shared("M_Trim"),
            };
            BuildUtil.SaveFolder(Folder);
            return library;
        }

        static Shader FindLit()
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit != null)
            {
                return lit;
            }

            RenderPipelineAsset pipeline = GraphicsSettings.currentRenderPipeline;
            if (pipeline != null && pipeline.defaultMaterial != null)
            {
                return pipeline.defaultMaterial.shader;
            }

            throw new InvalidOperationException("Universal Render Pipeline/Lit was not found. Is URP the active pipeline?");
        }

        static Material Shared(string materialName)
        {
            string path = $"{SharedFolder}/{materialName}.mat";
            return AssetDatabase.LoadAssetAtPath<Material>(path)
                ?? throw new InvalidOperationException($"Shared material {path} is missing. Run the scaffold builder first.");
        }

        static Material Load(Shader shader, string materialName)
        {
            string path = $"{Folder}/{materialName}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader) { name = materialName };
                AssetDatabase.CreateAsset(material, path);
            }
            else
            {
                material.shader = shader;
                material.shaderKeywords = Array.Empty<string>();
            }

            SetOpaque(material);
            material.SetFloat("_Cull", (float)CullMode.Back);
            EditorUtility.SetDirty(material);
            return material;
        }

        static Material Opaque(Shader shader, string materialName, Color color, float metallic, float smoothness)
        {
            Material material = Load(shader, materialName);
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", smoothness);
            material.SetColor("_EmissionColor", Color.black);
            material.DisableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            return material;
        }

        static Material Emissive(Shader shader, string materialName, Color baseColor, Color emission)
        {
            Material material = Opaque(shader, materialName, baseColor, 0f, 0.5f);
            EnableEmission(material, emission);
            return material;
        }

        static Material TransparentEmissive(Shader shader, string materialName, Color baseColor, Color emission)
        {
            Material material = Opaque(shader, materialName, baseColor, 0f, 0.9f);
            EnableEmission(material, emission);
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.SetFloat("_Cull", (float)CullMode.Off);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)RenderQueue.Transparent;
            material.SetShaderPassEnabled("ShadowCaster", false);
            material.SetShaderPassEnabled("DepthOnly", false);

            // No sky reflections or highlights: they turned the field into a bright mirror that hid the plate.
            material.SetFloat("_Smoothness", 0.1f);
            material.SetFloat("_EnvironmentReflections", 0f);
            material.SetFloat("_SpecularHighlights", 0f);
            material.SetFloat("_BlendModePreserveSpecular", 0f);
            material.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            material.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            return material;
        }

        static void SetOpaque(Material material)
        {
            material.SetFloat("_Surface", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.One);
            material.SetFloat("_DstBlend", (float)BlendMode.Zero);
            material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            material.SetFloat("_DstBlendAlpha", (float)BlendMode.Zero);
            material.SetFloat("_ZWrite", 1f);
            material.SetOverrideTag("RenderType", "Opaque");
            material.renderQueue = -1;
            material.SetShaderPassEnabled("ShadowCaster", true);
            material.SetShaderPassEnabled("DepthOnly", true);
        }

        static void EnableEmission(Material material, Color emission)
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", emission);
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
    }
}
