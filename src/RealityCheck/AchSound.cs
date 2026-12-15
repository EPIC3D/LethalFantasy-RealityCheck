using UnityEngine;

namespace RealityCheck
{
    /// <summary>
    /// The achievement sound: the explosion of the game's statue trap (TrapExplosiveEnemy), played flat (2D)
    /// and quieter, like a firework. The clip is kept once a map with such a trap has been loaded; until then
    /// the game's "buff success" UI sound stands in.
    /// </summary>
    internal static class AchSound
    {
        private static AudioClip clip;
        private static AudioSource source;
        private static float nextScan;
        private static int scanScene = -1, scansLeft;

        /// <summary>Look for the trap's explosion clip: a few times after each map loads (never in the lobby,
        /// which has no traps). Resources.FindObjectsOfTypeAll walks every loaded object, so it must not repeat
        /// on a timer forever – that caused a periodic hitch.</summary>
        internal static void Scan()
        {
            if (clip != null) return;
            if (SetupManager.Instance != null && SetupManager.Instance.isLobby) return;
            int sc = UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
            if (sc != scanScene) { scanScene = sc; scansLeft = 3; nextScan = Time.unscaledTime + 2f; }
            if (scansLeft <= 0 || Time.unscaledTime < nextScan) return;
            scansLeft--;
            nextScan = Time.unscaledTime + 8f;   // traps spawn shortly after the map: 2 s, 10 s, 18 s after load
            try
            {
                foreach (var trap in Resources.FindObjectsOfTypeAll<TrapExplosiveEnemy>())
                {
                    if (trap == null || trap.prefab == null) continue;
                    foreach (var r in trap.prefab.GetComponentsInChildren<AudioRandomizer>(true))
                    {
                        var c = r.soundClip != null ? r.soundClip : r.audioSource != null ? r.audioSource.clip : null;
                        if (c == null) continue;
                        clip = c;
                        Plugin.Log.LogInfo($"[AchSound] statue trap explosion kept: '{c.name}'");
                        return;
                    }
                    foreach (var a in trap.prefab.GetComponentsInChildren<AudioSource>(true))
                        if (a.clip != null) { clip = a.clip; Plugin.Log.LogInfo($"[AchSound] statue trap explosion kept: '{clip.name}'"); return; }
                }
            }
            catch (System.Exception e) { Plugin.Log.LogWarning("[AchSound] " + e.Message); }
        }

        internal static void Play()
        {
            Scan();
            if (clip == null)
            {
                if (GameUI.Instance != null) GameUI.Instance.PlayUISound(SoundType.EnchantmentBuffSuccess, 0.6f);
                return;
            }
            if (source == null)
            {
                var go = new GameObject("RealityCheck_AchSound");
                Object.DontDestroyOnLoad(go);
                go.hideFlags = HideFlags.HideAndDontSave;
                source = go.AddComponent<AudioSource>();
                source.spatialBlend = 0;   // flat: heard the same everywhere
                source.playOnAwake = false;
            }
            source.pitch = 1.15f;           // a little lighter, more firework than bomb
            source.PlayOneShot(clip, 0.45f);
        }
    }
}
