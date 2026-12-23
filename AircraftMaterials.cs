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

        public static void Glass(Material glass)
        {
            // Thin, cool-tinted acrylic. HDRP premultiplies in the forward shader,
            // keeping the specular lobe visible even at low diffuse opacity.
            bool lit = glass.HasProperty("_BaseColorMap");
            glass.SetColor(lit ? "_BaseColor" : "_UnlitColor", new Color(.45f, .69f, .76f, .16f));
            if (lit)
            {
                glass.SetFloat("_Metallic", 0);
                glass.SetFloat("_Smoothness", .93f);
                glass.SetFloat("_EnableBlendModePreserveSpecularLighting", 1);
                glass.EnableKeyword("_DISABLE_SSR_TRANSPARENT");
            }
            glass.SetFloat("_SurfaceType", 1);
            glass.SetFloat("_BlendMode", 0);
            glass.SetInt("_SrcBlend", (int)BlendMode.One);
            glass.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            glass.SetInt("_AlphaSrcBlend", (int)BlendMode.One);
            glass.SetInt("_AlphaDstBlend", (int)BlendMode.OneMinusSrcAlpha);
            glass.SetInt("_ZWrite", 0);
            glass.SetInt("_TransparentZWrite", 0);
            glass.SetInt("_ZTestDepthEqualForOpaque", (int)CompareFunction.LessEqual);
            // Single skin panes have no thickness. Render either side without a second pass.
            glass.SetInt("_CullMode", (int)CullMode.Off);
            glass.SetInt("_CullModeForward", (int)CullMode.Off);
            glass.SetFloat("_DoubleSidedEnable", 1);
            glass.EnableKeyword("_DOUBLESIDED_ON");
            glass.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            glass.EnableKeyword("_ENABLE_FOG_ON_TRANSPARENT");
            glass.SetOverrideTag("RenderType", "Transparent");
            glass.renderQueue = (int)RenderQueue.Transparent;
            foreach (var pass in new[] { "ShadowCaster", "GBuffer", "DepthOnly", "MotionVectors",
                "TransparentDepthPrepass", "TransparentDepthPostpass", "TransparentBackface" })
                glass.SetShaderPassEnabled(pass, false);
        }
    }
}
