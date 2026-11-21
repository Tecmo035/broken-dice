using System;
using UnityEditor;

namespace BrokenDice.EditorTools
{
    /// <summary>
    /// Assets/_BrokenDice/Art/Dice/ altındaki zar dokuları ve FBX modelleri için içe aktarma ayarlarını otomatik uygular.
    /// </summary>
    public class DiceAssetPostprocessor : AssetPostprocessor
    {
        private const string DiceArtPrefix = "Assets/_BrokenDice/Art/Dice/";

        /// <summary>
        /// Editör kurulum betiği rakam yönlerini hesaplarken tek bir FBX için geçici Read/Write açar.
        /// Hesap bitince sıfırlanır ve FBX Read/Write kapalı olarak yeniden içe aktarılır.
        /// </summary>
        internal static string TemporaryReadableModelPath;

        private void OnPreprocessTexture()
        {
            if (!IsDiceArtPath(assetPath)) return;

            TextureImporter importer = (TextureImporter)assetImporter;
            importer.maxTextureSize = 1024;

            if (assetPath.EndsWith("_Normal.png", StringComparison.OrdinalIgnoreCase))
            {
                importer.textureType = TextureImporterType.NormalMap;
                importer.sRGBTexture = false;
            }
            else if (assetPath.EndsWith("_MetallicSmoothness.png", StringComparison.OrdinalIgnoreCase))
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = false;
                importer.alphaSource = TextureImporterAlphaSource.FromInput;
            }
            else if (assetPath.EndsWith("_BaseColor.png", StringComparison.OrdinalIgnoreCase))
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = true;
            }
        }

        private void OnPreprocessModel()
        {
            if (!IsDiceArtPath(assetPath)) return;
            if (!assetPath.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)) return;

            ModelImporter importer = (ModelImporter)assetImporter;
            importer.importAnimation = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.importCameras = false;
            importer.importLights = false;
            importer.addCollider = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;

            // Hesap editörde yapıldığı için çalışma zamanında Read/Write kapalı kalır
            importer.isReadable = !string.IsNullOrEmpty(TemporaryReadableModelPath)
                && string.Equals(assetPath, TemporaryReadableModelPath, StringComparison.OrdinalIgnoreCase);
        }

        internal static bool IsDiceArtPath(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            string normalized = path.Replace('\\', '/');
            return normalized.StartsWith(DiceArtPrefix, StringComparison.OrdinalIgnoreCase);
        }
    }
}
