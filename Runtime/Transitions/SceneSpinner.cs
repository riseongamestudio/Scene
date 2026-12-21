using UnityEngine;
using UnityEngine.UI;

namespace RiseOn.Scene {
    internal sealed class SceneSpinner : MaskableGraphic {
        protected override void OnPopulateMesh(VertexHelper mesh) {
            mesh.Clear();
            const int steps = 56;
            for (var i = 0; i <= steps; i++) {
                var t = i / (float)steps;
                var angle = -t * Mathf.PI * 1.8f;
                var direction = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle));
                var tint = new Color(1, 1, 1, .08f + .92f * t);
                var first = mesh.currentVertCount;
                mesh.AddVert(direction * 10, Color.clear, Vector2.zero);
                mesh.AddVert(direction * 11.5f, tint, Vector2.zero);
                mesh.AddVert(direction * 14.5f, tint, Vector2.zero);
                mesh.AddVert(direction * 16, Color.clear, Vector2.zero);
                if (i == 0) continue;
                for (var j = first; j < first + 3; j++) {
                    mesh.AddTriangle(j - 4, j - 3, j);
                    mesh.AddTriangle(j, j - 3, j + 1);
                }
            }
        }
    }
}