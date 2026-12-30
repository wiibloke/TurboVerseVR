using UnityEditor;
using UnityEngine;

namespace RaceLegends.URP
{
    // Cars are shaded procedurally from the zone colours baked by Tools/Blender/turboverse_gt.py.
    public sealed class RLCarImport : AssetPostprocessor
    {
        public override uint GetVersion()=>2;

        private void OnPreprocessModel()
        {
            if(!assetPath.StartsWith("Assets/RaceLegends/Resources/Cars/"))return;
            var model=(ModelImporter)assetImporter;
            model.globalScale=1;
            model.useFileScale=true;
            model.bakeAxisConversion=true;
            model.importCameras=false;
            model.importLights=false;
            model.importVisibility=false;
            model.importBlendShapes=false;
            model.importAnimation=false;
            model.animationType=ModelImporterAnimationType.None;
            model.materialImportMode=ModelImporterMaterialImportMode.None;
            model.importNormals=ModelImporterNormals.Import;
            model.importTangents=ModelImporterTangents.None;
            model.meshCompression=ModelImporterMeshCompression.Off;
            model.isReadable=false;
            model.preserveHierarchy=true;
        }

        // Blender's preview materials split each mesh per zone; the car shader reads zones from
        // vertex alpha, so every part must be a single submesh drawn by one material.
        private void OnPostprocessModel(GameObject root)
        {
            if(!assetPath.StartsWith("Assets/RaceLegends/Resources/Cars/"))return;
            foreach(var filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh=filter.sharedMesh;
                if(mesh==null||mesh.subMeshCount<2)continue;
                var triangles=mesh.triangles;
                mesh.subMeshCount=1;
                mesh.SetTriangles(triangles,0,true);
                var renderer=filter.GetComponent<MeshRenderer>();
                if(renderer!=null)renderer.sharedMaterials=new Material[1];
            }
        }
    }
}
