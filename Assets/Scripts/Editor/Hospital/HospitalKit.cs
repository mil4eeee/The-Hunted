using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEngine.Rendering;

namespace TheHunted.EditorTools
{
    internal static class HospitalKit
    {
        const string Maps = "Assets/Art/Textures/Hospital/";
        const string Materials = "Assets/Art/Materials/Hospital/";
        const string Pieces = "Assets/Prefabs/Environment/Hospital/";
        internal static readonly Dictionary<string, GameObject> Parts = new();

        static Texture2D Map(string name, string kind)
        {
            string path = Maps + name + "-" + kind + ".png";
            if (!File.Exists(path)) return null;
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = kind == "Normal" ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = kind == "Color";
            importer.maxTextureSize = 1024;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        internal static Material Finish(string name, Color tint, bool textured = false, float glow = 0)
        {
            string path = Materials + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat) return mat;
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.SetColor("_BaseColor", tint);
            mat.SetFloat("_Smoothness", .28f);
            if (textured)
            {
                mat.SetTexture("_BaseMap", Map(name, "Color"));
                mat.SetTexture("_BumpMap", Map(name, "Normal"));
                mat.SetTexture("_MetallicGlossMap", Map(name, "Mask"));
                mat.SetFloat("_Metallic", 1);
                mat.SetFloat("_Smoothness", 1);
                mat.EnableKeyword("_NORMALMAP");
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                var ao = Map(name, "AO");
                if (ao)
                {
                    mat.SetTexture("_OcclusionMap", ao);
                    mat.EnableKeyword("_OCCLUSIONMAP");
                }
            }
            if (glow > 0)
            {
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                mat.SetColor("_EmissionColor", tint * glow);
                if (textured) mat.SetTexture("_EmissionMap", mat.GetTexture("_BaseMap"));
            }
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        static string Atlas(string id) => id switch
        {
            "tile_corner" or "tile_wall" or "tile_wall_half" or "tile_window" or "pillar" => "Walls_1",
            "tile_doorway_1" or "tile_doorway_2" => "Doorway_1",
            "door_1" or "door_2" => "Door_1",
            "floor_tile_1" or "floor_tile_2" => "Floors_1",
            "ceiling_tile" => "ceiling_1",
            "ceiling_light" => "Ceiling_light",
            "Exit_sign" => "exit_sign",
            "IV_Bag_holder" => "Iv_pole",
            "IV_Bag" => "Iv_bag",
            "Magazine1" => "Magazine",
            "bed" or "wheel_chair" => id,
            _ => "Chairs_table_1"
        };

        internal static void Prepare()
        {
            Parts.Clear();
            foreach (string file in Directory.GetFiles("Assets/Art/Models/Hospital", "*.fbx"))
            {
                string id = Path.GetFileNameWithoutExtension(file);
                string path = Pieces + id + ".prefab";
                Parts[id] = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (Parts[id]) continue;
                var root = new GameObject(id);
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(file.Replace('\\','/'));
                var mesh = (GameObject)PrefabUtility.InstantiatePrefab(model);
                mesh.transform.SetParent(root.transform, false);
                var renderers = mesh.GetComponentsInChildren<MeshRenderer>();
                var bounds = renderers.First().bounds;
                var finish = Finish(Atlas(id), Color.white, true,
                    id == "Exit_sign" ? .85f : id == "ceiling_light" ? .42f : 0);
                foreach (var r in renderers)
                {
                    bounds.Encapsulate(r.bounds);
                    r.sharedMaterials = r.sharedMaterials.Select(m =>
                        m && m.name.StartsWith("Window") ? Finish("Smoked glass", new Color(.09f,.16f,.17f)) : finish).ToArray();
                    PrefabUtility.RecordPrefabInstancePropertyModifications(r);
                }
                // Move the FBX pivot to the centre of its footprint at floor level.
                mesh.transform.localPosition -= new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
                PrefabUtility.RecordPrefabInstancePropertyModifications(mesh.transform);
                var size = bounds.size;
                Debug.Log("[Hospital] " + id + " " + size.ToString("F3"));
                if (id.StartsWith("tile_doorway"))
                {
                    float offset = size.x / 2 - .25f;
                    foreach (float x in new[]{-offset, offset})
                        Box(root, new Vector3(x,1.25f,0), new Vector3(.5f,2.5f,.19f));
                    Box(root, new Vector3(0,2.25f,0), new Vector3(size.x-1,.5f,.19f));
                }
                else if (id == "tile_corner")
                {
                    foreach (var filter in mesh.GetComponentsInChildren<MeshFilter>())
                        filter.gameObject.AddComponent<MeshCollider>().sharedMesh = filter.sharedMesh;
                }
                else Box(root, Vector3.up * size.y / 2, size);
                Parts[id] = PrefabUtility.SaveAsPrefabAsset(root, path);
                Object.DestroyImmediate(root);
            }
        }

        static void Box(GameObject obj, Vector3 centre, Vector3 size)
        {
            var box = obj.AddComponent<BoxCollider>();
            box.center = centre;
            box.size = size;
        }
    }
}
