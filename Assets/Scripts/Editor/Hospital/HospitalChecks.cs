using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TheHunted.EditorTools
{
    internal static class HospitalChecks
    {
        [MenuItem("Tools/The Hunted/Validate Hospital")]
        internal static void Validate()
        {
            if (SceneManager.GetActiveScene().name != "Hospital" || SceneManager.sceneCount != 1)
            {
                Debug.LogWarning("[Hospital] Open Hospital alone to check routes.");
                return;
            }
            var player = Object.FindAnyObjectByType<HospitalWalker>();
            var motor = player.GetComponent<CharacterController>();
            var start = player.transform.position;
            var queue = new Queue<Vector2Int>();
            var seen = new HashSet<Vector2Int>();
            var free = new HashSet<Vector2Int>();
            var directions = new[]{Vector2Int.right,Vector2Int.up,Vector2Int.left,Vector2Int.down};
            Physics.SyncTransforms();
            // Sample a standing capsule every quarter metre, excluding the player itself.
            var hits = new Collider[4];
            queue.Enqueue(new Vector2Int(Mathf.RoundToInt(start.x*4),Mathf.RoundToInt(start.z*4)));
            while (queue.Count > 0)
            {
                var pos = queue.Dequeue();
                if (!seen.Add(pos) || pos.x<0 || pos.y<0 || pos.x>=128 || pos.y>=104) continue;
                Vector3 p = new Vector3(pos.x*.25f,0,pos.y*.25f);
                int n = Physics.OverlapCapsuleNonAlloc(p+Vector3.up*(motor.radius+.03f),
                    p+Vector3.up*(motor.height-motor.radius),motor.radius,hits);
                if (n>1 || n==1 && hits[0]!=motor || !Physics.Raycast(p+Vector3.up*.12f,Vector3.down,.2f)) continue;
                free.Add(pos);
                foreach (var dir in directions) queue.Enqueue(pos+dir);
            }
            int failures = 0;
            void Test(float x,float z)
            {
                if (free.Contains(new Vector2Int(Mathf.RoundToInt(x*4),Mathf.RoundToInt(z*4)))) return;
                Debug.LogError("[Hospital] Blocked at "+x+", "+z);
                failures++;
            }
            for(int i=0;i<4;i++)
            {
                Test(4.5f+8*i,3);
                Test(4.5f+8*i,21.5f);
            }
            foreach(float x in new[]{2,6.5f,11.5f,16,21.5f,24.5f,30}) Test(x,13);
            Test(20.5f,1);
            int bad = 0;
            foreach(var r in Object.FindObjectsByType<MeshRenderer>())
            foreach(var mat in r.sharedMaterials)
                if(!mat || !mat.shader || !mat.shader.isSupported || mat.shader.name.Contains("Error") ||
                    (mat.IsKeywordEnabled("_NORMALMAP") && (!mat.GetTexture("_BaseMap") ||
                    !mat.GetTexture("_BumpMap") || !mat.GetTexture("_MetallicGlossMap")))) bad++;
            Debug.Log($"[Hospital] {free.Count} reachable samples, {failures}/16 blocked targets, {bad} invalid material slots.");
        }
    }
}

