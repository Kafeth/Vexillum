using UnityEngine;

namespace Vexillum.Runtime
{
    /// <summary>
    /// Telecamera da RTS con zoom continuo dalla vista ravvicinata a quella strategica.
    /// WASD/frecce per spostarsi, rotella per lo zoom, Q/E per ruotare, tasto centrale per trascinare.
    /// </summary>
    public sealed class CameraRig : MonoBehaviour
    {
        public const float MinDistance = 25f;
        public const float MaxDistance = 2200f;

        static CameraRig _instance;

        public Vector3 Pivot = Vector3.zero;
        public float Distance = 300f;
        public float Yaw = 45f;
        public bool EdgeScroll;

        Camera _cam;
        Vector3 _dragGround;
        bool _dragging;

        public static Camera Cam { get { return _instance != null ? _instance._cam : Camera.main; } }

        public static void FocusOn(Vector2 position, float distance)
        {
            if (_instance == null) return;
            _instance.Pivot = new Vector3(position.x, 0f, position.y);
            _instance.Distance = Mathf.Clamp(distance, MinDistance, MaxDistance);
        }

        public static void FocusOn(Vector2 position)
        {
            if (_instance == null) return;
            _instance.Pivot = new Vector3(position.x, 0f, position.y);
        }

        public static float Height { get { return _instance != null && _instance._cam != null ? _instance._cam.transform.position.y : 0f; } }

        void Awake()
        {
            _instance = this;
            _cam = GetComponent<Camera>();
            _cam.nearClipPlane = 0.5f;
            _cam.farClipPlane = 9000f;
            _cam.fieldOfView = 50f;
            Apply();
        }

        void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;
            bool typing = GUIUtility.keyboardControl != 0;
            float panSpeed = Distance * 1.1f;

            if (!typing)
            {
                Vector3 fwd = Quaternion.Euler(0, Yaw, 0) * Vector3.forward;
                Vector3 right = Quaternion.Euler(0, Yaw, 0) * Vector3.right;
                Vector3 move = Vector3.zero;
                if (InputShim.Held(GameKey.W) || InputShim.Held(GameKey.Up)) move += fwd;
                if (InputShim.Held(GameKey.S) || InputShim.Held(GameKey.Down)) move -= fwd;
                if (InputShim.Held(GameKey.D) || InputShim.Held(GameKey.Right)) move += right;
                if (InputShim.Held(GameKey.A) || InputShim.Held(GameKey.Left)) move -= right;
                if (EdgeScroll)
                {
                    var mp = InputShim.MousePosition;
                    if (mp.x < 4) move -= right;
                    if (mp.x > Screen.width - 4) move += right;
                    if (mp.y < 4) move -= fwd;
                    if (mp.y > Screen.height - 4) move += fwd;
                }
                Pivot += move.normalized * panSpeed * dt;
                if (InputShim.Held(GameKey.Q)) Yaw -= 70f * dt;
                if (InputShim.Held(GameKey.E)) Yaw += 70f * dt;
            }

            if (!Hud.PointerOverUI)
            {
                float scroll = InputShim.Scroll;
                if (Mathf.Abs(scroll) > 0.01f)
                {
                    // Zoom verso il punto sotto il mouse
                    Vector3 before;
                    bool hit = GroundPoint(InputShim.MousePosition, out before);
                    Distance = Mathf.Clamp(Distance * Mathf.Pow(0.87f, scroll), MinDistance, MaxDistance);
                    Apply();
                    Vector3 after;
                    if (hit && GroundPoint(InputShim.MousePosition, out after)) Pivot += before - after;
                }
            }

            // Trascinamento con il tasto centrale
            if (InputShim.MouseDown(2) && GroundPoint(InputShim.MousePosition, out _dragGround)) _dragging = true;
            if (_dragging)
            {
                if (!InputShim.MouseHeld(2)) _dragging = false;
                else
                {
                    Apply();
                    if (GroundPoint(InputShim.MousePosition, out var now)) Pivot += _dragGround - now;
                }
            }

            var match = Vexillum.Runtime.GameSession.Match;
            float limit = match != null ? match.Map.Half * 1.1f : 1000f;
            Pivot.x = Mathf.Clamp(Pivot.x, -limit, limit);
            Pivot.z = Mathf.Clamp(Pivot.z, -limit, limit);
            // Il perno segue il terreno, smorzato: la telecamera non sobbalza sulle creste
            float ground = match != null ? match.Map.HeightAt(Pivot.x, Pivot.z) : 0f;
            Pivot.y = Mathf.Lerp(Pivot.y, ground, 1f - Mathf.Exp(-dt * 6f));
            Apply();
        }

        void Apply()
        {
            if (_cam == null) return;
            float t = Mathf.InverseLerp(MinDistance, MaxDistance, Distance);
            float pitch = Mathf.Lerp(42f, 72f, Mathf.Sqrt(t));
            var rot = Quaternion.Euler(pitch, Yaw, 0f);
            _cam.transform.rotation = rot;
            _cam.transform.position = Pivot + rot * new Vector3(0f, 0f, -Distance);
        }

        /// <summary>
        /// Punto del terreno sotto una posizione dello schermo: marcia lungo il raggio sulla griglia delle altezze del simulatore
        /// e affina con la bisezione. Senza partita usa il piano y = 0.
        /// </summary>
        public static bool GroundPoint(Vector2 screen, out Vector3 point)
        {
            point = Vector3.zero;
            var cam = Cam;
            if (cam == null) return false;
            var ray = cam.ScreenPointToRay(new Vector3(screen.x, screen.y, 0f));
            var match = Vexillum.Runtime.GameSession.Match;
            if (match == null)
            {
                var plane = new Plane(Vector3.up, Vector3.zero);
                if (!plane.Raycast(ray, out float enter)) return false;
                point = ray.GetPoint(enter);
                return true;
            }
            var map = match.Map;
            const float step = 4f;
            float prevT = 0f;
            for (float t = step; t < 12000f; t += step)
            {
                var p = ray.GetPoint(t);
                if (p.y <= map.HeightAt(p.x, p.z))
                {
                    float lo = prevT, hi = t;
                    for (int i = 0; i < 12; i++)
                    {
                        float mid = (lo + hi) * 0.5f;
                        var q = ray.GetPoint(mid);
                        if (q.y <= map.HeightAt(q.x, q.z)) hi = mid; else lo = mid;
                    }
                    point = ray.GetPoint(hi);
                    return true;
                }
                prevT = t;
                if (p.y < -50f) break;
            }
            var floor = new Plane(Vector3.up, Vector3.zero);
            if (!floor.Raycast(ray, out float e2)) return false;
            point = ray.GetPoint(e2);
            return true;
        }
    }
}
