#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace VRCRain.Editor
{
    /// <summary>
    /// Automatically configures Unity 2022.3 native Texture2DArray, linear normal-packed, and
    /// Poly Haven CC0 normal-map import settings for VRCRainSystem textures.
    /// </summary>
    public class VRCRainUmbrellaTexturePostprocessor : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            if (string.IsNullOrEmpty(assetPath)) return;
            TextureImporter importer = assetImporter as TextureImporter;
            if (importer == null) return;

            if (assetPath.EndsWith("T_VRCRain_UmbrellaFlowArray_2K.png") ||
                assetPath.EndsWith("T_VRCRain_SlopeFlowArray_2K.png"))
            {
                TextureImporterSettings settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.textureShape = TextureImporterShape.Texture2DArray;
                settings.flipbookColumns = 1;
                settings.flipbookRows = 5;
                settings.sRGBTexture = false;
                settings.alphaSource = TextureImporterAlphaSource.FromInput;
                settings.alphaIsTransparency = false;
                settings.mipmapEnabled = true;
                settings.wrapMode = TextureWrapMode.Repeat;
                settings.filterMode = FilterMode.Trilinear;
                settings.aniso = 8;
                settings.readable = false;
                importer.SetTextureSettings(settings);
                importer.maxTextureSize = 2048;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
            }
            else if (assetPath.EndsWith("T_VRCRain_UmbrellaMotionArray_1K.png") ||
                     assetPath.EndsWith("T_VRCRain_SlopeMotionArray_1K.png"))
            {
                TextureImporterSettings settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.textureShape = TextureImporterShape.Texture2DArray;
                settings.flipbookColumns = 1;
                settings.flipbookRows = 5;
                settings.sRGBTexture = false;
                settings.alphaSource = TextureImporterAlphaSource.FromInput;
                settings.alphaIsTransparency = false;
                settings.mipmapEnabled = true;
                settings.wrapMode = TextureWrapMode.Repeat;
                settings.filterMode = FilterMode.Bilinear;
                settings.aniso = 4;
                settings.readable = false;
                importer.SetTextureSettings(settings);
                importer.maxTextureSize = 1024;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
            }
            else if (assetPath.EndsWith("T_VRCRain_UmbrellaImpact_2K.png"))
            {
                importer.sRGBTexture = false;
                importer.alphaSource = TextureImporterAlphaSource.FromInput;
                importer.alphaIsTransparency = false;
                importer.mipmapEnabled = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Trilinear;
                importer.anisoLevel = 8;
                importer.isReadable = false;
                importer.maxTextureSize = 2048;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
            }
            else if (assetPath.Contains("Presets/PolyHavenCC0/") || assetPath.EndsWith("T_VRCRain_DemoFoliageLeaf_N.png"))
            {
                if (assetPath.EndsWith("_N.jpg") || assetPath.EndsWith("_N.png"))
                {
                    importer.textureType = TextureImporterType.NormalMap;
                    importer.sRGBTexture = false;
                    importer.maxTextureSize = 1024;
                    importer.anisoLevel = 8;
                }
                else if (assetPath.EndsWith("_D.jpg") || assetPath.EndsWith("_D.png"))
                {
                    importer.textureType = TextureImporterType.Default;
                    importer.sRGBTexture = true;
                    importer.maxTextureSize = 1024;
                    importer.anisoLevel = 8;
                }
            }
            else if (assetPath.EndsWith("T_VRCRain_DemoFoliageLeaf_A.png"))
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = true;
                importer.alphaSource = TextureImporterAlphaSource.FromInput;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = true;
                importer.maxTextureSize = 512;
            }
        }
    }
}
#endif
