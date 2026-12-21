using UnityEngine;
using UnityEngine.UI;

namespace RiseOn.Scene {
    // One rounded track and a clipped fill. No texture, stencil mask or extra material.
    internal sealed class SceneProgressBar : MaskableGraphic {
        private float progress;
        internal void SetProgress(float value) {
            if (progress == value) return;
            progress = value;
            SetVerticesDirty();
        }
        protected override void OnPopulateMesh(VertexHelper mesh) {
            mesh.Clear();
            var rect = rectTransform.rect;
            var radius = Mathf.Min(rect.width, rect.height) * .5f;
            if (radius <= 0) return;
            var end = rect.xMin + rect.width * progress;
            var edge = 1f / Mathf.Max(.01f, canvas == null ? 1 : canvas.scaleFactor);
            // Horizontal strips follow the capsule outline, even at 1% and 99%.
            const int steps = 32;
            for (var i = 0; i <= steps; i++) {
                var angle = Mathf.PI * (i / (float)steps - .5f);
                var y = Mathf.Sin(angle) * radius;
                var inset = radius * (1 - Mathf.Cos(angle));
                var left = rect.xMin + inset;
                var right = rect.xMax - inset;
                var split = Mathf.Clamp(end, left, right);
                var fade = Mathf.Clamp01((radius - Mathf.Abs(y)) / edge);
                var ink = Color.Lerp(new Color32(23, 100, 168, 255), new Color32(17, 133, 148, 255), progress);
                var track = new Color32(40, 48, 61, 255);
                var first = mesh.currentVertCount;
                Vertex(left - edge, Color.clear);
                Vertex(left, end > left ? ink : track);
                Vertex(split, ink);
                Vertex(split, track);
                Vertex(right, end >= right ? ink : track);
                Vertex(right + edge, Color.clear);
                if (i == 0) continue;
                for (var j = first; j < first + 5; j++) {
                    if (j == first + 2) continue;
                    mesh.AddTriangle(j - 6, j, j + 1);
                    mesh.AddTriangle(j - 6, j + 1, j - 5);
                }
                void Vertex(float x, Color tint) {
                    tint.a *= fade;
                    mesh.AddVert(new Vector3(x, y), tint, Vector2.zero);
                }
            }
        }
    }
}