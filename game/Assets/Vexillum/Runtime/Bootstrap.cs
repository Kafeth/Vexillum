using UnityEngine;

namespace Vexillum.Runtime
{
    /// <summary>
    /// Avvio senza scene preparate: premendo Play in qualunque scena (anche vuota) il gioco crea
    /// telecamera, luce, terreno, input e interfaccia. Il mondo ECS è creato da Entities.
    /// </summary>
    public static class Bootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            // Necessario con "Enter Play Mode Options" senza ricaricamento del dominio
            MatchContext.Reset();
            PlayerCommands.Paused = false;
            PlayerCommands.GameSpeed = 1f;
            PlayerCommands.Dragging = false;
            Hud.PointerOverUI = false;
            RenderSystem.ShowSoldiers = true;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            if (Object.FindFirstObjectByType<VexillumApp>() != null) return;
            var go = new GameObject("Vexillum");
            Object.DontDestroyOnLoad(go);
            go.AddComponent<VexillumApp>();
        }
    }

    public sealed class VexillumApp : MonoBehaviour
    {
        void Awake()
        {
            Application.targetFrameRate = 144;
            QualitySettings.vSyncCount = 1;
            QualitySettings.shadowDistance = 600f;
            Time.timeScale = 1f;

            // Telecamera
            var cam = Camera.main;
            if (cam == null)
            {
                var camGo = new GameObject("Telecamera");
                camGo.tag = "MainCamera";
                cam = camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
            }
            DontDestroyOnLoad(cam.gameObject);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.55f, 0.66f, 0.74f);
            if (cam.GetComponent<CameraRig>() == null) cam.gameObject.AddComponent<CameraRig>();

            // Luce: una direzionale con ombre morbide
            Light sun = null;
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional) { sun = l; break; }
            if (sun == null)
            {
                var lightGo = new GameObject("Sole");
                sun = lightGo.AddComponent<Light>();
                sun.type = LightType.Directional;
            }
            DontDestroyOnLoad(sun.gameObject);
            sun.transform.rotation = Quaternion.Euler(52f, -35f, 0f);
            sun.intensity = 1.15f;
            sun.color = new Color(1f, 0.96f, 0.88f);
            sun.shadows = LightShadows.Soft;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.46f, 0.48f, 0.52f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = cam.backgroundColor;
            RenderSettings.fogStartDistance = 1800f;
            RenderSettings.fogEndDistance = 5200f;

            // Hud prima di tutto: calcola PointerOverUI per camera e comandi
            gameObject.AddComponent<Hud>();
            gameObject.AddComponent<WorldView>();
            gameObject.AddComponent<PlayerCommands>();
        }
    }
}
