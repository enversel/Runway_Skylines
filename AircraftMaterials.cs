using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;

namespace RunwaySkylines
{
    // Runtime materials don't go through the HDRP inspector's material validation.
    internal static class AircraftMaterials
    {
        public static void Paint(Material paint, Texture color, Texture mask = null)
        {
            paint.SetTexture(paint.HasProperty("_BaseColorMap") ? "_BaseColorMap" : "_MainTex", color);
            if (paint.HasProperty("_Smoothness")) paint.SetFloat("_Smoothness", .25f);
            if (paint.HasProperty("_Metallic")) paint.SetFloat("_Metallic", 0);
            if (mask != null && paint.HasProperty("_MaskMap"))
            {
                paint.SetTexture("_MaskMap", mask);
                paint.EnableKeyword("_MASKMAP");
            }
        }

        private static void Float(Material material, string name, float value)
        {
            if (material.HasProperty(name)) material.SetFloat(name, value);
        }

        // HDRP's inspector normally synchronizes render states, stencil values,
        // shader variants and passes. Do not guess those states at runtime.
        // Reflection avoids a hard dependency on the game's HDRP assembly version.
        private static bool Validate(Material material)
        {
            try
            {
                var type = Type.GetType("UnityEngine.Rendering.HighDefinition.HDMaterial, Unity.RenderPipelines.HighDefinition.Runtime");
                var method = type?.GetMethod("ValidateMaterial", BindingFlags.Public | BindingFlags.Static,
                    null, new[] { typeof(Material) }, null);
                return method != null && method.Invoke(null, new object[] { material }) is bool result && result;
            }
            catch (Exception ex)
            {
                Mod.Log.Info("HDRP transparent material validation failed: " + ex.GetBaseException().Message);
                return false;
            }
        }

        private static bool Transparent(Material material, Color color, bool glossy)
        {
            if (material == null || !material.shader.isSupported || !material.HasProperty("_SurfaceType"))
                return false;
            bool lit = material.HasProperty("_BaseColorMap");
            string colorName = lit ? "_BaseColor" : "_UnlitColor";
            if (!material.HasProperty(colorName)) return false;
            material.SetColor(colorName, color);
            Float(material, "_SurfaceType", 1);
            Float(material, "_BlendMode", 0);  // HDRP Alpha, not an opaque/Premultiply pass.
            Float(material, "_AlphaCutoffEnable", 0);
            Float(material, "_TransparentZWrite", 0);
            Float(material, "_TransparentDepthPrepassEnable", 0);
            Float(material, "_TransparentDepthPostpassEnable", 0);
            Float(material, "_TransparentBackfaceEnable", 0);
            Float(material, "_RefractionModel", 0);
            Float(material, "_DistortionEnable", 0);
            Float(material, "_ReceivesSSRTransparent", 0);
            Float(material, "_EnableFogOnTransparent", 0);
            Float(material, "_DoubleSidedEnable", 1);
            Float(material, "_TransparentCullMode", (int)CullMode.Off);
            Float(material, "_ZTestTransparent", (int)CompareFunction.LessEqual);
            Float(material, "_EnableBlendModePreserveSpecularLighting", 0);
            Float(material, "_Metallic", 0);
            Float(material, "_Smoothness", glossy ? .95f : .05f);
            material.renderQueue = (int)RenderQueue.Transparent;
            if (!Validate(material))
            {
                Mod.Log.Info($"Aircraft transparent shader {material.shader.name}: HDRP validation unavailable; safe fallback.");
                return false;
            }

            // These thin visual-only overlays must never write depth, shadows,
            // distortion or motion, even if a future validator enables a pass.
            foreach (var pass in new[] { "ShadowCaster", "GBuffer", "DepthOnly", "MotionVectors",
                "TransparentDepthPrepass", "TransparentDepthPostpass", "TransparentBackface", "DistortionVectors" })
                material.SetShaderPassEnabled(pass, false);
            bool transparentKeyword = material.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT");
            bool forward = (material.FindPass("Forward") >= 0 && material.GetShaderPassEnabled("Forward")) ||
                (material.FindPass("ForwardOnly") >= 0 && material.GetShaderPassEnabled("ForwardOnly"));
            float depthWrite = material.GetFloat("_ZWrite");
            float src = material.GetFloat("_SrcBlend");
            float dst = material.GetFloat("_DstBlend");
            bool ready = transparentKeyword && forward &&
                material.renderQueue >= (int)RenderQueue.Transparent &&
                depthWrite == 0 && dst == (int)BlendMode.OneMinusSrcAlpha;
            Mod.Log.Info($"Aircraft transparent shader {material.shader.name}: ready={ready}, " +
                $"keyword={transparentKeyword}, forward={forward}, queue={material.renderQueue}, " +
                $"blend={src}/{dst}, zwrite={depthWrite}.");
            return ready;
        }

        public static bool Glass(Material glass) =>
            Transparent(glass, new Color(1f, 1f, 1f, .065f), true);

        // Propeller exposure is a different effect: an unlit alpha texture,
        // with no specular lighting, refraction or fog from cockpit glass.
        public static bool PropellerBlur(Material blur) =>
            blur != null && blur.HasProperty("_UnlitColorMap") &&
            Transparent(blur, Color.white, false);
    }
}
