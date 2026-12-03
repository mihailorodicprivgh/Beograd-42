using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace Beograd42.EditorTools
{
    /// <summary>
    /// Automatska podesavanja za FBX modele izvezene iz Blendera (Assets/_Project/Art/Models).
    /// Iskljucuje kamere/svetla/animacije, a materijalima daje mat izgled.
    /// Fasade (M_Facade*) dobijaju teksturu prozora; boja fasade stize iz FBX-a kao Base Color.
    /// </summary>
    public class ModelImportSettings : AssetPostprocessor
    {
        private const string ModelsRoot = "Assets/_Project/Art/Models";
        private const string FacadeTexturePath = "Assets/_Project/Art/Textures/facade_windows.png";
        private const string ShopTexturePath = "Assets/_Project/Art/Textures/shopfront.png";

        private void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(ModelsRoot)) return;
            var importer = (ModelImporter)assetImporter;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importAnimation = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.importBlendShapes = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            // Pozadinske zgrade imaju puno temena: kompresija smanjuje WebGL build.
            importer.meshCompression = assetPath.Contains("/Background/")
                ? ModelImporterMeshCompression.Medium
                : ModelImporterMeshCompression.Off;
        }

        // Posle URP-ovog FBX preprocesora materijala (on postavlja Base Color iz FBX-a), da nase vrednosti ostanu.
        public override int GetPostprocessOrder() => 100;

        private void OnPreprocessMaterialDescription(MaterialDescription description, Material material,
            AnimationClip[] animations)
        {
            if (!assetPath.StartsWith(ModelsRoot)) return;
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.1f); // low-poly mat izgled
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0f);

            string texPath = description.materialName.StartsWith("M_Facade") ? FacadeTexturePath
                : description.materialName.StartsWith("M_Shop") ? ShopTexturePath : null;
            if (texPath != null)
            {
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
                if (tex != null) material.SetTexture("_BaseMap", tex); // _BaseColor (boja fasade/tende) mnozi teksturu
            }
        }

        /// <summary>Piksel-teksture grada: ostri pikseli (retro), mipmape ostaju zbog udaljenih fasada.</summary>
        private void OnPreprocessTexture()
        {
            if (assetPath != FacadeTexturePath && assetPath != ShopTexturePath) return;
            var ti = (TextureImporter)assetImporter;
            ti.filterMode = FilterMode.Point;
            ti.wrapMode = TextureWrapMode.Repeat;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
        }
    }
}
