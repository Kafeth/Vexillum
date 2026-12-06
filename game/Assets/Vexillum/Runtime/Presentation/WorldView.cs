using System.Collections.Generic;
using UnityEngine;
using Vexillum.Core;
using Vexillum.Core.Sim;

namespace Vexillum.Runtime
{
    /// <summary>
    /// Disegna lo stato del simulatore con il GPU instancing (nessun GameObject per unità): soldati interpolati tra un passo e
    /// l'altro, stendardi, edifici, proiettili, anelli di selezione, destinazioni e anteprima di costruzione.
    /// Le unità e gli edifici nemici si vedono solo dove la squadra del giocatore vede (edifici: una volta scoperti).
    /// </summary>
    [DefaultExecutionOrder(20)]
    public sealed class WorldView : MonoBehaviour
    {
        public static WorldView Instance { get; private set; }
        /// <summary>Oltre questa distanza dalla telecamera i blocchi di figure diventano parallelepipedi.</summary>
        public const float FarDistance = 420f;

        // Posizioni dei soldati al passo precedente e corrente, ordinate per id (come nel simulatore) per interpolare
        uint[] _prevId = new uint[0], _curId = new uint[0];
        float[] _prevX = new float[0], _prevZ = new float[0], _curX = new float[0], _curZ = new float[0];
        int _prevN, _curN;
        long _lastStep = -1;
        SimMatch _lastMatch;

        readonly HashSet<ushort> _visibleEnemies = new HashSet<ushort>();
        readonly Dictionary<long, List<Matrix4x4>> _batches = new Dictionary<long, List<Matrix4x4>>();
        readonly List<long> _batchKeys = new List<long>();

        /// <summary>Anteprima di costruzione impostata dall'input (-1 = nessuna).</summary>
        public static int GhostKind = -1;
        public static Vector3 GhostPos;
        public static bool GhostValid;

        void Awake() { Instance = this; }
        void OnDestroy() { if (Instance == this) Instance = null; }

        void LateUpdate()
        {
            var match = GameSession.Match;
            if (match == null) { _lastMatch = null; return; }
            if (match != _lastMatch) { _lastMatch = match; _lastStep = -1; _prevN = _curN = 0; }
            if (match.StepCount != _lastStep) Capture(match);

            foreach (var k in _batchKeys) _batches[k].Clear();
            DrawSoldiers(match);
            DrawRegimentMarks(match);
            DrawBuildings(match);
            DrawProjectiles(match);
            DrawGhost();
            Flush();
        }

        // ───────────── Interpolazione e visibilità ─────────────

        void Capture(SimMatch match)
        {
            bool first = _lastStep < 0;
            // Il corrente diventa il precedente, poi si copia lo stato nuovo
            var ti = _prevId; _prevId = _curId; _curId = ti;
            var tx = _prevX; _prevX = _curX; _curX = tx;
            var tz = _prevZ; _prevZ = _curZ; _curZ = tz;
            _prevN = _curN;
            int n = match.SoldierCount;
            if (_curId.Length < n)
            {
                int cap = Mathf.NextPowerOfTwo(n);
                _curId = new uint[cap]; _curX = new float[cap]; _curZ = new float[cap];
            }
            for (int i = 0; i < n; i++)
            {
                _curId[i] = match.SoldierId(i);
                _curX[i] = match.SoldierX(i);
                _curZ[i] = match.SoldierZ(i);
            }
            _curN = n;
            if (first) { _prevId = (uint[])_curId.Clone(); _prevX = (float[])_curX.Clone(); _prevZ = (float[])_curZ.Clone(); _prevN = n; }
            _lastStep = match.StepCount;

            _visibleEnemies.Clear();
            bool all = !FogActive(match);
            foreach (var r in match.Regiments)
            {
                if (r.Team == GameSession.PlayerTeam || r.Alive <= 0) continue;
                if (all || match.IsVisibleTo(GameSession.PlayerTeam, r.Centroid, RegimentRadius(r))) _visibleEnemies.Add(r.Id);
            }
        }

        /// <summary>Nebbia di guerra attiva: solo se il giocatore comanda una squadra e non l'ha spenta (F2).</summary>
        public static bool FogActive(SimMatch match) { return !TerrainView.FogOff && match.Settings.HumanA; }

        public bool IsRegimentVisible(SimRegiment r)
        {
            return r.Team == GameSession.PlayerTeam || _visibleEnemies.Contains(r.Id);
        }

        public static bool IsBuildingVisible(SimMatch match, SimBuilding b)
        {
            return b.Team == GameSession.PlayerTeam || !FogActive(match) || match.IsBuildingKnown(GameSession.PlayerTeam, b);
        }

        /// <summary>Raggio approssimato dell'area occupata dal reggimento (m).</summary>
        public static float RegimentRadius(SimRegiment r)
        {
            int cols = Mathf.Max(1, r.Columns);
            int rows = Mathf.Max(1, Mathf.CeilToInt(r.Alive / (float)cols));
            return 0.5f * Mathf.Sqrt(cols * cols + rows * rows) * r.Spacing + 4f;
        }

        /// <summary>Posizione interpolata del soldato <paramref name="i"/> del passo corrente.</summary>
        Vector2 SoldierPos(int i, ref int prevCursor, float alpha)
        {
            uint id = _curId[i];
            while (prevCursor < _prevN && _prevId[prevCursor] < id) prevCursor++;
            float x = _curX[i], z = _curZ[i];
            if (prevCursor < _prevN && _prevId[prevCursor] == id)
            {
                x = Mathf.Lerp(_prevX[prevCursor], x, alpha);
                z = Mathf.Lerp(_prevZ[prevCursor], z, alpha);
            }
            return new Vector2(x, z);
        }

        // ───────────── Lotti di instancing ─────────────

        // meshKind: 0 unità vicine, 1 unità lontane, 2 edifici, 3 varie (indice: 0 stendardo, 1 anello, 2 freccia, 3 pietra, 4 ponteggio, 5 quadrato)
        // material: 0 squadra/scuro/chiaro per submesh, 1 oro al posto del chiaro, 2 selezione, 3 campo, 4 fantasma valido, 5 fantasma non valido
        List<Matrix4x4> Batch(int meshKind, int meshIndex, int team, int submesh, int material)
        {
            long key = ((long)meshKind << 40) | ((long)meshIndex << 24) | ((long)(team + 1) << 16) | ((long)submesh << 8) | (long)material;
            if (!_batches.TryGetValue(key, out var list))
            {
                list = new List<Matrix4x4>(64);
                _batches[key] = list;
                _batchKeys.Add(key);
            }
            return list;
        }

        void AddMesh(int meshKind, int meshIndex, int team, Matrix4x4 m, int material = 0)
        {
            for (int s = 0; s < 3; s++) Batch(meshKind, meshIndex, team, s, material).Add(m);
        }

        void Flush()
        {
            var a = RenderAssets.Instance;
            foreach (var key in _batchKeys)
            {
                var list = _batches[key];
                if (list.Count == 0) continue;
                int meshKind = (int)(key >> 40), meshIndex = (int)((key >> 24) & 0xFFFF), team = (int)((key >> 16) & 0xFF) - 1;
                int submesh = (int)((key >> 8) & 0xFF), material = (int)(key & 0xFF);
                Mesh mesh;
                switch (meshKind)
                {
                    case 0: mesh = a.Units[meshIndex]; break;
                    case 1: mesh = a.UnitsFar[meshIndex]; break;
                    case 2: mesh = a.Buildings[meshIndex]; break;
                    default:
                        mesh = meshIndex == 0 ? a.Banner : meshIndex == 1 ? a.Ring : meshIndex == 2 ? a.Arrow : meshIndex == 3 ? a.Stone : meshIndex == 4 ? a.Scaffold : a.Quad;
                        break;
                }
                if (submesh >= mesh.subMeshCount || mesh.GetIndexCount(submesh) == 0) continue;
                Material mat;
                switch (material)
                {
                    case 1: mat = submesh == RenderAssets.SubLight ? a.Gold : a.SubmeshMaterial(team, submesh); break;
                    case 2: mat = a.Selection; break;
                    case 3: mat = a.Field; break;
                    case 4: mat = a.Ghost; break;
                    case 5: mat = a.GhostBad; break;
                    default: mat = a.SubmeshMaterial(team, submesh); break;
                }
                var rp = a.Params(mat, meshKind == 0 || meshKind == 2);
                for (int start = 0; start < list.Count; start += 1023)
                    Graphics.RenderMeshInstanced(rp, mesh, submesh, list, Mathf.Min(1023, list.Count - start), start);
            }
        }

        // ───────────── Disegno ─────────────

        void DrawSoldiers(SimMatch match)
        {
            var cam = CameraRig.Cam;
            Vector3 camPos = cam != null ? cam.transform.position : Vector3.zero;
            float alpha = GameSession.Instance != null ? GameSession.Instance.Alpha : 1f;
            int n = Mathf.Min(_curN, match.SoldierCount);
            int prevCursor = 0;
            for (int i = 0; i < n; i++)
            {
                var r = match.SoldierRegiment(i);
                var pos = SoldierPos(i, ref prevCursor, alpha);
                if (r == null || r.Alive <= 0 || !IsRegimentVisible(r)) continue;
                var p = new Vector3(pos.x, match.Map.HeightAt(pos.x, pos.y), pos.y);
                var f = new Vector3(r.Facing.X, 0f, r.Facing.Y);
                if (f.sqrMagnitude < 1e-4f) f = Vector3.forward;
                var rot = Quaternion.LookRotation(f, Vector3.up);
                bool far = (camPos - p).sqrMagnitude > FarDistance * FarDistance;
                AddMesh(far ? 1 : 0, (int)r.Class, r.Team, Matrix4x4.TRS(p, rot, Vector3.one), r.Class == UnitClass.Speciale ? 1 : 0);
            }
        }

        void DrawRegimentMarks(SimMatch match)
        {
            var input = PlayerInput.Instance;
            foreach (var r in match.Regiments)
            {
                if (r.Alive <= 0 || !IsRegimentVisible(r)) continue;
                var c = r.Centroid;
                float y = match.Map.HeightAt(c.X, c.Y);
                // Stendardo dietro il centro, abbastanza alto da vedersi da lontano
                float bx = c.X - r.Facing.X * r.Spacing * 0.6f, bz = c.Y - r.Facing.Y * r.Spacing * 0.6f;
                float scale = Mathf.Clamp(Mathf.Sqrt(r.MaxSoldiers) * 0.45f, 0.8f, 2f);
                AddMesh(3, 0, r.Team, Matrix4x4.TRS(new Vector3(bx, match.Map.HeightAt(bx, bz), bz), Quaternion.Euler(0f, 90f, 0f), Vector3.one * scale), r.Class == UnitClass.Speciale ? 1 : 0);
                if (input != null && input.Selected.Contains(r.Id))
                {
                    float rad = RegimentRadius(r);
                    Batch(3, 1, r.Team, 0, 2).Add(Matrix4x4.TRS(new Vector3(c.X, y + 0.6f, c.Y), Quaternion.identity, new Vector3(rad, 1f, rad)));
                    if (r.Team == GameSession.PlayerTeam && r.Order.Active)
                    {
                        var d = r.Order.Destination;
                        Batch(3, 1, r.Team, 0, 2).Add(Matrix4x4.TRS(new Vector3(d.X, match.Map.HeightAt(d.X, d.Y) + 0.6f, d.Y), Quaternion.identity, new Vector3(4f, 1f, 4f)));
                    }
                }
            }
            var td = match.Teams[GameSession.PlayerTeam];
            if (td.HasRally && match.Settings.HumanA)
            {
                var p = td.Rally;
                AddMesh(3, 0, GameSession.PlayerTeam, Matrix4x4.TRS(new Vector3(p.X, match.Map.HeightAt(p.X, p.Y), p.Y), Quaternion.Euler(0f, 90f, 0f), Vector3.one * 0.7f), 1);
            }
        }

        void DrawBuildings(SimMatch match)
        {
            ushort selB = PlayerInput.Instance != null ? PlayerInput.Instance.SelectedBuilding : (ushort)0;
            foreach (var b in match.Buildings)
            {
                if (b.Destroyed || !IsBuildingVisible(match, b)) continue;
                var p = new Vector3(b.Pos.X, match.Map.HeightAt(b.Pos.X, b.Pos.Y), b.Pos.Y);
                var rot = b.Kind == BuildingKind.Muro ? WallRotation(match, b) : Quaternion.identity;
                float progress = b.Complete || b.BuildTime <= 0f ? 1f : Mathf.Clamp01(1f - b.BuildLeft / b.BuildTime);
                if (b.Kind == BuildingKind.Fattoria)
                {
                    float r = b.Radius * 1.8f;
                    Batch(3, 5, b.Team, 0, 3).Add(Matrix4x4.TRS(p + new Vector3(0.6f, 0.15f, 0.6f), Quaternion.identity, new Vector3(r, 1f, r)));
                }
                AddMesh(2, (int)b.Kind, b.Team, Matrix4x4.TRS(p, rot, new Vector3(1f, b.Complete ? 1f : Mathf.Max(0.12f, progress), 1f)));
                if (!b.Complete)
                {
                    float r = b.Radius * 0.8f;
                    AddMesh(3, 4, b.Team, Matrix4x4.TRS(p, Quaternion.identity, new Vector3(r, Mathf.Max(3f, r), r)));
                }
                if (b.Id == selB)
                    Batch(3, 1, b.Team, 0, 2).Add(Matrix4x4.TRS(p + Vector3.up * 0.6f, Quaternion.identity, new Vector3(b.Radius + 3f, 1f, b.Radius + 3f)));
            }
        }

        /// <summary>Un segmento di muro si allinea al segmento della stessa squadra più vicino.</summary>
        static Quaternion WallRotation(SimMatch match, SimBuilding wall)
        {
            SimBuilding best = null;
            float bestD = (GameRules.WallSpacing * 1.8f) * (GameRules.WallSpacing * 1.8f);
            foreach (var o in match.Buildings)
            {
                if (o == wall || o.Kind != BuildingKind.Muro || o.Team != wall.Team || o.Destroyed) continue;
                float d = Vec2.DistanceSq(o.Pos, wall.Pos);
                if (d < bestD) { bestD = d; best = o; }
            }
            if (best == null) return Quaternion.identity;
            var dir = new Vector3(best.Pos.X - wall.Pos.X, 0f, best.Pos.Y - wall.Pos.Y);
            return Quaternion.LookRotation(dir.normalized, Vector3.up) * Quaternion.Euler(0f, 90f, 0f);
        }

        void DrawProjectiles(SimMatch match)
        {
            bool fog = FogActive(match);
            int n = match.ProjectileCount;
            for (int i = 0; i < n; i++)
            {
                if (!match.GetProjectile(i, out float x, out float h, out float z, out float vx, out float vy, out float vz, out bool heavy)) continue;
                if (fog && !match.IsVisibleTo(GameSession.PlayerTeam, new Vec2(x, z), 20f)) continue;
                var p = new Vector3(x, match.Map.HeightAt(x, z) + h, z);
                var v = new Vector3(vx, vy, vz);
                var rot = v.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(v.normalized, Vector3.up) : Quaternion.identity;
                AddMesh(3, heavy ? 3 : 2, -1, Matrix4x4.TRS(p, rot, Vector3.one * (heavy ? 1.2f : 2f)));
            }
        }

        void DrawGhost()
        {
            if (GhostKind < 0) return;
            int mat = GhostValid ? 4 : 5;
            AddMesh(2, GhostKind, GameSession.PlayerTeam, Matrix4x4.TRS(GhostPos, Quaternion.identity, Vector3.one), mat);
            float r = GameRules.BuildingRadiusOf((BuildingKind)GhostKind);
            Batch(3, 1, GameSession.PlayerTeam, 0, mat).Add(Matrix4x4.TRS(GhostPos + Vector3.up * 0.5f, Quaternion.identity, new Vector3(r + 2f, 1f, r + 2f)));
            if (GhostKind == (int)BuildingKind.Granaio)
            {
                float reach = GameRules.GranaryReach;
                Batch(3, 1, GameSession.PlayerTeam, 0, 2).Add(Matrix4x4.TRS(GhostPos + Vector3.up * 0.5f, Quaternion.identity, new Vector3(reach, 1f, reach)));
            }
        }
    }
}
