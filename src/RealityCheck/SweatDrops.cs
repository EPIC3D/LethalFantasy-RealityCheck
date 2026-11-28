using System;
using System.Collections.Generic;
using UnityEngine;

namespace RealityCheck
{
    /// <summary>
    /// Big sweat drops falling off her feet, calves and hands while she drips – the look of the "giant feet"
    /// level's sweat drops (their mesh and material, kept from the lobby), but harmless: no targeting, no burst.
    /// Not realistic (real drops stay ~5 mm), a visual on top of the shaken-off showers.
    /// </summary>
    internal class SweatDrops : MonoBehaviour
    {
        private static Mesh mesh;
        private static Material material;
        private static int scanScene = -1;
        private readonly List<(Transform t, Vector3 v, float groundY)> drops = new List<(Transform, Vector3, float)>();
        private float budget;

        private static readonly HumanBodyBones[] From =
        {
            HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot, HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg,
            HumanBodyBones.LeftHand, HumanBodyBones.RightHand, HumanBodyBones.LeftToes, HumanBodyBones.RightToes,
        };

        private void Update()
        {
            try { Tick(); } catch (Exception e) { Plugin.Log.LogWarning("[SweatDrops] " + e.Message); enabled = false; }
        }

        private void Tick()
        {
            Keep();
            float dt = Time.deltaTime;
            // Move and land the falling drops.
            for (int i = drops.Count - 1; i >= 0; i--)
            {
                var (t, v, gy) = drops[i];
                if (t == null) { drops.RemoveAt(i); continue; }
                v += Physics.gravity * dt;
                t.position += v * dt;
                if (t.position.y <= gy) { Destroy(t.gameObject); drops.RemoveAt(i); continue; }
                drops[i] = (t, v, gy);
            }
            if (mesh == null || material == null || !Plugin.SweatDropsOn.Value || !Plugin.HeatGameplay.Value || !Plugin.FeelEnabled.Value) return;
            bool lobby = SetupManager.Instance != null && SetupManager.Instance.isLobby;
            if (lobby || PauseMenu.IsPaused) return;

            foreach (var g in PausePanel.Giantesses())
            {
                var body = Plugin.BodyOf(Plugin.CharacterOf(g));
                if (!FeelPanel.HerDrip.TryGetValue(body.name, out double kg) || kg <= 0 || g.animator == null) continue;
                float h = Plugin.HeightOf(g);
                if (h < 30) continue;
                // A few drops a second when she drips a little, up to ~6 per second drenched.
                budget += dt * (float)Math.Min(6, 0.5 + Math.Log10(1 + kg) * 1.5);
                while (budget >= 1 && drops.Count < 80)
                {
                    budget -= 1;
                    var bone = g.animator.GetBoneTransform(From[UnityEngine.Random.Range(0, From.Length)]);
                    if (bone == null) continue;
                    float units = g.headTransform != null ? g.headTransform.position.y - g.transform.position.y : 1;
                    // The giant-feet level's sizes (0.5 … 10): the wetter she is, the more of the big ones.
                    float wet = (float)Math.Min(1, Math.Log10(1 + kg) / 4);   // ~10 000 kg/s: drenched giantesses
                    float roll = UnityEngine.Random.value * (0.35f + 0.65f * wet);
                    float tier = roll < 0.25f ? 0.5f : roll < 0.5f ? 0.75f : roll < 0.75f ? 1.5f : roll < 0.92f ? 5f : 10f;
                    float size = units * 0.0025f * tier * UnityEngine.Random.Range(0.85f, 1.15f);
                    var go = new GameObject("RealityCheck_SweatDrop");
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    go.AddComponent<MeshRenderer>().sharedMaterial = material;
                    go.transform.position = bone.position + UnityEngine.Random.insideUnitSphere * size * 2;
                    go.transform.localScale = Vector3.one * size;
                    float gy = Physics.Raycast(go.transform.position, Vector3.down, out var hit, 10000, ~0, QueryTriggerInteraction.Ignore)
                        && hit.collider.GetComponentInParent<Giantess>() == null ? hit.point.y : g.transform.position.y;
                    drops.Add((go.transform, Vector3.zero, gy));
                }
                budget = Math.Min(budget, 1);
            }
        }

        /// <summary>The drop's mesh and material from the "giant feet" (shoe) level, found once in the lobby.</summary>
        private static void Keep()
        {
            int sc = UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
            if (mesh != null || sc == scanScene) return;   // look once per scene until found
            scanScene = sc;
            foreach (var shoe in Resources.FindObjectsOfTypeAll<LevelEnvironmentShoe>())
            {
                var p = shoe.sweatGameObject != null ? shoe.sweatGameObject.GetComponentInChildren<SweatProjectile>(true) : null;
                var r = p != null ? p.meshRenderer : null;
                var f = r != null ? r.GetComponent<MeshFilter>() : null;
                if (f == null || f.sharedMesh == null) continue;
                mesh = f.sharedMesh;
                material = r.sharedMaterial;
                Plugin.Log.LogInfo($"[SweatDrops] drop look kept ('{mesh.name}', '{material?.name}')");
                break;
            }
        }
    }
}
