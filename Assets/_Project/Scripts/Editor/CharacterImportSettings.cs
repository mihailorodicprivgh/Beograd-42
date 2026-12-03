using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace Beograd42.EditorTools
{
    /// <summary>
    /// Uvoz likova i animacija:
    ///  - Art/Characters/*.fbx: Humanoid rig (avatar iz T-poze), bez animacija, tekstura T_&lt;ime&gt;.png.
    ///  - Art/Animations/*.fbx: Humanoid biblioteka animacija (Quaternius UAL, CC0); petlje za trcanje/hod/stajanje.
    ///  - Art/Textures/Characters/*.png: piksel-art (point filter, bez mipmapa i kompresije).
    /// </summary>
    public class CharacterImportSettings : AssetPostprocessor
    {
        private const string CharactersDir = "Assets/_Project/Art/Characters";
        private const string AnimationsDir = "Assets/_Project/Art/Animations";
        private const string CharTexDir = "Assets/_Project/Art/Textures/Characters";

        public override int GetPostprocessOrder() => 100;

        private void OnPreprocessModel()
        {
            bool isChar = assetPath.StartsWith(CharactersDir);
            bool isAnim = assetPath.StartsWith(AnimationsDir);
            if (!isChar && !isAnim) return;
            var mi = (ModelImporter)assetImporter;
            // UAL biblioteka trazi Bake Axis Conversion (njihovo uputstvo); nasi likovi ne (ostaju uspravni)
            mi.bakeAxisConversion = isAnim;
            mi.animationType = ModelImporterAnimationType.Human;
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            // likovi se cesto ponovo izvoze iz Blendera: kesirani skelet u .meta ne odgovara novom fajlu
            // (lik lezi / delovi se otkacinju), pa se avatar uvek mapira ispocetka
            if (isChar)
            {
                mi.humanDescription = new HumanDescription();
                mi.autoGenerateAvatarMappingIfUnspecified = true;
            }
            mi.importCameras = false;
            mi.importLights = false;
            mi.importBlendShapes = false;
            mi.importAnimation = isAnim;
            // Root Motion Node = root kost rig-a (uputstvo Quaternius UAL). Bez ovoga Unity racuna smer
            // iz tela, pa npr. Jog ima stalni ugao ~28° i lik trci ukoso.
            if (isAnim)
                mi.motionNodeName = assetPath.Contains("UAL2") ? "Armature/root" : "Rig/root";
            mi.materialImportMode = isChar ? ModelImporterMaterialImportMode.ImportViaMaterialDescription
                                           : ModelImporterMaterialImportMode.None;
        }

        private void OnPreprocessAnimation()
        {
            if (!assetPath.StartsWith(AnimationsDir)) return;
            var mi = (ModelImporter)assetImporter;
            var clips = mi.defaultClipAnimations;
            foreach (var c in clips)
            {
                string n = c.name.ToLowerInvariant();
                // petlje: kretanje i stajanje; jednokratne: skok, udarac, smrt...
                c.loopTime = c.name.EndsWith("_Loop");   // UAL: petlje se zavrsavaju na _Loop
                // trkaca pomera kod (RaceSession), ne root motion: sve se "pece" u pozu,
                // a smer i polozaj se racunaju od root kosti (Original), ne od tela
                c.lockRootRotation = true;
                c.keepOriginalOrientation = true;    // Original (root kost)
                c.lockRootHeightY = true;
                c.keepOriginalPositionY = true;      // Original
                c.lockRootPositionXZ = true;
                c.keepOriginalPositionXZ = true;     // Original
            }
            mi.clipAnimations = clips;
        }

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(CharTexDir)) return;
            var ti = (TextureImporter)assetImporter;
            ti.filterMode = FilterMode.Point;   // ostri pikseli (retro)
            ti.mipmapEnabled = false;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.wrapMode = TextureWrapMode.Clamp;
        }

        private void OnPreprocessMaterialDescription(MaterialDescription description, Material material,
            AnimationClip[] animations)
        {
            if (!assetPath.StartsWith(CharactersDir)) return;
            string model = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{CharTexDir}/T_{model}.png");
            if (tex != null) material.SetTexture("_BaseMap", tex);
            material.SetColor("_BaseColor", Color.white);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0f);
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0f);
        }
    }
}
