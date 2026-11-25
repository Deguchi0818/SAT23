using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SAT23.Arena
{
    // Batches all chain links, guides, charge arcs and hit effects into one mesh.
    internal sealed class ArenaStrokes
    {
        private readonly List<Vector3> vertices = new List<Vector3>(2048);
        private readonly List<Color32> colors = new List<Color32>(2048);
        private readonly List<int> triangles = new List<int>(3072);
        private readonly Mesh mesh;

        public ArenaStrokes(Transform parent, Material material)
        {
            var go = new GameObject("Chains and effects");
            go.transform.SetParent(parent, false);
            mesh = new Mesh { name = "Arena lines" };
            mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.sortingOrder = 4;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        public void Clear() { vertices.Clear(); colors.Clear(); triangles.Clear(); }

        public void Line(Vector2 a, Vector2 b, float width, Color32 color)
        {
            Vector2 d = b - a;
            if (d.sqrMagnitude < 0.0001f) return;
            Vector2 n = new Vector2(-d.y, d.x).normalized * (width * 0.5f);
            int i = vertices.Count;
            vertices.Add((a + n) * ArenaView.Unit);
            vertices.Add((b + n) * ArenaView.Unit);
            vertices.Add((b - n) * ArenaView.Unit);
            vertices.Add((a - n) * ArenaView.Unit);
            colors.Add(color); colors.Add(color); colors.Add(color); colors.Add(color);
            triangles.Add(i); triangles.Add(i + 1); triangles.Add(i + 2);
            triangles.Add(i); triangles.Add(i + 2); triangles.Add(i + 3);
        }

        public void Dashes(Vector2 a, Vector2 b, float on, float off, float width, Color32 color)
        {
            Vector2 d = b - a;
            float length = d.magnitude;
            if (length < 0.1f) return;
            d /= length;
            for (float i = 0f; i < length; i += on + off)
                Line(a + d * i, a + d * Mathf.Min(length, i + on), width, color);
        }

        public void Arc(Vector2 center, float radius, float amount, float thickness, Color32 color)
        {
            if (amount <= 0.001f) return;
            int pieces = Mathf.CeilToInt(56f * amount);
            Vector2 last = center + Vector2.up * radius;
            for (int i = 1; i <= pieces; i++)
            {
                float a = Mathf.PI * (0.5f - 2f * amount * i / pieces);
                Vector2 next = center + ArenaCourt.Direction(a) * radius;
                Line(last, next, thickness, color);
                last = next;
            }
        }

        public void Upload()
        {
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0, true);
        }
        public void Dispose() { Object.Destroy(mesh); }
    }
}
