using System;
using System.Collections.Generic;
using System.Numerics;
using Raylib_cs;

namespace Vexillum.Desktop
{
    /// <summary>
    /// Costruisce mesh a basso numero di poligoni da primitive (scatole, cilindri, coni, sfere, tetti), con colore per vertice.
    /// Ogni primitiva passa per la trasformazione corrente, così una figura si compone con traslazioni e rotazioni.
    /// </summary>
    public sealed class MeshBuilder
    {
        readonly List<Vector3> _pos = new List<Vector3>();
        readonly List<Vector3> _nor = new List<Vector3>();
        readonly List<Color> _col = new List<Color>();
        readonly List<ushort> _idx = new List<ushort>();
        /// <summary>Dati di animazione per vertice (texcoords2), solo se un modello ne ha: vedi AppendModel.</summary>
        readonly List<Vector2> _anim = new List<Vector2>();
        /// <summary>Secondo perno e vita delle figure articolate (tangenti): vedi AppendModel.</summary>
        readonly List<Vector4> _anim2 = new List<Vector4>();
        Matrix4x4 _x = Matrix4x4.Identity;
        /// <summary>Parte animata corrente per le primitive (0 = fissa) e il suo perno, già trasformato: vedi <see cref="BeginPart"/>.</summary>
        byte _part;
        Vector3 _pivot;
        readonly Stack<Matrix4x4> _stack = new Stack<Matrix4x4>();

        public int VertexCount { get { return _pos.Count; } }

        // ───────────── Trasformazioni ─────────────

        /// <summary>
        /// Le primitive seguenti fanno parte di una parte animata dallo shader: 1 e 2 = gambe (in controfase), 3 = braccio con l'arnese,
        /// che ruotano attorno all'asse X passante per <paramref name="pivot"/>. <see cref="EndPart"/> torna alle parti fisse.
        /// </summary>
        public void BeginPart(byte part, Vector3 pivot) { _part = part; _pivot = Vector3.Transform(pivot, _x); }
        public void EndPart() { _part = 0; }

        public void Push() { _stack.Push(_x); }
        public void Pop() { _x = _stack.Pop(); }
        public void Translate(float x, float y, float z) { _x = Matrix4x4.CreateTranslation(x, y, z) * _x; }
        public void Scale(float s) { _x = Matrix4x4.CreateScale(s) * _x; }
        public void Scale(float sx, float sy, float sz) { _x = Matrix4x4.CreateScale(sx, sy, sz) * _x; }
        public void RotateY(float rad) { _x = Matrix4x4.CreateRotationY(rad) * _x; }
        public void RotateX(float rad) { _x = Matrix4x4.CreateRotationX(rad) * _x; }
        public void RotateZ(float rad) { _x = Matrix4x4.CreateRotationZ(rad) * _x; }

        // ───────────── Primitive ─────────────

        /// <summary>Colore moltiplicato per una leggera ombreggiatura fissa: alto più chiaro, basso più scuro (resta utile senza lo shader).</summary>
        static Color Shade(Color c, Vector3 n, float f = 1f)
        {
            float k = (0.82f + 0.18f * n.Y) * f;
            return new Color((int)Math.Clamp(c.R * k, 0, 255), (int)Math.Clamp(c.G * k, 0, 255), (int)Math.Clamp(c.B * k, 0, 255), (int)c.A);
        }

        int AddVertex(Vector3 p, Vector3 n, Color c)
        {
            var wp = Vector3.Transform(p, _x);
            var wn = Vector3.Normalize(Vector3.TransformNormal(n, _x));
            _pos.Add(wp); _nor.Add(wn); _col.Add(Shade(c, wn));
            if (_part != 0 || _anim.Count > 0)
            {
                // Stesso formato dei modelli Blender: x = perno Y + 100 × parte, y = perno Z (lo shader ruota attorno all'asse X)
                while (_anim.Count < _pos.Count - 1) _anim.Add(Vector2.Zero);
                if (_part == 0) _anim.Add(Vector2.Zero);
                else _anim.Add(new Vector2(_pivot.Y + 100f * _part, _pivot.Z));
            }
            return _pos.Count - 1;
        }

        public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 n, Color col)
        {
            int i = AddVertex(a, n, col); AddVertex(b, n, col); AddVertex(c, n, col);
            _idx.Add((ushort)i); _idx.Add((ushort)(i + 1)); _idx.Add((ushort)(i + 2));
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, Color col)
        {
            int i = AddVertex(a, n, col); AddVertex(b, n, col); AddVertex(c, n, col); AddVertex(d, n, col);
            _idx.Add((ushort)i); _idx.Add((ushort)(i + 1)); _idx.Add((ushort)(i + 2));
            _idx.Add((ushort)i); _idx.Add((ushort)(i + 2)); _idx.Add((ushort)(i + 3));
        }

        /// <summary>Scatola con la base al centro (y da 0 a h).</summary>
        public void Box(float cx, float cy, float cz, float w, float h, float d, Color c)
        {
            float x0 = cx - w * 0.5f, x1 = cx + w * 0.5f, y0 = cy, y1 = cy + h, z0 = cz - d * 0.5f, z1 = cz + d * 0.5f;
            Quad(new Vector3(x0, y1, z0), new Vector3(x1, y1, z0), new Vector3(x1, y1, z1), new Vector3(x0, y1, z1), Vector3.UnitY, c);
            Quad(new Vector3(x0, y0, z1), new Vector3(x1, y0, z1), new Vector3(x1, y1, z1), new Vector3(x0, y1, z1), Vector3.UnitZ, c);
            Quad(new Vector3(x1, y0, z0), new Vector3(x0, y0, z0), new Vector3(x0, y1, z0), new Vector3(x1, y1, z0), -Vector3.UnitZ, c);
            Quad(new Vector3(x1, y0, z1), new Vector3(x1, y0, z0), new Vector3(x1, y1, z0), new Vector3(x1, y1, z1), Vector3.UnitX, c);
            Quad(new Vector3(x0, y0, z0), new Vector3(x0, y0, z1), new Vector3(x0, y1, z1), new Vector3(x0, y1, z0), -Vector3.UnitX, c);
        }

        /// <summary>Tronco di piramide a base rettangolare (larghezza e profondità diverse in basso e in alto).</summary>
        public void Frustum(float cx, float cy, float cz, float wBottom, float dBottom, float wTop, float dTop, float h, Color c)
        {
            var b0 = new Vector3(cx - wBottom * 0.5f, cy, cz - dBottom * 0.5f); var b1 = new Vector3(cx + wBottom * 0.5f, cy, cz - dBottom * 0.5f);
            var b2 = new Vector3(cx + wBottom * 0.5f, cy, cz + dBottom * 0.5f); var b3 = new Vector3(cx - wBottom * 0.5f, cy, cz + dBottom * 0.5f);
            var t0 = new Vector3(cx - wTop * 0.5f, cy + h, cz - dTop * 0.5f); var t1 = new Vector3(cx + wTop * 0.5f, cy + h, cz - dTop * 0.5f);
            var t2 = new Vector3(cx + wTop * 0.5f, cy + h, cz + dTop * 0.5f); var t3 = new Vector3(cx - wTop * 0.5f, cy + h, cz + dTop * 0.5f);
            Quad(t0, t1, t2, t3, Vector3.UnitY, c);
            SideQuad(b3, b2, t2, t3, c); SideQuad(b1, b0, t0, t1, c); SideQuad(b2, b1, t1, t2, c); SideQuad(b0, b3, t3, t0, c);
        }

        void SideQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color col)
        {
            var n = Vector3.Normalize(Vector3.Cross(b - a, d - a));
            Quad(a, b, c, d, n, col);
        }

        /// <summary>Cilindro (o tronco di cono) lungo Y, con base in (cx, cy, cz).</summary>
        public void Cylinder(float cx, float cy, float cz, float rBottom, float rTop, float h, int seg, Color c, bool cap = true)
        {
            float slope = (rBottom - rTop) / Math.Max(0.001f, h);
            for (int i = 0; i < seg; i++)
            {
                float a0 = i * MathF.PI * 2f / seg, a1 = (i + 1) * MathF.PI * 2f / seg;
                Vector3 d0 = new Vector3(MathF.Sin(a0), 0, MathF.Cos(a0)), d1 = new Vector3(MathF.Sin(a1), 0, MathF.Cos(a1));
                Vector3 n0 = Vector3.Normalize(new Vector3(d0.X, slope, d0.Z)), n1 = Vector3.Normalize(new Vector3(d1.X, slope, d1.Z));
                int k = AddVertex(new Vector3(cx + d0.X * rBottom, cy, cz + d0.Z * rBottom), n0, c);
                AddVertex(new Vector3(cx + d1.X * rBottom, cy, cz + d1.Z * rBottom), n1, c);
                AddVertex(new Vector3(cx + d1.X * rTop, cy + h, cz + d1.Z * rTop), n1, c);
                AddVertex(new Vector3(cx + d0.X * rTop, cy + h, cz + d0.Z * rTop), n0, c);
                _idx.Add((ushort)k); _idx.Add((ushort)(k + 1)); _idx.Add((ushort)(k + 2));
                _idx.Add((ushort)k); _idx.Add((ushort)(k + 2)); _idx.Add((ushort)(k + 3));
                if (cap && rTop > 0.001f)
                    Tri(new Vector3(cx, cy + h, cz), new Vector3(cx + d1.X * rTop, cy + h, cz + d1.Z * rTop), new Vector3(cx + d0.X * rTop, cy + h, cz + d0.Z * rTop), Vector3.UnitY, c);
            }
        }

        public void Cone(float cx, float cy, float cz, float r, float h, int seg, Color c) { Cylinder(cx, cy, cz, r, 0f, h, seg, c, false); }

        /// <summary>Sfera (poco rifinita) con normali sfumate.</summary>
        public void Sphere(float cx, float cy, float cz, float r, Color c, int rings = 4, int seg = 8)
        {
            int baseIndex = _pos.Count;
            for (int j = 0; j <= rings; j++)
            {
                float v = j * MathF.PI / rings;
                for (int i = 0; i <= seg; i++)
                {
                    float u = i * MathF.PI * 2f / seg;
                    var n = new Vector3(MathF.Sin(v) * MathF.Sin(u), MathF.Cos(v), MathF.Sin(v) * MathF.Cos(u));
                    AddVertex(new Vector3(cx, cy, cz) + n * r, n, c);
                }
            }
            for (int j = 0; j < rings; j++)
                for (int i = 0; i < seg; i++)
                {
                    int a = baseIndex + j * (seg + 1) + i, b = a + 1, d = a + seg + 1, e = d + 1;
                    _idx.Add((ushort)a); _idx.Add((ushort)d); _idx.Add((ushort)b);
                    _idx.Add((ushort)b); _idx.Add((ushort)d); _idx.Add((ushort)e);
                }
        }

        /// <summary>Tetto a due falde: la cresta corre lungo Z; larghezza w (x), lunghezza l (z), altezza h.</summary>
        public void GableRoof(float cx, float cy, float cz, float w, float l, float h, Color c, float overhang = 0.4f)
        {
            float hw = w * 0.5f + overhang, hl = l * 0.5f + overhang;
            var a0 = new Vector3(cx - hw, cy, cz - hl); var a1 = new Vector3(cx - hw, cy, cz + hl);
            var b0 = new Vector3(cx + hw, cy, cz - hl); var b1 = new Vector3(cx + hw, cy, cz + hl);
            var r0 = new Vector3(cx, cy + h, cz - hl); var r1 = new Vector3(cx, cy + h, cz + hl);
            SideQuad(a0, a1, r1, r0, c);
            SideQuad(b1, b0, r0, r1, c);
            Tri(a1, b1, r1, Vector3.UnitZ, Mix(c, Color.Black, 0.25f));
            Tri(b0, a0, r0, -Vector3.UnitZ, Mix(c, Color.Black, 0.25f));
        }

        /// <summary>Segmento sottile tra due punti (asta, trave).</summary>
        public void Beam(Vector3 from, Vector3 to, float thickness, Color c)
        {
            var dir = to - from;
            float len = dir.Length();
            if (len < 1e-4f) return;
            dir /= len;
            Push();
            var up = Vector3.UnitY;
            // Riferimento locale: Y lungo il segmento
            var axis = Vector3.Cross(up, dir);
            float ang = MathF.Acos(Math.Clamp(Vector3.Dot(up, dir), -1f, 1f));
            if (axis.LengthSquared() > 1e-8f) _x = Matrix4x4.CreateFromAxisAngle(Vector3.Normalize(axis), ang) * Matrix4x4.CreateTranslation(from) * _x;
            else _x = Matrix4x4.CreateTranslation(from) * _x;
            Box(0, 0, 0, thickness, len, thickness, c);
            Pop();
        }

        /// <summary>Disco piatto scuro semitrasparente a terra: ombra morbida sotto la figura.</summary>
        /// <summary>Aggiunge triangoli non indicizzati di un modello esterno (.vxm). Alfa 250 = colore di squadra, con R come luminosità.</summary>
        public void AppendModel(Vector3[] p, Vector3[] n, Color[] c, Color team, byte[] parts = null, Vector3[] pivots = null,
            Vector3[] pivots2 = null, Vector3 waist = default)
        {
            bool anim = parts != null && pivots != null && parts.Length == p.Length && pivots.Length == p.Length;
            bool anim2 = anim && pivots2 != null && pivots2.Length == p.Length;
            if (anim) while (_anim.Count < _pos.Count) _anim.Add(Vector2.Zero);
            if (anim2) while (_anim2.Count < _pos.Count) _anim2.Add(Vector4.Zero);
            var wv = Vector3.Transform(waist, _x);
            for (int i = 0; i + 2 < p.Length; i += 3)
            {
                int k = _pos.Count;
                for (int j = 0; j < 3; j++)
                {
                    var col = c[i + j];
                    if (col.A == 250) { float f = col.R / 255f; col = new Color((int)(team.R * f), (int)(team.G * f), (int)(team.B * f), 255); }
                    if (anim)
                    {
                        // parte animata e perno (Y, Z) per lo shader: x = perno Y + 100 × parte, y = perno Z
                        var pv = Vector3.Transform(pivots[i + j], _x);
                        _anim.Add(parts[i + j] == 0 ? Vector2.Zero : new Vector2(pv.Y + 100f * parts[i + j], pv.Z));
                        if (anim2)
                        {
                            // tangente: secondo perno (Y, Z) e vita (Y, Z)
                            var q = Vector3.Transform(pivots2[i + j], _x);
                            _anim2.Add(new Vector4(q.Y, q.Z, wv.Y, wv.Z));
                        }
                    }
                    _pos.Add(Vector3.Transform(p[i + j], _x));
                    _nor.Add(Vector3.Normalize(Vector3.TransformNormal(n[i + j], _x)));
                    _col.Add(col);
                }
                _idx.Add((ushort)k); _idx.Add((ushort)(k + 1)); _idx.Add((ushort)(k + 2));
            }
        }

        public void BlobShadow(float cx, float cz, float rx, float rz, int alpha = 60)
        {
            // con le ombre vere del sole resta solo un'ombra di contatto, più piccola e leggera
            rx *= 0.7f; rz *= 0.7f;
            var c = new Color(0, 0, 0, alpha / 2);
            const int seg = 10;
            // parte 28: lo shader la toglie quando il corpo è a terra (caduti), sennò il disco si raddrizzerebbe col corpo
            while (_anim.Count < _pos.Count) _anim.Add(Vector2.Zero);
            for (int i = 0; i < seg; i++)
            {
                float a0 = i * MathF.PI * 2f / seg, a1 = (i + 1) * MathF.PI * 2f / seg;
                int k = _pos.Count;
                _pos.Add(Vector3.Transform(new Vector3(cx, 0.12f, cz), _x)); _nor.Add(Vector3.UnitY); _col.Add(c);
                _pos.Add(Vector3.Transform(new Vector3(cx + MathF.Sin(a1) * rx, 0.12f, cz + MathF.Cos(a1) * rz), _x)); _nor.Add(Vector3.UnitY); _col.Add(c);
                _pos.Add(Vector3.Transform(new Vector3(cx + MathF.Sin(a0) * rx, 0.12f, cz + MathF.Cos(a0) * rz), _x)); _nor.Add(Vector3.UnitY); _col.Add(c);
                _idx.Add((ushort)k); _idx.Add((ushort)(k + 1)); _idx.Add((ushort)(k + 2));
                for (int j = 0; j < 3; j++) _anim.Add(new Vector2(2800f, 0f));
            }
        }

        public static Color Mix(Color a, Color b, float t)
        {
            t = Math.Clamp(t, 0f, 1f);
            return new Color((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t), (int)a.A);
        }

        // ───────────── Mesh Raylib ─────────────

        public unsafe Mesh Build(bool dynamic = false)
        {
            if (_pos.Count > 65000) throw new InvalidOperationException("Mesh troppo grande: " + _pos.Count);
            var mesh = new Mesh();
            mesh.VertexCount = _pos.Count;
            mesh.TriangleCount = _idx.Count / 3;
            mesh.Vertices = (float*)Raylib.MemAlloc((uint)(_pos.Count * 3 * sizeof(float)));
            mesh.Normals = (float*)Raylib.MemAlloc((uint)(_pos.Count * 3 * sizeof(float)));
            mesh.Colors = (byte*)Raylib.MemAlloc((uint)(_pos.Count * 4));
            mesh.Indices = (ushort*)Raylib.MemAlloc((uint)(_idx.Count * sizeof(ushort)));
            for (int i = 0; i < _pos.Count; i++)
            {
                mesh.Vertices[i * 3] = _pos[i].X; mesh.Vertices[i * 3 + 1] = _pos[i].Y; mesh.Vertices[i * 3 + 2] = _pos[i].Z;
                mesh.Normals[i * 3] = _nor[i].X; mesh.Normals[i * 3 + 1] = _nor[i].Y; mesh.Normals[i * 3 + 2] = _nor[i].Z;
                mesh.Colors[i * 4] = _col[i].R; mesh.Colors[i * 4 + 1] = _col[i].G; mesh.Colors[i * 4 + 2] = _col[i].B; mesh.Colors[i * 4 + 3] = _col[i].A;
            }
            for (int i = 0; i < _idx.Count; i++) mesh.Indices[i] = _idx[i];
            if (_anim.Count > 0)
            {
                while (_anim.Count < _pos.Count) _anim.Add(Vector2.Zero);
                mesh.TexCoords2 = (float*)Raylib.MemAlloc((uint)(_pos.Count * 2 * sizeof(float)));
                for (int i = 0; i < _pos.Count; i++) { mesh.TexCoords2[i * 2] = _anim[i].X; mesh.TexCoords2[i * 2 + 1] = _anim[i].Y; }
            }
            if (_anim2.Count > 0)
            {
                while (_anim2.Count < _pos.Count) _anim2.Add(Vector4.Zero);
                mesh.Tangents = (float*)Raylib.MemAlloc((uint)(_pos.Count * 4 * sizeof(float)));
                for (int i = 0; i < _pos.Count; i++)
                {
                    mesh.Tangents[i * 4] = _anim2[i].X; mesh.Tangents[i * 4 + 1] = _anim2[i].Y;
                    mesh.Tangents[i * 4 + 2] = _anim2[i].Z; mesh.Tangents[i * 4 + 3] = _anim2[i].W;
                }
            }
            Raylib.UploadMesh(ref mesh, dynamic);
            return mesh;
        }
    }
}
