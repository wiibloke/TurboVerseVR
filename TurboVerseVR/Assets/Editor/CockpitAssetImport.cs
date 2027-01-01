using UnityEditor;

namespace TurboVerse.Editor
{
    public sealed class CockpitAssetImport : AssetPostprocessor
    {
        public override uint GetVersion()=>1;

        private void OnPreprocessModel()
        {
            if(!assetPath.StartsWith("Assets/TurboVerse/Resources/Cockpit/"))return;
            var model=(ModelImporter)assetImporter;
            model.globalScale=1;model.useFileScale=true;model.bakeAxisConversion=true;model.preserveHierarchy=true;
            model.importCameras=false;model.importLights=false;model.importVisibility=false;model.importBlendShapes=false;
            model.importAnimation=false;model.animationType=ModelImporterAnimationType.None;
            model.materialImportMode=ModelImporterMaterialImportMode.None;
            model.importNormals=ModelImporterNormals.Import;model.importTangents=ModelImporterTangents.None;
            model.meshCompression=ModelImporterMeshCompression.Off;
        }
    }
}
